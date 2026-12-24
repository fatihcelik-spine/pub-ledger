using ArchUnitNET.Loader;

namespace PubLedger.Tests.Architecture;

/// <summary>
/// docs/architecture.md, Forbidden dependencies 1–3. İki test projesine bağlantılı dosyadır:
/// Core.Tests çekirdeği, Web.Tests web projesini aynı kuralla denetler.
/// Her kural ihlalleri "Kaynak -> Hedef" olarak döner; boş liste = kural sağlanıyor.
/// </summary>
internal static class ArchitectureRules
{
    private const string CashRegister = "CashRegister";
    private const string Inventory = "Inventory";
    private const string Profitability = "Profitability";

    private static readonly string[] _infrastructure =
        ["Microsoft.EntityFrameworkCore", "Microsoft.AspNetCore", "ClosedXML", "Npgsql", "PubLedger.Web"];

    /// <summary>CashRegister ve Inventory kendileri dışında yalnız bunları okur.</summary>
    private static readonly string[] _readableByCashAndInventory = ["Sales", "Shared"];

    public static ArchUnitNET.Domain.Architecture Load(params System.Reflection.Assembly[] assemblies) =>
        new ArchLoader().LoadAssemblies(assemblies).Build();

    /// <summary>Kural 1: çekirdek hiçbir altyapı paketine ve web projesine bağımlı olamaz.</summary>
    public static IReadOnlyList<string> CoreDependsOnInfrastructure(
        ArchUnitNET.Domain.Architecture architecture, string coreRoot) =>
        Violations(
            architecture,
            source => IsUnder(source, coreRoot),
            (_, target) => _infrastructure.Any(prefix => IsUnder(target, prefix)));

    /// <summary>Kural 2: hiçbir modül Profitability'ye bağımlı olamaz.</summary>
    public static IReadOnlyList<string> ModulesDependOnProfitability(
        ArchUnitNET.Domain.Architecture architecture, params string[] roots) =>
        Violations(
            architecture,
            source => ModuleOf(source, roots) is not (null or Profitability),
            (_, target) => ModuleOf(target, roots) == Profitability);

    /// <summary>Kural 3: CashRegister ile Inventory birbirine bağımlı olamaz; yalnız Sales ve Shared'ı okur.</summary>
    public static IReadOnlyList<string> CashRegisterAndInventoryReadOthers(
        ArchUnitNET.Domain.Architecture architecture, params string[] roots) =>
        Violations(
            architecture,
            source => ModuleOf(source, roots) is CashRegister or Inventory,
            (source, target) => ModuleOf(target, roots) is { } module
                && module != ModuleOf(source, roots)
                && !_readableByCashAndInventory.Contains(module));

    private static List<string> Violations(
        ArchUnitNET.Domain.Architecture architecture,
        Func<string, bool> isSource,
        Func<string, string, bool> isForbidden) =>
        [.. architecture.Types
            .Where(type => isSource(type.Namespace.FullName))
            .SelectMany(type => type.Dependencies
                .Where(dependency => isForbidden(type.Namespace.FullName, dependency.Target.Namespace.FullName))
                .Select(dependency => $"{type.FullName} -> {dependency.Target.FullName}"))
            .Distinct()
            .Order(StringComparer.Ordinal)];

    /// <summary>"PubLedger.Core.Sales.X" → "Sales"; kökün kendisi veya başka bir ad alanı → null.</summary>
    private static string? ModuleOf(string typeNamespace, string[] roots)
    {
        var root = Array.Find(roots, candidate => typeNamespace.StartsWith(candidate + ".", StringComparison.Ordinal));
        return root is null ? null : typeNamespace[(root.Length + 1)..].Split('.')[0];
    }

    private static bool IsUnder(string typeNamespace, string prefix) =>
        typeNamespace == prefix || typeNamespace.StartsWith(prefix + ".", StringComparison.Ordinal);
}
