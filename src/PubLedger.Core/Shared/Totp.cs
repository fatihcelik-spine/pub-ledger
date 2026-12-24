using System.Buffers.Binary;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;

namespace PubLedger.Core.Shared;

/// <summary>Doğrulama uygulamasının 6 haneli, 30 saniyelik kodu (RFC 6238, SHA-1: uygulamaların ortak varsayılanı).</summary>
public static class Totp
{
    public const int Digits = 6;

    private const int KeyBytes = 20;
    private const int StepSeconds = 30;
    private const string Base32Alphabet = "ABCDEFGHIJKLMNOPQRSTUVWXYZ234567";

    public static byte[] NewKey() => RandomNumberGenerator.GetBytes(KeyBytes);

    public static long StepAt(DateTimeOffset time) => time.ToUnixTimeSeconds() / StepSeconds;

    public static string CodeAt(byte[] key, long step)
    {
        Span<byte> counter = stackalloc byte[sizeof(long)];
        BinaryPrimitives.WriteInt64BigEndian(counter, step);
        Span<byte> hash = stackalloc byte[HMACSHA1.HashSizeInBytes];
#pragma warning disable CA5350 // RFC 6238 varsayılanı; doğrulama uygulamaları başka özeti güvenilir desteklemez, HMAC'te SHA-1 kırık değildir.
        HMACSHA1.HashData(key, counter, hash);
#pragma warning restore CA5350

        var offset = hash[^1] & 0xF;
        var number = BinaryPrimitives.ReadInt32BigEndian(hash[offset..]) & int.MaxValue;
        return (number % 1_000_000).ToString("D6", CultureInfo.InvariantCulture);
    }

    /// <summary>
    /// Kodun ait olduğu adım: şimdiki, bir önceki veya bir sonraki. <paramref name="lastAccepted"/> ve
    /// ondan eski adımlar kabul edilmez; dönen adım saklanırsa kod bir daha geçmez.
    /// </summary>
    public static long? FindStep(byte[] key, string code, DateTimeOffset now, long? lastAccepted)
    {
        var given = Encoding.UTF8.GetBytes(string.Concat(code.Where(c => !char.IsWhiteSpace(c))));
        var current = StepAt(now);
        for (var step = current - 1; step <= current + 1; step++)
        {
            if (!(step <= lastAccepted)
                && CryptographicOperations.FixedTimeEquals(given, Encoding.UTF8.GetBytes(CodeAt(key, step))))
            {
                return step;
            }
        }

        return null;
    }

    /// <summary>Dolgusuz base32: doğrulama uygulamalarının elle girişte beklediği yazım.</summary>
    public static string ToBase32(ReadOnlySpan<byte> bytes)
    {
        var text = new StringBuilder();
        var buffer = 0;
        var bits = 0;
        foreach (var value in bytes)
        {
            buffer = (buffer << 8) | value;
            for (bits += 8; bits >= 5; bits -= 5)
            {
                text.Append(Base32Alphabet[(buffer >> (bits - 5)) & 31]);
            }

            buffer &= (1 << bits) - 1;
        }

        if (bits > 0)
        {
            text.Append(Base32Alphabet[(buffer << (5 - bits)) & 31]);
        }

        return text.ToString();
    }
}
