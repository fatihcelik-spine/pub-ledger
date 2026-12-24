using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using PubLedger.Web.Shared.Identity;

namespace PubLedger.Web.Shared.Pages;

/// <summary>İkinci adımı kurulu olmayan Sahip'in ilk girişi: telefonu tanıtma.</summary>
[Authorize(AuthenticationSchemes = PendingSteps.LoginScheme)]
public class LoginSetupModel(PendingSteps pending, TwoFactorService twoFactor) : PageModel
{
    [BindProperty]
    [Required(ErrorMessage = "Bu alan zorunludur.")]
    public string? Code { get; set; }

    public bool Failed { get; private set; }

    public AuthenticatorKey Key { get; private set; } = null!;

    public async Task<IActionResult> OnGetAsync()
    {
        var step = await pending.ReadAsync(PendingSteps.LoginScheme);
        return step is { Kind: PendingKind.LoginSetup, VerifiedStep: null }
            ? await ShowAsync(step)
            : LocalRedirect(PendingSteps.LoginPageOf(step));
    }

    public async Task<IActionResult> OnPostAsync()
    {
        var step = await pending.ReadAsync(PendingSteps.LoginScheme);
        if (step is not { Kind: PendingKind.LoginSetup, VerifiedStep: null })
        {
            return LocalRedirect(PendingSteps.LoginPageOf(step));
        }

        if (!ModelState.IsValid)
        {
            return await ShowAsync(step);
        }

        switch (await twoFactor.VerifyNewKeyAsync(step, Code!))
        {
            case StepOutcome.Accepted:
                return LocalRedirect(PendingSteps.SetupCodesPath);
            case StepOutcome.Expired:
                return LocalRedirect(PendingSteps.ExpiredLoginPath);
            default:
                Failed = true;
                Code = null;
                ModelState.Clear();
                return await ShowAsync(step);
        }
    }

    private async Task<PageResult> ShowAsync(PendingStep step)
    {
        Key = await twoFactor.DescribeAsync(step);
        return Page();
    }
}
