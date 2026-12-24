using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using PubLedger.Web.Shared.Identity;

namespace PubLedger.Web.Shared.Pages;

[AllowAnonymous]
public class LoginModel(SignInService signIn) : PageModel
{
    private const string RequiredMessage = "Bu alan zorunludur.";

    [BindProperty]
    [Required(ErrorMessage = RequiredMessage)]
    public string? UserName { get; set; }

    [BindProperty]
    [Required(ErrorMessage = RequiredMessage)]
    public string? Password { get; set; }

    [BindProperty(Name = IdentitySetup.ReturnUrlParameter, SupportsGet = true)]
    public string? ReturnUrl { get; set; }

    public bool Failed { get; private set; }

    /// <summary>Yarım kalan girişin süresi dolduysa giriş sayfası bunu söyler.</summary>
    public bool Expired { get; private set; }

    public IActionResult OnGet([FromQuery(Name = PendingSteps.ExpiredParameter)] string? expired)
    {
        Expired = expired is not null;
        return User.Identity?.IsAuthenticated == true ? LocalRedirect(Target) : Page();
    }

    public async Task<IActionResult> OnPostAsync()
    {
        if (!ModelState.IsValid)
        {
            return Page();
        }

        switch (await signIn.SignInAsync(UserName!, Password!, Target))
        {
            case PasswordOutcome.SignedIn:
                return LocalRedirect(Target);
            case PasswordOutcome.CodeRequired:
                return LocalRedirect(PendingSteps.CodePath);
            case PasswordOutcome.SetupRequired:
                return LocalRedirect(PendingSteps.SetupPath);
            default:
                Failed = true;
                return Page();
        }
    }

    /// <summary>Uygulama dışına işaret eden dönüş adresi yok sayılır.</summary>
    private string Target => Url.IsLocalUrl(ReturnUrl) ? ReturnUrl! : "/";
}
