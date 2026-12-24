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

    public IActionResult OnGet() =>
        User.Identity?.IsAuthenticated == true ? RedirectToTarget() : Page();

    public async Task<IActionResult> OnPostAsync()
    {
        if (!ModelState.IsValid)
        {
            return Page();
        }

        if (await signIn.SignInAsync(UserName!, Password!))
        {
            return RedirectToTarget();
        }

        Failed = true;
        return Page();
    }

    /// <summary>Uygulama dışına işaret eden dönüş adresi yok sayılır.</summary>
    private LocalRedirectResult RedirectToTarget() =>
        LocalRedirect(Url.IsLocalUrl(ReturnUrl) ? ReturnUrl! : "/");
}
