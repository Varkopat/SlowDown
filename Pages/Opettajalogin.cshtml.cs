using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.AspNetCore.Authentication;
using System.Security.Claims;
using SlowDown.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.Extensions.Localization;

namespace SlowDown.Pages
{
    [AllowAnonymous]
    public class OpettajaloginModel : PageModel
    {
        private readonly IAdminPasswordStore _passwordStore;
        private readonly IAdminPasswordService _passwordService;
        private readonly IStringLocalizer<OpettajaloginModel> _localizer;

        public OpettajaloginModel(
            IAdminPasswordStore passwordStore,
            IAdminPasswordService passwordService,
            IStringLocalizer<OpettajaloginModel> localizer)
        {
            _passwordStore = passwordStore;
            _passwordService = passwordService;
            _localizer = localizer;
        }

        [BindProperty]
        public string? Username { get; set; }

        [BindProperty]
        public string? Password { get; set; }

        public async Task<IActionResult> OnPostAsync()
        {
            if (!ModelState.IsValid)
                return Page();

            if (!string.Equals(Username, "admin", StringComparison.OrdinalIgnoreCase))
            {
                ModelState.AddModelError(string.Empty, _localizer["InvalidCredentials"]);
                return Page();
            }

            var storedHash = await _passwordStore.GetHashedPasswordAsync();

            if (string.IsNullOrEmpty(storedHash) || storedHash == "UNINITIALIZED")
            {
                ModelState.AddModelError(string.Empty, _localizer["PasswordNotInitialized"]);
                return Page();
            }

            var ok = _passwordService.Verify(storedHash, Password ?? string.Empty);

            if (!ok)
            {
                ModelState.AddModelError(string.Empty, _localizer["InvalidCredentials"]);
                return Page();
            }

            var claims = new List<Claim>
            {
                new Claim("IsAdmin", "true"),
                new Claim(ClaimTypes.Name, Username ?? "admin")
            };

            var identity = new ClaimsIdentity(claims, "AdminCookie");
            var principal = new ClaimsPrincipal(identity);

            await HttpContext.SignInAsync("AdminCookie", principal);

            return RedirectToPage("/Opettaja");
        }
    }
}
