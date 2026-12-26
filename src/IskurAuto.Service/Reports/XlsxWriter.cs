using System.Globalization;
using System.IO.Compression;
using System.Text;
using System.Xml;

namespace IskurAuto.Service.Reports;

/// <summary>Hücre biçimleri. Sıra, <see cref="XlsxWriter"/> içindeki biçim tablosuyla (cellXfs) aynıdır.</summary>
public enum CellStyle
{
    Normal = 0,
    Header = 1,
    Date = 2,
    Money = 3,
    GridHeader = 4,
    GridHeaderWeekend = 5,
    GridText = 6,
    GridCenter = 7,
    GridCenterWeekend = 8,
    /// <summary>Taralı hücre: çalışma günü değil, imza atılmaz.</summary>
    Hatched = 9,
    Title = 10,
    Subtitle = 11
}

public readonly record struct XlsxCell(object? Value, CellStyle Style = CellStyle.Normal);

/// <summary>Excel sayfası: satırlar, birleşik hücreler ve yazdırma ayarları.</summary>
public sealed class XlsxSheet
{
    public string Name { get; init; } = "Rapor";
    public List<IReadOnlyList<XlsxCell>> Rows { get; } = new();
    /// <summary>Satır yükseklikleri (punto); 0 tabanlı satır numarasıyla.</summary>
    public Dictionary<int, double> RowHeights { get; } = new();
    public List<double> ColumnWidths { get; } = new();
    /// <summary>"A1:A2" biçiminde.</summary>
    public List<string> Merges { get; } = new();
    public int FreezeRows { get; init; }
    public int FreezeColumns { get; init; }
    public string? AutoFilter { get; init; }
    /// <summary>A4 yatay ve tek sayfa genişliğine sığdır; başlık satırları her sayfada yinelenir.</summary>
    public bool Landscape { get; init; }
    /// <summary>Her sayfada yinelenecek satırlar (1 tabanlı): (3, 4).</summary>
    public (int First, int Last)? RepeatRows { get; init; }
}

/// <summary>Excel (.xlsx) dosyası yazar. Dış kütüphane gerektirmez.</summary>
public static class XlsxWriter
{
    private static readonly DateOnly ExcelEpoch = new(1899, 12, 30);

    public static byte[] Write(params XlsxSheet[] sheets)
    {
        using var buffer = new MemoryStream();
        using (var zip = new ZipArchive(buffer, ZipArchiveMode.Create, leaveOpen: true))
        {
            AddEntry(zip, "[Content_Types].xml", ContentTypesXml(sheets.Length));
            AddEntry(zip, "_rels/.rels", RootRelsXml);
            AddEntry(zip, "xl/workbook.xml", WorkbookXml(sheets));
            AddEntry(zip, "xl/_rels/workbook.xml.rels", WorkbookRelsXml(sheets.Length));
            AddEntry(zip, "xl/styles.xml", StylesXml);
            for (var i = 0; i < sheets.Length; i++)
                AddBytes(zip, $"xl/worksheets/sheet{i + 1}.xml", SheetXml(sheets[i]));
        }
        return buffer.ToArray();
    }

    /// <summary>0 → A, 25 → Z, 26 → AA.</summary>
    public static string ColumnName(int index)
    {
        var name = "";
        for (var n = index + 1; n > 0; n = (n - 1) / 26)
            name = (char)('A' + (n - 1) % 26) + name;
        return name;
    }

    private static string I(int value) => value.ToString(CultureInfo.InvariantCulture);

