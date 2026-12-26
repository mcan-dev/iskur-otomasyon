using System.Globalization;
using System.IO.Compression;
using System.Text;
using System.Xml;
using System.Xml.Linq;
using IskurAuto.Core.Exceptions;

namespace IskurAuto.Service.Import;

/// <summary>Excel (.xlsx, ilk sayfa) ya da CSV dosyasını düz metin satırlarına çevirir. Dış kütüphane gerektirmez.</summary>
public static class SpreadsheetReader
{
    public const int MaxFileBytes = 5 * 1024 * 1024;
    private const long MaxPartBytes = 40L * 1024 * 1024;   // sıkıştırılmış dosyanın açılmış hali için üst sınır
    private const int MaxRows = 3000;
    private const int MaxColumns = 60;

    public static IReadOnlyList<(int RowNumber, string[] Cells)> Read(byte[] content, string fileName)
    {
        if (content.Length == 0) throw Invalid("Dosya boş.");
        if (content.Length > MaxFileBytes) throw Invalid("Dosya en fazla 5 MB olabilir.");
        if (content.Length > 4 && content[0] == 0xD0 && content[1] == 0xCF)
            throw Invalid("Eski Excel biçimi (.xls) okunamıyor. Dosyayı Excel'de açıp \"Farklı Kaydet > Excel Çalışma Kitabı (.xlsx)\" ile kaydedin.");

        var isZip = content.Length > 4 && content[0] == 'P' && content[1] == 'K';
        if (isZip)
        {
            try { return ReadXlsx(content); }
            catch (Exception ex) when (ex is InvalidDataException or XmlException or FormatException)
            {
                throw Invalid("Excel dosyası okunamadı. Dosyanın bozuk olmadığından emin olun.");
            }
        }
        if (Path.GetExtension(fileName).ToLowerInvariant() is ".csv" or ".txt") return ReadCsv(content);
        throw Invalid("Yalnızca Excel (.xlsx) ve CSV dosyaları yüklenebilir.");
    }

    private static DomainValidationException Invalid(string message) => new("File", message);

    // ── XLSX ─────────────────────────────────────────────────────────────────

    private static List<(int, string[])> ReadXlsx(byte[] content)
    {
        using var zip = new ZipArchive(new MemoryStream(content), ZipArchiveMode.Read);
        XNamespace r = "http://schemas.openxmlformats.org/officeDocument/2006/relationships";

        var workbook = Load(zip, "xl/workbook.xml") ?? throw Invalid("Bu dosya bir Excel çalışma kitabı değil.");
        var relId = workbook.Descendants().FirstOrDefault(e => e.Name.LocalName == "sheet")?.Attribute(r + "id")?.Value
            ?? throw Invalid("Excel dosyasında sayfa bulunamadı.");
        var target = Load(zip, "xl/_rels/workbook.xml.rels")?.Descendants()
            .FirstOrDefault(e => e.Attribute("Id")?.Value == relId)?.Attribute("Target")?.Value ?? "worksheets/sheet1.xml";
        var path = target.StartsWith('/') ? target[1..] : "xl/" + target;
        var sheet = Load(zip, path) ?? throw Invalid("Excel sayfası okunamadı.");

        var shared = Load(zip, "xl/sharedStrings.xml")?.Root?.Elements().Select(Text).ToList() ?? new List<string>();

        var rows = new List<(int, string[])>();
        var number = 0;
        foreach (var row in sheet.Descendants().Where(e => e.Name.LocalName == "row"))
        {
            number = int.TryParse(row.Attribute("r")?.Value, out var n) ? n : number + 1;
            var cells = new List<string>();
            foreach (var c in row.Elements().Where(e => e.Name.LocalName == "c"))
            {
                var column = c.Attribute("r")?.Value is { } reference ? ColumnIndex(reference) : cells.Count;
                if (column >= MaxColumns) break;
                while (cells.Count <= column) cells.Add(string.Empty);
                cells[column] = CellText(c, shared);
            }
            if (cells.All(string.IsNullOrWhiteSpace)) continue;
            if (rows.Count >= MaxRows) throw Invalid($"Dosyada en fazla {MaxRows} satır olabilir.");
            rows.Add((number, cells.ToArray()));
        }
        return rows;
    }

