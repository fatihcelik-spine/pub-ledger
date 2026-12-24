using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using PubLedger.Web.Shared.Data;
using PubLedger.Web.Shared.Identity;

namespace PubLedger.Web.Shared.Pages;

/// <summary>Yeni telefonun anahtarı ve ilk kodu. Kodlar onaylanana kadar eski telefon geçerli kalır.</summary>
[Authorize(IdentitySetup.OwnerOnlyPolicy)]
public class SecurityPhoneModel(UserManager<AppUser> users, PendingSteps pending, TwoFactorService twoFactor) : PageModel
{
    [BindProperty]
    [Required(ErrorMessage = "Bu alan zorunludur.")]
    public string? Code { get; set; }

    public bool Failed { get; private set; }

    public AuthenticatorKey Key { get; private set; } = null!;

    public async Task<IActionResult> OnGetAsync()
    {
        var step = await pending.ReadChangeAsync(users.GetUserId(User));
        return step is { Kind: PendingKind.NewPhone, VerifiedStep: null }
            ? await ShowAsync(step)
            : LocalRedirect(PendingSteps.ChangePageOf(step));
    }

    public async Task<IActionResult> OnPostAsync()
    {
        var step = await pending.ReadChangeAsync(users.GetUserId(User));
        if (step is not { Kind: PendingKind.NewPhone, VerifiedStep: null })
        {
            return LocalRedirect(PendingSteps.ChangePageOf(step));
        }

        if (!ModelState.IsValid)
        {
            return await ShowAsync(step);
        }

        switch (await twoFactor.VerifyNewKeyAsync(step, Code!))
        {
            case StepOutcome.Accepted:
                return LocalRedirect(PendingSteps.NewCodesPath);
            case StepOutcome.Expired:
                return LocalRedirect(PendingSteps.SecurityPath);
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
