// Kasıtlı ihlaller: ArchitectureTests her kuralın bunları gerçekten yakaladığını kanıtlar.
#pragma warning disable IDE0130, CA1812 // ad alanı bilerek klasörle uyuşmaz; tipler yalnız yansımayla okunur

namespace Microsoft.EntityFrameworkCore.ViolationFixture
{
    internal sealed class Target;
}

namespace Microsoft.AspNetCore.ViolationFixture
{
    internal sealed class Target;
}

namespace ClosedXML.ViolationFixture
{
    internal sealed class Target;
}

namespace Npgsql.ViolationFixture
{
    internal sealed class Target;
}

namespace PubLedger.Web.ViolationFixture
{
    internal sealed class Target;
}

namespace ViolationFixtures.Infrastructure
{
    internal sealed record UsesEfCore(Microsoft.EntityFrameworkCore.ViolationFixture.Target Value);

    internal sealed record UsesAspNetCore(Microsoft.AspNetCore.ViolationFixture.Target Value);

    internal sealed record UsesClosedXml(ClosedXML.ViolationFixture.Target Value);

    internal sealed record UsesNpgsql(Npgsql.ViolationFixture.Target Value);

    internal sealed record UsesWeb(PubLedger.Web.ViolationFixture.Target Value);
}

namespace ViolationFixtures.Modules.Shared
{
    internal sealed class SharedType;
}

namespace ViolationFixtures.Modules.Sales
{
    internal sealed record SalesReadsProfitability(Profitability.ProfitabilityType Value);

    internal sealed class SalesType;
}

namespace ViolationFixtures.Modules.Suppliers
{
    internal sealed class SuppliersType;
}

namespace ViolationFixtures.Modules.Profitability
{
    internal sealed class ProfitabilityType;

    internal sealed record AllowedReadsSales(Sales.SalesType Value);
}

namespace ViolationFixtures.Modules.CashRegister
{
    internal sealed class CashRegisterType;

    internal sealed record AllowedReadsSalesAndShared(Sales.SalesType Sales, Shared.SharedType Shared);

    internal sealed record CashReadsInventory(Inventory.InventoryType Value);
}

namespace ViolationFixtures.Modules.Inventory
{
    internal sealed class InventoryType;

    internal sealed record InventoryReadsCash(CashRegister.CashRegisterType Value);

    internal sealed record InventoryReadsSuppliers(Suppliers.SuppliersType Value);
}