    private static string CellText(XElement cell, List<string> shared)
    {
        var type = cell.Attribute("t")?.Value;
        if (type == "inlineStr") return Text(cell).Trim();
        var value = cell.Elements().FirstOrDefault(e => e.Name.LocalName == "v")?.Value ?? string.Empty;
        if (type == "s") return int.TryParse(value, out var i) && i >= 0 && i < shared.Count ? shared[i].Trim() : string.Empty;
        // Sayı olarak yazılmış numaralar (2.4E+08 gibi) düz tam sayıya çevrilir.
        if (type is null or "n" && value.Length > 0 && double.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out var d)
            && d == Math.Floor(d) && Math.Abs(d) < 1e15)
            return ((long)d).ToString(CultureInfo.InvariantCulture);
        return value.Trim();
    }

    /// <summary>Zengin metin parçalarını birleştirir (okunuş notları hariç).</summary>
    private static string Text(XElement element)
        => string.Concat(element.Descendants().Where(e => e.Name.LocalName == "t" && e.Parent?.Name.LocalName != "rPh").Select(e => e.Value));

    private static int ColumnIndex(string reference)
    {
        var index = 0;
        foreach (var ch in reference.TakeWhile(char.IsAsciiLetter))
            index = index * 26 + (char.ToUpperInvariant(ch) - 'A' + 1);
        return Math.Max(0, index - 1);
    }

    private static XDocument? Load(ZipArchive zip, string path)
    {
        var entry = zip.GetEntry(path);
        if (entry is null) return null;
        if (entry.Length > MaxPartBytes) throw Invalid("Excel dosyası çok büyük.");
        using var stream = entry.Open();
        using var reader = XmlReader.Create(stream, new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null });
        return XDocument.Load(reader);
    }

    // ── CSV ──────────────────────────────────────────────────────────────────

    private static List<(int, string[])> ReadCsv(byte[] content)
    {
        var text = Decode(content);
        var firstLine = text.Split('\n', 2)[0];
        var separator = new[] { ';', '\t', ',' }.OrderByDescending(s => firstLine.Count(c => c == s)).First();

        var rows = new List<(int, string[])>();
        var cells = new List<string>();
        var cell = new StringBuilder();
        var quoted = false;
        var number = 1;

        void EndRow()
        {
            cells.Add(cell.ToString().Trim());
            cell.Clear();
            if (cells.Any(c => c.Length > 0))
            {
                if (rows.Count >= MaxRows) throw Invalid($"Dosyada en fazla {MaxRows} satır olabilir.");
                rows.Add((number, cells.Take(MaxColumns).ToArray()));
            }
            cells.Clear();
            number++;
        }

        for (var i = 0; i < text.Length; i++)
        {
            var ch = text[i];
            if (quoted)
            {
                if (ch != '"') cell.Append(ch);
                else if (i + 1 < text.Length && text[i + 1] == '"') { cell.Append('"'); i++; }
                else quoted = false;
            }
            else if (ch == '"') quoted = true;
            else if (ch == separator) { cells.Add(cell.ToString().Trim()); cell.Clear(); }
            else if (ch == '\n') EndRow();
            else if (ch != '\r') cell.Append(ch);
        }
        if (cell.Length > 0 || cells.Count > 0) EndRow();
        return rows;
    }

    /// <summary>UTF-8 değilse Türkçe Windows kodlaması (1254) kabul edilir; Excel CSV'yi çoğunlukla böyle kaydeder.</summary>
    private static string Decode(byte[] content)
    {
        try { return new UTF8Encoding(false, throwOnInvalidBytes: true).GetString(content).TrimStart('\uFEFF'); }
        catch (DecoderFallbackException)
        {
            return Encoding.Latin1.GetString(content)
                .Replace('\u00F0', 'ğ').Replace('\u00D0', 'Ğ').Replace('\u00FD', 'ı').Replace('\u00DD', 'İ').Replace('\u00FE', 'ş').Replace('\u00DE', 'Ş');
        }
    }
}
