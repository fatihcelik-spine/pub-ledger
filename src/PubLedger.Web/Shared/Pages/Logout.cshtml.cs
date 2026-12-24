using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using PubLedger.Web.Shared.Data;
using PubLedger.Web.Shared.Identity;

namespace PubLedger.Web.Shared.Pages;

public class LogoutModel(SignInManager<AppUser> signIn) : PageModel
{
    /// <summary>Oturumu düşmüşken "Çıkış"a basan kullanıcı girişten sonra buraya GET ile döner.</summary>
    public IActionResult OnGet() => LocalRedirect("/");

    public async Task<IActionResult> OnPostAsync()
    {
        await signIn.SignOutAsync();
        return LocalRedirect(IdentitySetup.LoginPath);
    }
}
