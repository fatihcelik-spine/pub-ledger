using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using PubLedger.Web.Shared.Data;
using PubLedger.Web.Shared.Identity;

namespace PubLedger.Web.Shared.Pages;

/// <summary>Yeni kurtarma kodları. Onaylanınca eski kodlar (ve varsa eski telefon) geçersiz olur.</summary>
[Authorize(IdentitySetup.OwnerOnlyPolicy)]
public class SecurityCodesModel(UserManager<AppUser> users, PendingSteps pending, TwoFactorService twoFactor) : PageModel
{
    [TempData]
    public string? SecurityMessage { get; set; }

    /// <summary>Güvenlik sayfası uyarıyı bununla gösterir (<see cref="SecurityModel.ChangeFailed"/>).</summary>
    [TempData]
    public bool ChangeFailed { get; set; }

    public IReadOnlyList<string> Codes { get; private set; } = [];

    public async Task<IActionResult> OnGetAsync()
    {
        var step = await pending.ReadChangeAsync(users.GetUserId(User));
        if (step is null || !IsReady(step))
        {
            return await LeaveAsync(step);
        }

        Codes = step.NewRecoveryCodes;
        return Page();
    }

    public async Task<IActionResult> OnPostAsync()
    {
        var step = await pending.ReadChangeAsync(users.GetUserId(User));
        if (step is null || !IsReady(step))
        {
            return await LeaveAsync(step);
        }

        if (await twoFactor.ConfirmAsync(step) != StepOutcome.Accepted)
        {
            return await LeaveAsync(null);
        }

        SecurityMessage = step.Kind == PendingKind.NewPhone
            ? "Yeni telefon tanıtıldı."
            : "Kurtarma kodları yenilendi.";
        return LocalRedirect(PendingSteps.SecurityPath);
    }

    /// <param name="step">Sürmekte olan değişiklik; null ise değişiklik tamamlanamadı.</param>
    private async Task<IActionResult> LeaveAsync(PendingStep? step)
    {
        ChangeFailed = step is null && await pending.AbandonChangeAsync();
        return LocalRedirect(PendingSteps.ChangePageOf(step));
    }

    private static bool IsReady(PendingStep step) => PendingSteps.ChangePageOf(step) == PendingSteps.NewCodesPath;
}
