using System.Security.Cryptography;
using System.Text;

namespace IskurAuto.Service.Attendance;

/// <summary>
/// Karekodun içindeki kısa ömürlü imzalı jeton: "{oturum}.{zaman penceresi}.{imza}".
/// İmza, oturuma özel gizli anahtarla HMAC-SHA256 ile üretilir; pencere numarası zamandan hesaplandığı
/// için sunucu hiçbir jetonu saklamaz. Saf (durumsuz) olduğundan saat verilerek test edilir.
/// </summary>
public static class QrToken
{
    public const int WindowSeconds = 30;

    /// <summary>Okutma gecikmesine tolerans: bir önceki pencerenin jetonu da kabul edilir.</summary>
    private const int GraceWindows = 1;

    private const int SignatureBytes = 16;

    public static string NewSecret() => Convert.ToBase64String(RandomNumberGenerator.GetBytes(32));

    public static string Create(int sessionId, string secret, DateTime utcNow)
    {
        var window = WindowOf(utcNow);
        return $"{sessionId}.{window}.{Sign(sessionId, window, secret)}";
    }

    /// <summary>Bu jetonun ekranda gösterilmesi gereken son an; sonrasında yenisi alınmalıdır.</summary>
    public static DateTime RefreshAt(DateTime utcNow)
        => DateTime.UnixEpoch.AddSeconds((WindowOf(utcNow) + 1) * WindowSeconds);

    /// <summary>İmzayı doğrulamadan, jetonun hangi oturuma ait olduğunu okur.</summary>
    public static bool TryReadSessionId(string? token, out int sessionId)
    {
        sessionId = 0;
        var parts = token?.Trim().Split('.');
        return parts is { Length: 3 } && int.TryParse(parts[0], out sessionId) && sessionId > 0;
    }

    public static bool IsValid(string? token, int sessionId, string secret, DateTime utcNow)
    {
        var parts = token?.Trim().Split('.');
        if (parts is not { Length: 3 }
            || !int.TryParse(parts[0], out var tokenSession) || tokenSession != sessionId
            || !long.TryParse(parts[1], out var window))
            return false;

        var current = WindowOf(utcNow);
        if (window > current || window < current - GraceWindows)
            return false;

        var expected = Encoding.ASCII.GetBytes(Sign(sessionId, window, secret));
        var actual = Encoding.ASCII.GetBytes(parts[2]);
        return CryptographicOperations.FixedTimeEquals(expected, actual);
    }

    /// <summary>
    /// Bilgisayardan giriş için karekodun altında gösterilen 6 haneli kod. Karekodla aynı pencerede yenilenir
    /// ve aynı gizli anahtardan türetilir; kod oturumu taşımaz, sunucu bugünün açık oturumlarında arar.
    /// </summary>
    public static string CreateCode(int sessionId, string secret, DateTime utcNow) => Code(sessionId, WindowOf(utcNow), secret);

    public static bool IsValidCode(string? code, int sessionId, string secret, DateTime utcNow)
    {
        var digits = new string((code ?? string.Empty).Where(char.IsDigit).ToArray());
        if (digits.Length != 6) return false;
        var current = WindowOf(utcNow);
        for (var w = current; w >= current - GraceWindows; w--)
            if (CryptographicOperations.FixedTimeEquals(Encoding.ASCII.GetBytes(Code(sessionId, w, secret)), Encoding.ASCII.GetBytes(digits)))
                return true;
        return false;
    }

    private static string Code(int sessionId, long window, string secret)
    {
        var hash = HMACSHA256.HashData(Convert.FromBase64String(secret), Encoding.ASCII.GetBytes($"code.{sessionId}.{window}"));
        var value = ((hash[0] & 0x7f) << 24 | hash[1] << 16 | hash[2] << 8 | hash[3]) % 1_000_000;
        return value.ToString("000000");
    }

    private static long WindowOf(DateTime utc)
        => (long)(utc - DateTime.UnixEpoch).TotalSeconds / WindowSeconds;

    private static string Sign(int sessionId, long window, string secret)
    {
        var key = Convert.FromBase64String(secret);
        var hash = HMACSHA256.HashData(key, Encoding.ASCII.GetBytes($"{sessionId}.{window}"));
        return Convert.ToBase64String(hash, 0, SignatureBytes).TrimEnd('=').Replace('+', '-').Replace('/', '_');
    }
}
