using Microsoft.AspNetCore.Mvc.RazorPages;

namespace PubLedger.Web.Shared.Pages;

public class AccessDeniedModel : PageModel
{
    public void OnGet() => Response.StatusCode = StatusCodes.Status403Forbidden;
}