    private static byte[] SheetXml(XlsxSheet sheet)
    {
        using var buffer = new MemoryStream();
        var settings = new XmlWriterSettings { Encoding = new UTF8Encoding(false), CheckCharacters = false };
        using (var xml = XmlWriter.Create(buffer, settings))
        {
            void Element(string name, params (string Name, string Value)[] attributes)
            {
                xml.WriteStartElement(name);
                foreach (var (n, v) in attributes) xml.WriteAttributeString(n, v);
                xml.WriteEndElement();
            }

            xml.WriteStartDocument();
            xml.WriteStartElement("worksheet", "http://schemas.openxmlformats.org/spreadsheetml/2006/main");

            if (sheet.Landscape)
            {
                xml.WriteStartElement("sheetPr");
                Element("pageSetUpPr", ("fitToPage", "1"));
                xml.WriteEndElement();
            }

            // Başlık (ve ad sütunu) kaydırırken sabit kalır.
            xml.WriteStartElement("sheetViews");
            xml.WriteStartElement("sheetView");
            xml.WriteAttributeString("workbookViewId", "0");
            if (sheet.FreezeRows > 0 || sheet.FreezeColumns > 0)
            {
                xml.WriteStartElement("pane");
                if (sheet.FreezeColumns > 0) xml.WriteAttributeString("xSplit", I(sheet.FreezeColumns));
                if (sheet.FreezeRows > 0) xml.WriteAttributeString("ySplit", I(sheet.FreezeRows));
                xml.WriteAttributeString("topLeftCell", ColumnName(sheet.FreezeColumns) + I(sheet.FreezeRows + 1));
                xml.WriteAttributeString("activePane", sheet.FreezeColumns == 0 ? "bottomLeft" : sheet.FreezeRows == 0 ? "topRight" : "bottomRight");
                xml.WriteAttributeString("state", "frozen");
                xml.WriteEndElement();
            }
            xml.WriteEndElement();
            xml.WriteEndElement();

            if (sheet.ColumnWidths.Count > 0)
            {
                xml.WriteStartElement("cols");
                for (var c = 0; c < sheet.ColumnWidths.Count; c++)
                    Element("col", ("min", I(c + 1)), ("max", I(c + 1)),
                        ("width", sheet.ColumnWidths[c].ToString(CultureInfo.InvariantCulture)), ("customWidth", "1"));
                xml.WriteEndElement();
            }

            xml.WriteStartElement("sheetData");
            for (var r = 0; r < sheet.Rows.Count; r++)
            {
                xml.WriteStartElement("row");
                xml.WriteAttributeString("r", I(r + 1));
                if (sheet.RowHeights.TryGetValue(r, out var height))
                {
                    xml.WriteAttributeString("ht", height.ToString(CultureInfo.InvariantCulture));
                    xml.WriteAttributeString("customHeight", "1");
                }
                for (var c = 0; c < sheet.Rows[r].Count; c++)
                    WriteCell(xml, ColumnName(c) + I(r + 1), sheet.Rows[r][c]);
                xml.WriteEndElement();
            }
            xml.WriteEndElement();

            if (sheet.AutoFilter is not null) Element("autoFilter", ("ref", sheet.AutoFilter));
            if (sheet.Merges.Count > 0)
            {
                xml.WriteStartElement("mergeCells");
                foreach (var merge in sheet.Merges) Element("mergeCell", ("ref", merge));
                xml.WriteEndElement();
            }
            if (sheet.Landscape)
            {
                Element("pageMargins", ("left", "0.3"), ("right", "0.3"), ("top", "0.4"), ("bottom", "0.4"), ("header", "0.2"), ("footer", "0.2"));
                Element("pageSetup", ("paperSize", "9"), ("orientation", "landscape"), ("fitToWidth", "1"), ("fitToHeight", "0"));
            }
            if (sheet.Rows.Count > 0)
            {
                // T.C. kimlik no ve öğrenci no bilerek metindir; Excel'in yeşil "metin olarak sayı" uyarısı gösterilmez.
                var width = Math.Max(1, sheet.Rows.Max(x => x.Count));
                xml.WriteStartElement("ignoredErrors");
                Element("ignoredError", ("sqref", $"A1:{ColumnName(width - 1)}{I(sheet.Rows.Count)}"), ("numberStoredAsText", "1"));
                xml.WriteEndElement();
            }
            xml.WriteEndElement();
            xml.WriteEndDocument();
        }
        return buffer.ToArray();
    }

    private static void WriteCell(XmlWriter xml, string reference, XlsxCell cell)
    {
        xml.WriteStartElement("c");
        xml.WriteAttributeString("r", reference);

        // Tarih, Excel'de gerçek tarih hücresi olur: sıralanabilir ve süzülebilir.
        var style = cell.Value is DateOnly && cell.Style == CellStyle.Normal ? CellStyle.Date : cell.Style;
        if (style != CellStyle.Normal) xml.WriteAttributeString("s", I((int)style));

        switch (cell.Value)
        {
            case null when style != CellStyle.Normal:
            case "" when style != CellStyle.Normal:
                break;
            case DateOnly date:
                xml.WriteElementString("v", I(date.DayNumber - ExcelEpoch.DayNumber));
                break;
            case int or long or decimal or double or float:
                xml.WriteElementString("v", ((IFormattable)cell.Value).ToString(null, CultureInfo.InvariantCulture));
                break;
            default:
                xml.WriteAttributeString("t", "inlineStr");
                xml.WriteStartElement("is");
                xml.WriteElementString("t", Clean(ReportFileWriter.Format(cell.Value, decimalComma: false)));
                xml.WriteEndElement();
                break;
        }
        xml.WriteEndElement();
    }

