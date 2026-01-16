using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace SlowDown.Pages
{
    [Authorize(Policy = "AdminOnly")]
    public class LogoutModel : PageModel
    {
        public async Task<IActionResult> OnPostAsync()
        {
            
            await HttpContext.SignOutAsync("AdminCookie");

            
            return RedirectToPage("/Opettajalogin");
        }
    }
}
