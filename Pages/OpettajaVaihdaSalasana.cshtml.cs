using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using SlowDown.Services; 
using Microsoft.Extensions.Localization;

namespace SlowDown.Pages
{
    [Authorize(Policy = "AdminOnly")]
    public class OpettajaVaihdaSalasanaModel : PageModel
    {
        private readonly IAdminPasswordStore _passwordStore;
        private readonly IAdminPasswordService _passwordService;
        private readonly IStringLocalizer<OpettajaVaihdaSalasanaModel> _localizer;



        public OpettajaVaihdaSalasanaModel(
            IAdminPasswordStore passwordStore,
            IAdminPasswordService passwordService,
            IStringLocalizer<OpettajaVaihdaSalasanaModel> localizer)
        {
            _passwordStore = passwordStore;
            _passwordService = passwordService;
            _localizer = localizer;
        }

        [BindProperty]
        public string? CurrentPassword { get; set; }

        [BindProperty]
        public string? NewPassword { get; set; }

        [BindProperty]
        public string? ConfirmPassword { get; set; }

        [TempData]
        public string? PasswordChangedMessage { get; set; }

       

        public async Task<IActionResult> OnPostAsync()
        {
            if (!ModelState.IsValid)
                return Page();

            if (string.IsNullOrWhiteSpace(CurrentPassword) ||
                string.IsNullOrWhiteSpace(NewPassword) ||
                string.IsNullOrWhiteSpace(ConfirmPassword))
            {
                ModelState.AddModelError(string.Empty, _localizer["AllFieldsRequired"]);
                return Page();
            }

            if (NewPassword != ConfirmPassword)
            {
                ModelState.AddModelError(string.Empty, _localizer["PasswordsDoNotMatch"]);
                return Page();
            }

            var storedHash = await _passwordStore.GetHashedPasswordAsync();
            if (string.IsNullOrEmpty(storedHash) || storedHash == "UNINITIALIZED")
            {
                ModelState.AddModelError(string.Empty, _localizer["PasswordNotInitialized"]);
                return Page();
            }
          
            var ok = _passwordService.Verify(storedHash, CurrentPassword);
            if (!ok)
            {
                ModelState.AddModelError(string.Empty, _localizer["CurrentPasswordInvalid"]);
                return Page();
            }
           
            var newHash = _passwordService.Hash(NewPassword);
            await _passwordStore.SetHashedPasswordAsync(newHash);

            PasswordChangedMessage = _localizer["PasswordChangeSuccess"];
            return RedirectToPage("/Opettaja", new { pwdChanged = true });
        }
    }
}