    public static string SheetName(string title)
    {
        var cleaned = new string(title.Where(c => !"[]:*?/\\".Contains(c)).ToArray()).Trim();
        if (cleaned.Length == 0) cleaned = "Rapor";
        return cleaned.Length > 31 ? cleaned[..31] : cleaned;
    }

    /// <summary>XML'de geçersiz denetim karakterlerini atar.</summary>
    private static string Clean(string text)
        => new(text.Where(c => c is '\t' or '\n' or '\r' || c >= ' ').ToArray());

    private static void AddEntry(ZipArchive zip, string path, string content)
        => AddBytes(zip, path, new UTF8Encoding(false).GetBytes(content));

    private static void AddBytes(ZipArchive zip, string path, byte[] bytes)
    {
        var entry = zip.CreateEntry(path, CompressionLevel.Optimal);
        using var stream = entry.Open();
        stream.Write(bytes, 0, bytes.Length);
    }

    private static string ContentTypesXml(int sheets) =>
        "<?xml version=\"1.0\" encoding=\"UTF-8\"?>" +
        "<Types xmlns=\"http://schemas.openxmlformats.org/package/2006/content-types\">" +
        "<Default Extension=\"rels\" ContentType=\"application/vnd.openxmlformats-package.relationships+xml\"/>" +
        "<Default Extension=\"xml\" ContentType=\"application/xml\"/>" +
        "<Override PartName=\"/xl/workbook.xml\" ContentType=\"application/vnd.openxmlformats-officedocument.spreadsheetml.sheet.main+xml\"/>" +
        string.Concat(Enumerable.Range(1, sheets).Select(n => $"<Override PartName=\"/xl/worksheets/sheet{n}.xml\" ContentType=\"application/vnd.openxmlformats-officedocument.spreadsheetml.worksheet+xml\"/>")) +
        "<Override PartName=\"/xl/styles.xml\" ContentType=\"application/vnd.openxmlformats-officedocument.spreadsheetml.styles+xml\"/>" +
        "</Types>";

    private const string RootRelsXml =
        "<?xml version=\"1.0\" encoding=\"UTF-8\"?>" +
        "<Relationships xmlns=\"http://schemas.openxmlformats.org/package/2006/relationships\">" +
        "<Relationship Id=\"rId1\" Type=\"http://schemas.openxmlformats.org/officeDocument/2006/relationships/officeDocument\" Target=\"xl/workbook.xml\"/>" +
        "</Relationships>";

    private static string WorkbookRelsXml(int sheets) =>
        "<?xml version=\"1.0\" encoding=\"UTF-8\"?>" +
        "<Relationships xmlns=\"http://schemas.openxmlformats.org/package/2006/relationships\">" +
        string.Concat(Enumerable.Range(1, sheets).Select(n => $"<Relationship Id=\"rId{n}\" Type=\"http://schemas.openxmlformats.org/officeDocument/2006/relationships/worksheet\" Target=\"worksheets/sheet{n}.xml\"/>")) +
        "<Relationship Id=\"rIdStyles\" Type=\"http://schemas.openxmlformats.org/officeDocument/2006/relationships/styles\" Target=\"styles.xml\"/>" +
        "</Relationships>";

    private const string Border =
        "<border><left style=\"thin\"><color rgb=\"FF7F7F7F\"/></left><right style=\"thin\"><color rgb=\"FF7F7F7F\"/></right>" +
        "<top style=\"thin\"><color rgb=\"FF7F7F7F\"/></top><bottom style=\"thin\"><color rgb=\"FF7F7F7F\"/></bottom><diagonal/></border>";

    private const string Center = "<alignment horizontal=\"center\" vertical=\"center\" wrapText=\"1\"/>";

