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
}
