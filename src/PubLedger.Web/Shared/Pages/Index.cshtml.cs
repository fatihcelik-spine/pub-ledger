using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using PubLedger.Web.Shared.Data;
using PubLedger.Web.Shared.Identity;

namespace PubLedger.Web.Shared.Pages;

public class IndexModel(UserManager<AppUser> users, SignInManager<AppUser> signIn) : PageModel
{
    public string DisplayName { get; private set; } = "";

    public string Role { get; private set; } = "";

    /// <summary>
    /// Kurtarma koduyla girişten ana sayfaya taşınır; oturum kimliğine konsa damga doğrulaması silerdi.
    /// </summary>
    [TempData]
    public bool UsedRecoveryCode { get; set; }

    public int? RemainingCodes { get; private set; }

    public async Task<IActionResult> OnGetAsync()
    {
        if (await users.GetUserAsync(User) is not { } user)
        {
            // Oturum geçerli ama hesap yok: çerez silinmezse giriş sayfası ile burası birbirine yönlenir.
            await signIn.SignOutAsync();
            return LocalRedirect(IdentitySetup.LoginPath);
        }

        DisplayName = user.DisplayName;
        RemainingCodes = UsedRecoveryCode ? user.RecoveryCodeHashes.Length : null;
        Role = (await users.GetRolesAsync(user)).Single();
        return Page();
    }
}
