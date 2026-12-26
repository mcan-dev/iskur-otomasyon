using System.Globalization;
using System.IO.Compression;
using System.Text;
using System.Xml;

namespace IskurAuto.Service.Reports;

/// <summary>Rapor tablosunu CSV veya Excel (.xlsx) dosyasına çevirir. Dış kütüphane gerektirmez.</summary>
public static class ReportFileWriter
{
    public const string CsvContentType = "text/csv; charset=utf-8";
    public const string XlsxContentType = "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet";

    private const char CsvSeparator = ';';   // Türkçe bölgesel ayarlarda Excel ondalık için virgül, alan ayırıcı için noktalı virgül kullanır

    public static byte[] ToCsv(ReportTable table)
    {
        var text = new StringBuilder();
        text.AppendLine(string.Join(CsvSeparator, table.Columns.Select(CsvCell)));
        foreach (var row in table.Rows)
            text.AppendLine(string.Join(CsvSeparator, row.Select(v => CsvCell(Format(v, decimalComma: true)))));

        var preamble = new UTF8Encoding(encoderShouldEmitUTF8Identifier: true).GetPreamble();
        return preamble.Concat(Encoding.UTF8.GetBytes(text.ToString())).ToArray();
    }

    public static byte[] ToXlsx(ReportTable table)
    {
        using var buffer = new MemoryStream();
        using (var zip = new ZipArchive(buffer, ZipArchiveMode.Create, leaveOpen: true))
        {
            var sheets = table.SecondSheet is null ? new[] { table } : new[] { table, table.SecondSheet };
            AddEntry(zip, "[Content_Types].xml", ContentTypesXml(sheets.Length));
            AddEntry(zip, "_rels/.rels", RootRelsXml);
            AddEntry(zip, "xl/workbook.xml", WorkbookXml(sheets.Select(s => SheetName(s.SheetName ?? s.Title)).ToList()));
            AddEntry(zip, "xl/_rels/workbook.xml.rels", WorkbookRelsXml(sheets.Length));
            AddEntry(zip, "xl/styles.xml", StylesXml);
            for (var i = 0; i < sheets.Length; i++)
                AddBytes(zip, $"xl/worksheets/sheet{i + 1}.xml", SheetXml(sheets[i]));
        }
        return buffer.ToArray();
    }

    // ── CSV ──────────────────────────────────────────────────────────────────

    private static string CsvCell(string value)
    {
        // Excel'in "=" ile başlayan hücreyi formül saymasını önler (CSV enjeksiyonu).
        if (value.Length > 0 && value[0] is '=' or '+' or '-' or '@' && !IsNumber(value))
            value = "'" + value;

        return value.IndexOfAny(new[] { CsvSeparator, '"', '\n', '\r' }) >= 0
            ? "\"" + value.Replace("\"", "\"\"") + "\""
            : value;
    }

    private static bool IsNumber(string value)
        => decimal.TryParse(value.Replace(',', '.'), NumberStyles.Number, CultureInfo.InvariantCulture, out _);

    private static string Format(object? value, bool decimalComma)
    {
        var text = value switch
        {
            null => "",
            string s => s,
            bool b => b ? "Evet" : "Hayır",
            DateOnly d => d.ToString("dd.MM.yyyy", CultureInfo.InvariantCulture),
            DateTime t => t.ToString("dd.MM.yyyy HH:mm", CultureInfo.InvariantCulture),
            IFormattable f => f.ToString(null, CultureInfo.InvariantCulture),
            _ => value.ToString() ?? ""
        };
        return decimalComma && value is decimal or double or float ? text.Replace('.', ',') : text;
    }

    // ── XLSX ─────────────────────────────────────────────────────────────────

    private static byte[] SheetXml(ReportTable table)
    {
        using var buffer = new MemoryStream();
        var settings = new XmlWriterSettings { Encoding = new UTF8Encoding(false), CheckCharacters = false };
        using (var xml = XmlWriter.Create(buffer, settings))
        {
            xml.WriteStartDocument();
            xml.WriteStartElement("worksheet", "http://schemas.openxmlformats.org/spreadsheetml/2006/main");

            // Başlık satırı kaydırırken sabit kalır.
            xml.WriteStartElement("sheetViews");
            xml.WriteStartElement("sheetView");
            xml.WriteAttributeString("workbookViewId", "0");
            xml.WriteStartElement("pane");
            xml.WriteAttributeString("ySplit", "1");
            xml.WriteAttributeString("topLeftCell", "A2");
            xml.WriteAttributeString("activePane", "bottomLeft");
            xml.WriteAttributeString("state", "frozen");
            xml.WriteEndElement();
            xml.WriteEndElement();
            xml.WriteEndElement();

            if (table.Columns.Count > 0)
            {
                xml.WriteStartElement("cols");
                for (var c = 0; c < table.Columns.Count; c++)
                {
                    xml.WriteStartElement("col");
                    xml.WriteAttributeString("min", (c + 1).ToString(CultureInfo.InvariantCulture));
                    xml.WriteAttributeString("max", (c + 1).ToString(CultureInfo.InvariantCulture));
                    xml.WriteAttributeString("width", ColumnWidth(table, c).ToString(CultureInfo.InvariantCulture));
                    xml.WriteAttributeString("customWidth", "1");
                    xml.WriteEndElement();
                }
                xml.WriteEndElement();
            }

            // Tutar sütunları binlik ayraçlı ve iki ondalıklı gösterilir (9.625,00).
            var money = table.Columns.Select(c => c.EndsWith("(TL)", StringComparison.Ordinal)).ToArray();
            xml.WriteStartElement("sheetData");
            WriteRow(xml, 1, table.Columns.Cast<object?>().ToList(), headerStyle: true, money);
            for (var i = 0; i < table.Rows.Count; i++)
                WriteRow(xml, i + 2, table.Rows[i], headerStyle: false, money);
            xml.WriteEndElement();

            if (table.Rows.Count > 0 && table.Columns.Count > 0)
            {
                xml.WriteStartElement("autoFilter");
                xml.WriteAttributeString("ref", $"A1:{ColumnName(table.Columns.Count - 1)}{table.Rows.Count + 1}");
                xml.WriteEndElement();
            }
            xml.WriteEndElement();
            xml.WriteEndDocument();
        }
        return buffer.ToArray();
    }

