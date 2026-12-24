using Microsoft.AspNetCore.Identity;

namespace PubLedger.Web.Shared.Data;

public class AppUser : IdentityUser<long>
{
    /// <summary>Ekranda görünen ad; kullanıcı adından bağımsız ve serbesttir.</summary>
    public string DisplayName { get; set; } = "";
}