    private const string StylesXml =
        "<?xml version=\"1.0\" encoding=\"UTF-8\"?>" +
        "<styleSheet xmlns=\"http://schemas.openxmlformats.org/spreadsheetml/2006/main\">" +
        "<numFmts count=\"1\"><numFmt numFmtId=\"164\" formatCode=\"dd\\.mm\\.yyyy\"/></numFmts>" +
        "<fonts count=\"3\"><font><sz val=\"11\"/><name val=\"Calibri\"/></font><font><b/><sz val=\"11\"/><name val=\"Calibri\"/></font>" +
        "<font><b/><sz val=\"14\"/><name val=\"Calibri\"/></font></fonts>" +
        "<fills count=\"4\"><fill><patternFill patternType=\"none\"/></fill><fill><patternFill patternType=\"gray125\"/></fill>" +
        "<fill><patternFill patternType=\"solid\"><fgColor rgb=\"FFFFC000\"/><bgColor indexed=\"64\"/></patternFill></fill>" +
        "<fill><patternFill patternType=\"darkUp\"><fgColor rgb=\"FF8C8C8C\"/><bgColor rgb=\"FFEDEDED\"/></patternFill></fill></fills>" +
        "<borders count=\"2\"><border><left/><right/><top/><bottom/><diagonal/></border>" + Border + "</borders>" +
        "<cellStyleXfs count=\"1\"><xf numFmtId=\"0\" fontId=\"0\" fillId=\"0\" borderId=\"0\"/></cellStyleXfs>" +
        "<cellXfs count=\"12\"><xf numFmtId=\"0\" fontId=\"0\" fillId=\"0\" borderId=\"0\" xfId=\"0\"/>" +
        "<xf numFmtId=\"0\" fontId=\"1\" fillId=\"0\" borderId=\"0\" xfId=\"0\" applyFont=\"1\"/>" +
        "<xf numFmtId=\"164\" fontId=\"0\" fillId=\"0\" borderId=\"0\" xfId=\"0\" applyNumberFormat=\"1\"/>" +
        "<xf numFmtId=\"4\" fontId=\"0\" fillId=\"0\" borderId=\"0\" xfId=\"0\" applyNumberFormat=\"1\"/>" +
        "<xf numFmtId=\"0\" fontId=\"1\" fillId=\"0\" borderId=\"1\" xfId=\"0\" applyFont=\"1\" applyBorder=\"1\" applyAlignment=\"1\">" + Center + "</xf>" +
        "<xf numFmtId=\"0\" fontId=\"1\" fillId=\"2\" borderId=\"1\" xfId=\"0\" applyFont=\"1\" applyFill=\"1\" applyBorder=\"1\" applyAlignment=\"1\">" + Center + "</xf>" +
        "<xf numFmtId=\"0\" fontId=\"0\" fillId=\"0\" borderId=\"1\" xfId=\"0\" applyBorder=\"1\" applyAlignment=\"1\"><alignment vertical=\"center\" wrapText=\"1\"/></xf>" +
        "<xf numFmtId=\"0\" fontId=\"0\" fillId=\"0\" borderId=\"1\" xfId=\"0\" applyBorder=\"1\" applyAlignment=\"1\">" + Center + "</xf>" +
        "<xf numFmtId=\"0\" fontId=\"0\" fillId=\"2\" borderId=\"1\" xfId=\"0\" applyFill=\"1\" applyBorder=\"1\" applyAlignment=\"1\">" + Center + "</xf>" +
        "<xf numFmtId=\"0\" fontId=\"1\" fillId=\"3\" borderId=\"1\" xfId=\"0\" applyFont=\"1\" applyFill=\"1\" applyBorder=\"1\" applyAlignment=\"1\">" + Center + "</xf>" +
        "<xf numFmtId=\"0\" fontId=\"2\" fillId=\"0\" borderId=\"0\" xfId=\"0\" applyFont=\"1\" applyAlignment=\"1\"><alignment horizontal=\"center\" vertical=\"center\"/></xf>" +
        "<xf numFmtId=\"0\" fontId=\"0\" fillId=\"0\" borderId=\"0\" xfId=\"0\" applyAlignment=\"1\"><alignment vertical=\"center\"/></xf></cellXfs>" +
        "</styleSheet>";

    private static string WorkbookXml(IReadOnlyList<XlsxSheet> sheets)
    {
        var names = sheets.Select(s => SheetName(s.Name)).ToList();
        var titles = string.Concat(sheets.Select((s, i) => s.RepeatRows is { } rows
            ? $"<definedName name=\"_xlnm.Print_Titles\" localSheetId=\"{i}\">{System.Security.SecurityElement.Escape($"'{names[i].Replace("'", "''")}'!${rows.First}:${rows.Last}")}</definedName>"
            : ""));
        return "<?xml version=\"1.0\" encoding=\"UTF-8\"?>" +
               "<workbook xmlns=\"http://schemas.openxmlformats.org/spreadsheetml/2006/main\" " +
               "xmlns:r=\"http://schemas.openxmlformats.org/officeDocument/2006/relationships\">" +
               "<sheets>" + string.Concat(names.Select((n, i) =>
                   $"<sheet name=\"{System.Security.SecurityElement.Escape(n)}\" sheetId=\"{i + 1}\" r:id=\"rId{i + 1}\"/>")) + "</sheets>" +
               (titles.Length > 0 ? $"<definedNames>{titles}</definedNames>" : "") + "</workbook>";
    }
}
