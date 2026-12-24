using System.Globalization;
using System.Text;

namespace PubLedger.Core.Shared;

/// <summary>Kullanıcının yazdığı adların tek temizleme ve karşılaştırma yeri (docs/conventions.md, Known traps).</summary>
public static class Names
{
    // Görünmeyen boşluklar (yapıştırılan metinle gelir) ve Normalize'da hata veren U+FFFE.
    private const string OtherSeparators = "\u200B\uFEFF\uFFFE";

    private static readonly CultureInfo _turkish = CultureInfo.GetCultureInfo("tr-TR");

    /// <summary>Uçlardaki boşlukları atar, aradakileri teke indirir; harflere dokunmaz.</summary>
    public static string Clean(string? typed)
    {
        // Kontrol karakterleri de ayırıcıdır: PostgreSQL metinde NUL kabul etmez.
        var separated = string.Concat((typed ?? "").Select(c =>
            char.IsWhiteSpace(c) || char.IsControl(c) || OtherSeparators.Contains(c) ? ' ' : c));

        // NFC: aynı görünen "ş" tek karakter de olabilir, "s" ile çengel de.
        return string.Join(' ', separated.Split(' ', StringSplitOptions.RemoveEmptyEntries))
            .Normalize(NormalizationForm.FormC);
    }

    /// <summary>Aynı sayılan adların ortak anahtarı: büyük/küçük harf Türkçe kurallarıyla gözetilmez.</summary>
    public static string Key(string? typed) => Clean(typed).ToUpper(_turkish);
}
