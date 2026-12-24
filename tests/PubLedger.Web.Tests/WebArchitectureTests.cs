using System.Reflection;
using Microsoft.AspNetCore.Razor.Hosting;
using PubLedger.Core.Shared;
using PubLedger.Tests.Architecture;
using Xunit;

namespace PubLedger.Web.Tests;

public class WebArchitectureTests
{
    private static readonly string[] _roots = ["PubLedger.Core", "PubLedger.Web"];

    private static readonly ArchUnitNET.Domain.Architecture _application =
        ArchitectureRules.Load(typeof(Roles).Assembly, typeof(Program).Assembly);

    [Fact]
    public void Application_Always_RespectsModuleBoundaries()
    {
        Assert.Contains(_application.Types, type => type.FullName == typeof(Program).FullName);
        Assert.Empty(ArchitectureRules.ModulesDependOnProfitability(_application, _roots));
        Assert.Empty(ArchitectureRules.CashRegisterAndInventoryReadOthers(_application, _roots));
    }

    /// <summary>Ad alanını yazmayan bir görünüm hiçbir modülden sayılmaz ve sınır kurallarından kaçar.</summary>
    [Fact]
    public void Views_Always_AreInTheirModuleNamespace()
    {
        var views = typeof(Program).Assembly.GetCustomAttributes<RazorCompiledItemAttribute>().ToList();

        Assert.Contains(views, view => view.Identifier == "/Shared/Pages/Index.cshtml");
        Assert.Contains(views, view => view.Identifier == "/Inventory/Pages/StockItems.cshtml");
        Assert.All(views, view => Assert.Equal(
            "PubLedger.Web" + view.Identifier[..view.Identifier.LastIndexOf('/')].Replace('/', '.'),
            view.Type.Namespace));
    }
}
