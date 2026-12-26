using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using IskurAuto.Core.Entities;
using IskurAuto.Core.Exceptions;
using IskurAuto.Service.DTOs;

namespace IskurAuto.Service.Import;

/// <summary>
/// İŞKUR yerleştirme listesini okur. Başlık satırı ilk 15 satırda aranır; sütun sırası önemli değildir.
/// Zorunlu sütunlar: ad soyad ve bölüm. Çalışma birimi sütunu okunmaz; birim ataması sonradan yapılır.
/// </summary>
public static class PlacementListParser
{
    private static readonly CultureInfo Turkish = new("tr-TR");

    public static List<StudentImportRowDto> Parse(IReadOnlyList<(int RowNumber, string[] Cells)> rows, IReadOnlyList<Department> departments)
    {
        for (var i = 0; i < Math.Min(rows.Count, 15); i++)
        {
            var header = rows[i].Cells.Select(Key).ToArray();
            int Find(params string[] names) => Array.FindIndex(header, h => names.Contains(h));

            var full = Find("ADSOYAD", "ADISOYADI", "ADVESOYAD", "ADIVESOYADI", "OGRENCIADISOYADI", "OGRENCIADSOYAD", "OGRENCININADISOYADI", "ISIMSOYISIM");
            var first = Find("AD", "ADI", "ISIM");
            var last = Find("SOYAD", "SOYADI", "SOYISIM");
            var department = Find("BOLUM", "BOLUMU", "BOLUMADI", "BOLUMPROGRAM", "PROGRAM", "PROGRAMI", "AKADEMIKBOLUM", "OGRENCIBOLUMU");
            if ((full < 0 && (first < 0 || last < 0)) || department < 0) continue;

            var number = Find("OGRENCINO", "OGRENCINUMARASI", "OGRNO", "OKULNO", "NUMARA", "NUMARASI", "OGRENCI");
            var nationalId = Find("TC", "TCNO", "TCKN", "TCKIMLIKNO", "TCKIMLIKNUMARASI", "KIMLIKNO");
            var phone = Find("TELEFON", "TELEFONNO", "TELEFONU", "CEP", "CEPTELEFONU", "GSM", "TEL");
            var education = Find("OGRENIM", "OGRETIM", "OGRENIMTURU", "OGRETIMTURU");

            var result = new List<StudentImportRowDto>();
            foreach (var (rowNumber, cells) in rows.Skip(i + 1))
            {
                string Cell(int index) => index >= 0 && index < cells.Length ? cells[index].Trim() : string.Empty;
                var name = full >= 0 ? Cell(full) : $"{Cell(first)} {Cell(last)}";
                var departmentText = Cell(department);
                if (string.IsNullOrWhiteSpace(name) && departmentText.Length == 0) continue;   // alt toplam ve boş satırlar

                result.Add(new StudentImportRowDto
                {
                    RowNumber = rowNumber,
                    FullName = TitleCase(name),
                    StudentNumber = Cell(number),
                    DepartmentText = departmentText,
                    DepartmentId = MatchDepartment(departmentText, departments)?.Id,
                    IsEveningEducation = IsEvening(departmentText) || IsEvening(Cell(education)),
                    NationalId = Empty(Cell(nationalId)),
                    PhoneNumber = Empty(Cell(phone))
                });
            }
            if (result.Count == 0) throw new DomainValidationException("File", "Listede öğrenci satırı bulunamadı.");
            return result;
        }

        throw new DomainValidationException("File",
            "Listede başlık satırı bulunamadı. İlk satırlarda en az \"Ad Soyad\" ve \"Bölüm\" sütun başlıkları olmalıdır.");
    }

    /// <summary>
    /// "BİLGİSAYAR MÜHENDİSLİĞİ (İ.Ö) M.T.O.K" → Bilgisayar Mühendisliği. Öğretim türü ve M.T.O.K. ekleri atılır;
    /// kalan ad bölümle birebir aynı ya da onun açık kısaltması olmalıdır. Emin olunamazsa null döner, sekreter seçer.
    /// </summary>
    public static Department? MatchDepartment(string text, IReadOnlyList<Department> departments)
    {
        var key = DepartmentKey(text);
        if (key.Length == 0) return null;
        var exact = departments.FirstOrDefault(d => DepartmentKey(d.Name) == key || Key(d.Code) == Key(text));
        if (exact is not null) return exact;
        if (key.Length < 5) return null;
        var close = departments.Where(d => DepartmentKey(d.Name).StartsWith(key, StringComparison.Ordinal)).ToList();
        return close.Count == 1 ? close[0] : null;
    }

    private static string DepartmentKey(string text)
    {
        var plain = Ascii(text);
        plain = Regex.Replace(plain, @"\bM\.?\s*T\.?\s*O\.?\s*K\b\.?", " ");
        plain = Regex.Replace(plain, @"\(?\b(I\.?\s*O|N\.?\s*O)\b\.?\)?|IKINCI OGRETIM|ORGUN OGRETIM|II\.? OGRETIM", " ");
        plain = Regex.Replace(plain, @"\bMUHENDISLIGI\b|\bMUH\b\.?|\bBOLUMU\b", " ");
        return new string(plain.Where(char.IsAsciiLetterOrDigit).ToArray());
    }

    private static bool IsEvening(string text)
        => Regex.IsMatch(Ascii(text), @"\bI\.?\s*O\b|IKINCI|^II\b|^2$");

    private static string? Empty(string value) => value.Length == 0 ? null : value;

    /// <summary>"AYŞE YILMAZ" → "Ayşe Yılmaz" (Türkçe büyük/küçük harf kurallarıyla).</summary>
    private static string TitleCase(string name)
        => string.Join(' ', name.Split(new[] { ' ', '\t', '\u00A0' }, StringSplitOptions.RemoveEmptyEntries)
            .Select(w => char.ToUpper(w[0], Turkish) + w[1..].ToLower(Turkish)));

    /// <summary>Başlık karşılaştırması için: Türkçe harfler sadeleşir, harf ve rakam dışındakiler atılır.</summary>
    private static string Key(string text) => new(Ascii(text).Where(char.IsAsciiLetterOrDigit).ToArray());

    private static string Ascii(string text)
    {
        var upper = text.Trim().ToUpper(Turkish).Replace('İ', 'I').Replace('Ş', 'S').Replace('Ğ', 'G').Replace('Ü', 'U').Replace('Ö', 'O').Replace('Ç', 'C');
        // Ayrık birleşen işaretler (i + nokta) de sadeleşsin.
        return new string(upper.Normalize(NormalizationForm.FormD).Where(c => CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark).ToArray());
    }
}
