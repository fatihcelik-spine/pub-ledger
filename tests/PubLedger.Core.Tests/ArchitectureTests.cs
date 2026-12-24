using PubLedger.Core.Shared;
using PubLedger.Tests.Architecture;
using Xunit;

namespace PubLedger.Core.Tests;

public class ArchitectureTests
{
    private const string CoreRoot = "PubLedger.Core";
    private const string InfrastructureFixtures = "ViolationFixtures.Infrastructure";
    private const string ModuleFixtures = "ViolationFixtures.Modules";

    private static readonly ArchUnitNET.Domain.Architecture _core =
        ArchitectureRules.Load(typeof(Roles).Assembly);

    private static readonly ArchUnitNET.Domain.Architecture _fixtures =
        ArchitectureRules.Load(typeof(ArchitectureTests).Assembly);

    [Fact]
    public void Core_Always_HasNoInfrastructureDependency()
    {
        Assert.Contains(_core.Types, type => type.FullName == typeof(Roles).FullName);
        Assert.Empty(ArchitectureRules.CoreDependsOnInfrastructure(_core, CoreRoot));
    }

    [Fact]
    public void Core_Always_ReferencesOnlyTheBaseClassLibrary()
    {
        var references = typeof(Roles).Assembly.GetReferencedAssemblies().Select(assembly => assembly.Name!);

        Assert.All(references, name => Assert.StartsWith("System.", name, StringComparison.Ordinal));
    }

    [Fact]
    public void Core_Always_RespectsModuleBoundaries()
    {
        Assert.Empty(ArchitectureRules.ModulesDependOnProfitability(_core, CoreRoot));
        Assert.Empty(ArchitectureRules.CashRegisterAndInventoryReadOthers(_core, CoreRoot));
    }

    [Theory]
    [InlineData("UsesEfCore")]
    [InlineData("UsesAspNetCore")]
    [InlineData("UsesClosedXml")]
    [InlineData("UsesNpgsql")]
    [InlineData("UsesWeb")]
    public void InfrastructureRule_WhenViolated_ReportsTheType(string violator)
    {
        var violations = ArchitectureRules.CoreDependsOnInfrastructure(_fixtures, InfrastructureFixtures);

        Assert.Contains(violations, violation => violation.StartsWith($"{InfrastructureFixtures}.{violator} ->", StringComparison.Ordinal));
    }

    [Fact]
    public void ProfitabilityRule_WhenViolated_ReportsOnlyTheViolation()
    {
        var violations = ArchitectureRules.ModulesDependOnProfitability(_fixtures, ModuleFixtures);

        Assert.Equal(
            [$"{ModuleFixtures}.Sales.SalesReadsProfitability -> {ModuleFixtures}.Profitability.ProfitabilityType"],
            violations);
    }

    [Fact]
    public void CashAndInventoryRule_WhenViolated_ReportsOnlyTheViolations()
    {
        var violations = ArchitectureRules.CashRegisterAndInventoryReadOthers(_fixtures, ModuleFixtures);

        Assert.Equal(
            [
                $"{ModuleFixtures}.CashRegister.CashReadsInventory -> {ModuleFixtures}.Inventory.InventoryType",
                $"{ModuleFixtures}.Inventory.InventoryReadsCash -> {ModuleFixtures}.CashRegister.CashRegisterType",
                $"{ModuleFixtures}.Inventory.InventoryReadsSuppliers -> {ModuleFixtures}.Suppliers.SuppliersType",
            ],
            violations);
    }
}
