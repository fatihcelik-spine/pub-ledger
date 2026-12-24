using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using PubLedger.Web.Shared.Identity;

namespace PubLedger.Web.Shared.Pages;

/// <summary>Girişin ikinci adımı: doğrulama uygulamasının kodu. Anonim değildir, yarım girişi ister.</summary>
[Authorize(AuthenticationSchemes = PendingSteps.LoginScheme)]
public class LoginCodeModel(PendingSteps pending, TwoFactorService twoFactor) : PageModel
{
    [BindProperty]
    [Required(ErrorMessage = "Bu alan zorunludur.")]
    public string? Code { get; set; }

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

        switch (await twoFactor.CompleteLoginWithCodeAsync(step, Code!))
        {
            case StepOutcome.Accepted:
                // Önceki bir kurtarma kodlu girişten kalan mesaj bu girişe ait değildir.
                TempData.Remove(nameof(IndexModel.RecoveryLoginUserId));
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

    public async Task<IActionResult> OnPostCancelAsync()
    {
        await pending.ClearAsync(PendingSteps.LoginScheme);
        return LocalRedirect(IdentitySetup.LoginPath);
    }
}
