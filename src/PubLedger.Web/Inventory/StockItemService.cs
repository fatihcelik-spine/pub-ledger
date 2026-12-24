using System.Globalization;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using PubLedger.Core.Inventory;
using PubLedger.Web.Shared.Data;

namespace PubLedger.Web.Inventory;

public enum StockItemOutcome
{
    Saved,
    NameTaken,

    /// <summary>Ad, pasif bir kalemde kullanılıyor.</summary>
    NameTakenByPassive,
    NotFound,
}

/// <summary>Stok kalemi listesinin bakımı. Adı ve birimi doğrulanmış olarak alır.</summary>
public class StockItemService(AppDbContext db)
{
    private static readonly StringComparer _alphabetical =
        StringComparer.Create(CultureInfo.GetCultureInfo("tr-TR"), ignoreCase: true);

    /// <summary>Aktif ve pasif bütün kalemler, Türkçe alfabe sırasında.</summary>
    public async Task<IReadOnlyList<StockItem>> ListAsync() =>
        [.. (await db.Set<StockItem>().AsNoTracking().ToListAsync()).OrderBy(item => item.Name, _alphabetical)];

    public Task<StockItem?> FindAsync(long id) =>
        db.Set<StockItem>().AsNoTracking().SingleOrDefaultAsync(item => item.Id == id);

    public Task<StockItemOutcome> AddAsync(string name, BaseUnit unit)
    {
        var item = new StockItem();
        db.Add(item);
        return SaveAsync(item, name, unit);
    }

    public async Task<StockItemOutcome> UpdateAsync(long id, string name, BaseUnit unit) =>
        await db.Set<StockItem>().SingleOrDefaultAsync(item => item.Id == id) is { } item
            ? await SaveAsync(item, name, unit)
            : StockItemOutcome.NotFound;

    /// <returns>Kalem yoksa false. Kalem zaten istenen durumdaysa bir şey değişmez.</returns>
    public async Task<bool> SetActiveAsync(long id, bool active) =>
        await db.Set<StockItem>().Where(item => item.Id == id)
            .ExecuteUpdateAsync(update => update.SetProperty(item => item.IsActive, active)) == 1;

    private async Task<StockItemOutcome> SaveAsync(StockItem item, string name, BaseUnit unit)
    {
        item.Rename(name);
        item.BaseUnit = unit;
        if (await FindNameTakenAsync(item) is { } taken)
        {
            return taken;
        }

        try
        {
            await db.SaveChangesAsync();
            return StockItemOutcome.Saved;
        }
        catch (DbUpdateException exception)
            when (exception.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation })
        {
            // Aynı ad, denetimle kayıt arasında başka bir istekle kaydedildi.
            return await FindNameTakenAsync(item) ?? StockItemOutcome.NameTaken;
        }
    }

    private async Task<StockItemOutcome?> FindNameTakenAsync(StockItem item)
    {
        var other = await db.Set<StockItem>().AsNoTracking()
            .SingleOrDefaultAsync(other => other.NameKey == item.NameKey && other.Id != item.Id);
        return other switch
        {
            null => null,
            { IsActive: true } => StockItemOutcome.NameTaken,
            _ => StockItemOutcome.NameTakenByPassive,
        };
    }
}
