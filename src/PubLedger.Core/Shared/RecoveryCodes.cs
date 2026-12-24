using System.Security.Cryptography;
using System.Text;

namespace PubLedger.Core.Shared;

/// <summary>
/// Telefon yokken 6 haneli kodun yerine geçen tek kullanımlık kodlar. 80 bit rastgeledir: özetleri ele
/// geçse de denenerek bulunamaz, bu yüzden hızlı özet yeterlidir.
/// </summary>
public static class RecoveryCodes
{
    public const int Count = 10;

    private const int CodeBytes = 10;

    public static string[] NewSet() =>
        [.. Enumerable.Range(0, Count).Select(_ =>
            string.Join('-', Totp.ToBase32(RandomNumberGenerator.GetBytes(CodeBytes)).Chunk(4).Select(group => new string(group))))];

    /// <summary>Harf büyüklüğü, boşluk ve tire fark etmez; Türkçe klavyenin ı ve İ harfleri I sayılır.</summary>
    public static string Hash(string code)
    {
        var normalized = string.Concat(code.Where(c => !char.IsWhiteSpace(c) && c != '-'))
            .Replace('ı', 'I').Replace('İ', 'I').ToUpperInvariant();
        return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(normalized)));
    }
}
