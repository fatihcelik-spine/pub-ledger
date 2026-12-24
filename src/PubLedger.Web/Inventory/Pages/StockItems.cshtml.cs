using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace PubLedger.Web.Inventory.Pages;

public class StockItemsModel(StockItemService stockItems) : PageModel
{
    /// <summary>Tamamlanan işlemin mesajı.</summary>
    [TempData]
    public string? StockItemMessage { get; set; }

    public IReadOnlyList<StockItem> Active { get; private set; } = [];

    public IReadOnlyList<StockItem> Passive { get; private set; } = [];

    public async Task OnGetAsync()
    {
        var items = await stockItems.ListAsync();
        Active = [.. items.Where(item => item.IsActive)];
        Passive = [.. items.Where(item => !item.IsActive)];
    }

    public Task<IActionResult> OnPostDeactivateAsync(long id) => SetActiveAsync(id, false, "Stok kalemi pasife alındı.");

    public Task<IActionResult> OnPostActivateAsync(long id) => SetActiveAsync(id, true, "Stok kalemi aktife alındı.");

    private async Task<IActionResult> SetActiveAsync(long id, bool active, string message)
    {
        if (!await stockItems.SetActiveAsync(id, active))
        {
            return NotFound();
        }

        StockItemMessage = message;
        return RedirectToPage();
    }
}
