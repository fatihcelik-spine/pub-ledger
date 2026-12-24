using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using PubLedger.Web.Shared.Data;
using PubLedger.Web.Shared.Identity;

namespace PubLedger.Web.Shared.Pages;

[Authorize(IdentitySetup.OwnerOnlyPolicy)]
public class SecurityModel(UserManager<AppUser> users) : PageModel
{
    /// <summary>Tamamlanan değişikliğin mesajı.</summary>
    [TempData]
    public string? SecurityMessage { get; set; }

    /// <summary>Süre dolduğu veya hesap kilitlendiği için değişiklik kaydedilmedi.</summary>
    [TempData]
    public bool ChangeFailed { get; set; }

    public int RemainingCodes { get; private set; }

    public async Task OnGetAsync() =>
        RemainingCodes = (await users.GetUserAsync(User))!.RecoveryCodeHashes.Length;
}
