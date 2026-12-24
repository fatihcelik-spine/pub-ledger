using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using PubLedger.Web.Shared.Identity;

namespace PubLedger.Web.Shared.Pages;

/// <summary>Kurulumun son adımı: kurtarma kodları. Onaylanınca ikinci adım kurulur ve oturum açılır.</summary>
[Authorize(AuthenticationSchemes = PendingSteps.LoginScheme)]
public class LoginSetupCodesModel(PendingSteps pending, TwoFactorService twoFactor) : PageModel
{
    public IReadOnlyList<string> Codes { get; private set; } = [];

    public async Task<IActionResult> OnGetAsync()
    {
        var step = await pending.ReadAsync(PendingSteps.LoginScheme);
        if (step is not { Kind: PendingKind.LoginSetup, VerifiedStep: not null })
        {
            return LocalRedirect(PendingSteps.LoginPageOf(step));
        }

        Codes = step.NewRecoveryCodes;
        return Page();
    }

    public async Task<IActionResult> OnPostAsync()
    {
        var step = await pending.ReadAsync(PendingSteps.LoginScheme);
        if (step is not { Kind: PendingKind.LoginSetup, VerifiedStep: not null })
        {
            return LocalRedirect(PendingSteps.LoginPageOf(step));
        }

        return LocalRedirect(await twoFactor.ConfirmAsync(step) == StepOutcome.Accepted
            ? step.ReturnUrl
            : PendingSteps.ExpiredLoginPath);
    }
}
