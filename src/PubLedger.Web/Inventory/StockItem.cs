using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using PubLedger.Core.Inventory;
using PubLedger.Core.Shared;

namespace PubLedger.Web.Inventory;

/// <summary>Depoda sayılan şey (docs/domain.md, Stok kalemi).</summary>
public class StockItem
{
    public const int MaxNameLength = 100;

    public long Id { get; private set; }

    public string Name { get; private set; } = "";

    /// <summary>Adın karşılaştırma anahtarı; iki kalemde aynı olamaz.</summary>
    public string NameKey { get; private set; } = "";

    public BaseUnit BaseUnit { get; set; }

    public bool IsActive { get; set; } = true;

    public void Rename(string name)
    {
        Name = Names.Clean(name);
        NameKey = Names.Key(name);
    }
}

internal sealed class StockItemConfiguration : IEntityTypeConfiguration<StockItem>
{
    public void Configure(EntityTypeBuilder<StockItem> builder)
    {
        builder.ToTable("stock_items");
        builder.Property(item => item.Name).HasMaxLength(StockItem.MaxNameLength);
        builder.Property(item => item.NameKey).HasMaxLength(StockItem.MaxNameLength);
        builder.HasIndex(item => item.NameKey).IsUnique();
        builder.Property(item => item.BaseUnit).HasMaxLength(10)
            .HasConversion(unit => unit.Symbol(), symbol => BaseUnits.Parse(symbol)!.Value);
    }
}
