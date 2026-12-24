using Microsoft.AspNetCore.Identity;

namespace PubLedger.Web.Shared.Identity;

/// <summary>
/// Harf farkı gözetmeyen karşılaştırma. Türkçe klavye "idil"i "İdil" yapabildiği için i, ı, I ve İ
/// aynı sayılır; kalan harfler kültürden bağımsız büyütülür.
/// </summary>
public sealed class UserNameNormalizer : ILookupNormalizer
{
    public string? NormalizeName(string? name) =>
        name?.Trim().Replace('ı', 'I').Replace('İ', 'I').ToUpperInvariant();

    public string? NormalizeEmail(string? email) => NormalizeName(email);
}
