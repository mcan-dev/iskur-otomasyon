using System.Globalization;
using System.Text;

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
        => XlsxWriter.Write(table.DayColumns is null ? ListSheet(table) : DayGridSheet(table, table.DayColumns));

    /// <summary>0 → A, 25 → Z, 26 → AA.</summary>
    public static string ColumnName(int index) => XlsxWriter.ColumnName(index);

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

    internal static string Format(object? value, bool decimalComma)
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

    private static XlsxSheet ListSheet(ReportTable table)
    {
        var sheet = new XlsxSheet
        {
            Name = table.SheetName ?? table.Title,
            FreezeRows = 1,
            AutoFilter = table.Rows.Count > 0 && table.Columns.Count > 0
                ? $"A1:{ColumnName(table.Columns.Count - 1)}{table.Rows.Count + 1}" : null
        };
        // Tutar sütunları binlik ayraçlı ve iki ondalıklı gösterilir (9.625,00).
        var money = table.Columns.Select(c => c.EndsWith("(TL)", StringComparison.Ordinal)).ToArray();
        sheet.Rows.Add(table.Columns.Select(c => new XlsxCell(c, CellStyle.Header)).ToList());
        foreach (var row in table.Rows)
            sheet.Rows.Add(row.Select((v, i) => new XlsxCell(v, v is decimal && i < money.Length && money[i] ? CellStyle.Money : CellStyle.Normal)).ToList());
        for (var c = 0; c < table.Columns.Count; c++) sheet.ColumnWidths.Add(ColumnWidth(table, c));
        return sheet;
    }

    /// <summary>Aylık puantaj düzeni: gün numarası ve gün adı iki başlık satırında, hafta sonları renkli.</summary>
    private static XlsxSheet DayGridSheet(ReportTable table, DayColumns days)
    {
        var sheet = new XlsxSheet
        {
            Name = table.SheetName ?? table.Title, FreezeRows = 2, FreezeColumns = days.NameColumn + 1, Landscape = true, RepeatRows = (1, 2)
        };
        bool IsDay(int c) => c >= days.First && c < days.First + days.Weekdays.Count;
        bool IsWeekend(int c) => IsDay(c) && days.Weekend[c - days.First];

        sheet.Rows.Add(table.Columns.Select((name, c) => new XlsxCell(IsDay(c) ? int.Parse(name, CultureInfo.InvariantCulture) : name,
            IsWeekend(c) ? CellStyle.GridHeaderWeekend : CellStyle.GridHeader)).ToList());
        sheet.Rows.Add(table.Columns.Select((_, c) => new XlsxCell(IsDay(c) ? days.Weekdays[c - days.First] : null,
            IsWeekend(c) ? CellStyle.GridHeaderWeekend : CellStyle.GridHeader)).ToList());
        foreach (var row in table.Rows)
            sheet.Rows.Add(row.Select((v, c) => new XlsxCell(v,
                IsWeekend(c) ? CellStyle.GridCenterWeekend : IsDay(c) || v is int or decimal ? CellStyle.GridCenter : CellStyle.GridText)).ToList());

        for (var c = 0; c < table.Columns.Count; c++)
        {
            if (!IsDay(c)) sheet.Merges.Add($"{ColumnName(c)}1:{ColumnName(c)}2");
            sheet.ColumnWidths.Add(IsDay(c) ? 4.3 : ColumnWidth(table, c) - 1);
        }
        return sheet;
    }

    /// <summary>Sütun genişliği içeriğe göre (en az 8, en çok 60 karakter).</summary>
    private static int ColumnWidth(ReportTable table, int column)
    {
        var longest = table.Columns[column].Length + 3;   // süzgeç oku için pay
        foreach (var row in table.Rows)
            if (column < row.Count)
                longest = Math.Max(longest, row[column] is decimal ? 10 : Format(row[column], decimalComma: false).Length + 2);
        return Math.Clamp(longest, 8, 60);
    }
}
