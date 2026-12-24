using System.ComponentModel.DataAnnotations;
using System.Globalization;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using PubLedger.Web.Shared.Data;
using PubLedger.Web.Shared.Identity;

namespace PubLedger.Web.Shared.Pages;

/// <summary>Güvenlik değişikliğinden önce kimliği yeniden doğrular: parola ve kod birlikte.</summary>
[Authorize(IdentitySetup.OwnerOnlyPolicy)]
public class SecurityVerifyModel(UserManager<AppUser> users, TwoFactorService twoFactor) : PageModel
{
    public const string Phone = "telefon";
    public const string Codes = "kodlar";

    private const string RequiredMessage = "Bu alan zorunludur.";

    [BindProperty(Name = "islem", SupportsGet = true)]
    public string? Operation { get; set; }

    [BindProperty]
    [Required(ErrorMessage = RequiredMessage)]
    public string? Password { get; set; }

    [BindProperty]
    [Required(ErrorMessage = RequiredMessage)]
    public string? Code { get; set; }

    public bool Failed { get; private set; }

    public PendingKind? Kind => Operation switch
    {
        Phone => PendingKind.NewPhone,
        Codes => PendingKind.NewRecoveryCodes,
        _ => null,
    };

    public IActionResult OnGet() => Kind is null ? LocalRedirect(PendingSteps.SecurityPath) : Page();

    public async Task<IActionResult> OnPostAsync()
    {
        if (Kind is not { } kind)
        {
            return LocalRedirect(PendingSteps.SecurityPath);
        }

        if (!ModelState.IsValid)
        {
            return Page();
        }

        var userId = long.Parse(users.GetUserId(User)!, CultureInfo.InvariantCulture);
        switch (await twoFactor.BeginChangeAsync(userId, kind, Password!, Code!))
        {
            case StepOutcome.Accepted:
                return LocalRedirect(kind == PendingKind.NewPhone ? PendingSteps.NewPhonePath : PendingSteps.NewCodesPath);
            case StepOutcome.Expired:
                return LocalRedirect(PendingSteps.SecurityPath);
            default:
                Failed = true;
                Code = null;
                ModelState.Clear();
                return Page();
        }
    }
}
