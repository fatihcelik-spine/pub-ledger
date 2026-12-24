using System.ComponentModel.DataAnnotations;
using System.Globalization;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using PubLedger.Web.Shared.Identity;

namespace PubLedger.Web.Shared.Pages;

/// <summary>Girişin ikinci adımı, telefon yokken: tek kullanımlık kurtarma kodu.</summary>
[Authorize(AuthenticationSchemes = PendingSteps.LoginScheme)]
public class LoginRecoveryModel(PendingSteps pending, TwoFactorService twoFactor) : PageModel
{
    [BindProperty]
    [Required(ErrorMessage = "Bu alan zorunludur.")]
    public string? Code { get; set; }

    /// <summary>Ana sayfa kalan kod sayısını bununla gösterir (<see cref="IndexModel.RecoveryLoginUserId"/>).</summary>
    [TempData]
    public string? RecoveryLoginUserId { get; set; }

    public bool Failed { get; private set; }

    public async Task<IActionResult> OnGetAsync()
    {
        var step = await pending.ReadAsync(PendingSteps.LoginScheme);
        return step?.Kind == PendingKind.LoginCode ? Page() : LocalRedirect(PendingSteps.LoginPageOf(step));
    }

    public async Task<IActionResult> OnPostAsync()
    {
        var step = await pending.ReadAsync(PendingSteps.LoginScheme);
        if (step?.Kind != PendingKind.LoginCode)
        {
            return LocalRedirect(PendingSteps.LoginPageOf(step));
        }

        if (!ModelState.IsValid)
        {
            return Page();
        }

        switch (await twoFactor.CompleteLoginWithRecoveryCodeAsync(step, Code!))
        {
            case StepOutcome.Accepted:
                RecoveryLoginUserId = step.UserId.ToString(CultureInfo.InvariantCulture);
                return LocalRedirect(step.ReturnUrl);
            case StepOutcome.Expired:
                return LocalRedirect(PendingSteps.ExpiredLoginPath);
            default:
                Failed = true;
                Code = null;
                ModelState.Clear();
                return Page();
        }
    }
}
