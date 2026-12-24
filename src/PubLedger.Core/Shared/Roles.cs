namespace PubLedger.Core.Shared;

/// <summary>Uygulamadaki rollerin tamamı (izin listesi): başka rol yoktur.</summary>
public static class Roles
{
    public const string Owner = "Sahip";
    public const string Manager = "Müdür";

    public static IReadOnlyList<string> All { get; } = [Owner, Manager];
}
