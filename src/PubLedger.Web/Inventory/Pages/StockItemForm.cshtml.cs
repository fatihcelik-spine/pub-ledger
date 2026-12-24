using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using PubLedger.Core.Inventory;
using PubLedger.Core.Shared;

namespace PubLedger.Web.Inventory.Pages;

/// <summary>Kimlik varsa düzenleme, yoksa ekleme formu.</summary>
public class StockItemFormModel(StockItemService stockItems) : PageModel
{
    private const string RequiredMessage = "Bu alan zorunludur.";

    [BindProperty]
    public string? Name { get; set; }

    [BindProperty]
    public string? Unit { get; set; }

    [TempData]
    public string? StockItemMessage { get; set; }

    public async Task<IActionResult> OnGetAsync([FromRoute] long? id)
    {
        if (id is null)
        {
            return Page();
        }

        if (await stockItems.FindAsync(id.Value) is not { } item)
        {
            return NotFound();
        }

        Name = item.Name;
        Unit = item.BaseUnit.Symbol();
        return Page();
    }

    public async Task<IActionResult> OnPostAsync([FromRoute] long? id)
    {
        if (id is not null && await stockItems.FindAsync(id.Value) is null)
        {
            return NotFound();
        }

        // Uzunluk temizlenmiş adda ölçülür (spec 0003, R-3); alan özniteliği yazılan metni ölçerdi.
        var name = Names.Clean(Name);
        if (name.Length == 0)
        {
            ModelState.AddModelError(nameof(Name), RequiredMessage);
        }
        else if (name.Length > StockItem.MaxNameLength)
        {
            ModelState.AddModelError(nameof(Name), $"Ad en fazla {StockItem.MaxNameLength} karakter olabilir.");
        }

        var unit = BaseUnits.Parse(Unit);
        if (unit is null)
        {
            ModelState.AddModelError(
                nameof(Unit), string.IsNullOrWhiteSpace(Unit) ? RequiredMessage : "Geçerli bir temel birim seçin.");
        }

        if (!ModelState.IsValid)
        {
            return Page();
        }

        var outcome = id is null
            ? await stockItems.AddAsync(name, unit!.Value)
            : await stockItems.UpdateAsync(id.Value, name, unit!.Value);
        switch (outcome)
        {
            case StockItemOutcome.Saved:
                StockItemMessage = id is null ? "Stok kalemi eklendi." : "Stok kalemi güncellendi.";
                return RedirectToPage("StockItems");
            case StockItemOutcome.NameTaken:
                ModelState.AddModelError(nameof(Name), "Bu adda bir stok kalemi zaten var.");
                return Page();
            case StockItemOutcome.NameTakenByPassive:
                ModelState.AddModelError(
                    nameof(Name), "Bu adda pasif bir stok kalemi var. Listeden yeniden aktife alabilirsiniz.");
                return Page();
            default:
                return NotFound();
        }
    }
}
