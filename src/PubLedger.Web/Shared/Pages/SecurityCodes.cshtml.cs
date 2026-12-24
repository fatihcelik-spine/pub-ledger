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

    public IReadOnlyList<string> Codes { get; private set; } = [];

    public async Task<IActionResult> OnGetAsync()
    {
        var step = await pending.ReadChangeAsync(users.GetUserId(User));
        if (step is null || !IsReady(step))
        {
            return LocalRedirect(PendingSteps.ChangePageOf(step));
        }

        Codes = step.NewRecoveryCodes;
        return Page();
    }

    public async Task<IActionResult> OnPostAsync()
    {
        var step = await pending.ReadChangeAsync(users.GetUserId(User));
        if (step is null || !IsReady(step))
        {
            return LocalRedirect(PendingSteps.ChangePageOf(step));
        }

        if (await twoFactor.ConfirmAsync(step) == StepOutcome.Accepted)
        {
            SecurityMessage = step.Kind == PendingKind.NewPhone
                ? "Yeni telefon tanıtıldı."
                : "Kurtarma kodları yenilendi.";
        }

        return LocalRedirect(PendingSteps.SecurityPath);
    }

    private static bool IsReady(PendingStep step) => PendingSteps.ChangePageOf(step) == PendingSteps.NewCodesPath;
}