    private static void WriteRow(XmlWriter xml, int rowNumber, IReadOnlyList<object?> values, bool headerStyle, bool[] money)
    {
        xml.WriteStartElement("row");
        xml.WriteAttributeString("r", rowNumber.ToString(CultureInfo.InvariantCulture));

        for (var column = 0; column < values.Count; column++)
        {
            xml.WriteStartElement("c");
            xml.WriteAttributeString("r", ColumnName(column) + rowNumber);
            if (headerStyle) xml.WriteAttributeString("s", "1");

            var value = values[column];
            if (value is DateOnly date)
            {
                // Tarih, Excel'de gerçek tarih hücresi olur: sıralanabilir ve süzülebilir.
                xml.WriteAttributeString("s", "2");
                xml.WriteElementString("v", (date.DayNumber - ExcelEpoch.DayNumber).ToString(CultureInfo.InvariantCulture));
                xml.WriteEndElement();
                continue;
            }
            if (!headerStyle && value is decimal && column < money.Length && money[column])
                xml.WriteAttributeString("s", "3");
            if (value is int or long or decimal or double or float)
            {
                xml.WriteElementString("v", Format(value, decimalComma: false));
            }
            else
            {
                xml.WriteAttributeString("t", "inlineStr");
                xml.WriteStartElement("is");
                xml.WriteElementString("t", Clean(Format(value, decimalComma: false)));
                xml.WriteEndElement();
            }
            xml.WriteEndElement();
        }
        xml.WriteEndElement();
    }

    private static readonly DateOnly ExcelEpoch = new(1899, 12, 30);

    /// <summary>Sütun genişliği içeriğe göre (en az 8, en çok 60 karakter).</summary>
    private static int ColumnWidth(ReportTable table, int column)
    {
        var longest = table.Columns[column].Length + 3;   // süzgeç oku için pay
        foreach (var row in table.Rows)
            if (column < row.Count)
                longest = Math.Max(longest, row[column] is decimal ? 10 : Format(row[column], decimalComma: false).Length + 2);
        // Gün sütunları (1-31) dar kalır.
        return table.Columns[column].Length <= 2 ? 5 : Math.Clamp(longest, 8, 60);
    }

    /// <summary>0 → A, 25 → Z, 26 → AA.</summary>
    public static string ColumnName(int index)
    {
        var name = "";
        for (var n = index + 1; n > 0; n = (n - 1) / 26)
            name = (char)('A' + (n - 1) % 26) + name;
        return name;
    }

    private static string SheetName(string title)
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

    private const string StylesXml =
        "<?xml version=\"1.0\" encoding=\"UTF-8\"?>" +
        "<styleSheet xmlns=\"http://schemas.openxmlformats.org/spreadsheetml/2006/main\">" +
        "<numFmts count=\"1\"><numFmt numFmtId=\"164\" formatCode=\"dd\\.mm\\.yyyy\"/></numFmts>" +
        "<fonts count=\"2\"><font><sz val=\"11\"/><name val=\"Calibri\"/></font><font><b/><sz val=\"11\"/><name val=\"Calibri\"/></font></fonts>" +
        "<fills count=\"2\"><fill><patternFill patternType=\"none\"/></fill><fill><patternFill patternType=\"gray125\"/></fill></fills>" +
        "<borders count=\"1\"><border><left/><right/><top/><bottom/><diagonal/></border></borders>" +
        "<cellStyleXfs count=\"1\"><xf numFmtId=\"0\" fontId=\"0\" fillId=\"0\" borderId=\"0\"/></cellStyleXfs>" +
        "<cellXfs count=\"4\"><xf numFmtId=\"0\" fontId=\"0\" fillId=\"0\" borderId=\"0\" xfId=\"0\"/>" +
        "<xf numFmtId=\"0\" fontId=\"1\" fillId=\"0\" borderId=\"0\" xfId=\"0\" applyFont=\"1\"/>" +
        "<xf numFmtId=\"164\" fontId=\"0\" fillId=\"0\" borderId=\"0\" xfId=\"0\" applyNumberFormat=\"1\"/>" +
        "<xf numFmtId=\"4\" fontId=\"0\" fillId=\"0\" borderId=\"0\" xfId=\"0\" applyNumberFormat=\"1\"/></cellXfs>" +
        "</styleSheet>";

    private static string WorkbookXml(IReadOnlyList<string> sheetNames)
        => "<?xml version=\"1.0\" encoding=\"UTF-8\"?>" +
           "<workbook xmlns=\"http://schemas.openxmlformats.org/spreadsheetml/2006/main\" " +
           "xmlns:r=\"http://schemas.openxmlformats.org/officeDocument/2006/relationships\">" +
           "<sheets>" + string.Concat(sheetNames.Select((n, i) =>
               $"<sheet name=\"{System.Security.SecurityElement.Escape(n)}\" sheetId=\"{i + 1}\" r:id=\"rId{i + 1}\"/>")) + "</sheets></workbook>";
}
