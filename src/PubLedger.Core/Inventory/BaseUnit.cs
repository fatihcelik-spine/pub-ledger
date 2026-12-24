namespace PubLedger.Core.Inventory;

/// <summary>Stok kaleminin temel birimi (BR-10).</summary>
public enum BaseUnit
{
    Milliliter,
    Gram,
    Piece,
}

/// <summary>Temel birimlerin yazılışı: ekranda, formda ve veritabanında aynıdır.</summary>
public static class BaseUnits
{
    private static readonly (BaseUnit Unit, string Symbol)[] _all =
        [(BaseUnit.Milliliter, "ml"), (BaseUnit.Gram, "g"), (BaseUnit.Piece, "adet")];

    public static IReadOnlyList<string> Symbols { get; } = [.. _all.Select(entry => entry.Symbol)];

    public static string Symbol(this BaseUnit unit) => _all.Single(entry => entry.Unit == unit).Symbol;

    /// <returns>Yazılış listede yoksa null.</returns>
    public static BaseUnit? Parse(string? symbol) =>
        Array.Find(_all, entry => entry.Symbol == symbol) is { Symbol: not null } found ? found.Unit : null;
}
