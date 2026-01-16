using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Authorization;
using Microsoft.Extensions.Localization;


namespace SlowDown.Pages
{
    [Authorize(Policy = "AdminOnly")]
    public class OpettajaModel : PageModel
    {
        private readonly HttpClient _http;
        private readonly IStringLocalizer<OpettajaModel> _localizer;

        [TempData]
        public string? PasswordChangedMessage { get; set; }

        [BindProperty(SupportsGet = true)]
        public bool PwdChanged { get; set; }

        public OpettajaModel(IHttpClientFactory httpFactory, IConfiguration config, IStringLocalizer<OpettajaModel> localizer)
        {
            _http = httpFactory.CreateClient("backend");
            _localizer = localizer;

            var adminApiKey = config["AdminApiKey"];
            if (!string.IsNullOrWhiteSpace(adminApiKey))
            {
                _http.DefaultRequestHeaders.Add("X-Admin-Key", adminApiKey);
            }
            else
            {

                Console.WriteLine("AdminApiKey missing in configuration!");
            }
        }


        [BindProperty] public string? ManualKey { get; set; }
        [BindProperty] public DateTime? ExpiresAtInput { get; set; }
        [BindProperty] public string? CourseName { get; set; }
        [BindProperty] public string? KeyToDelete { get; set; }
        [BindProperty] public string? KeyToExtend { get; set; }
        [BindProperty] public DateTime? NewExpiresAt { get; set; }


        public List<KeyResponse> CourseKeys { get; set; } = new();

        public string? Message { get; set; }
        public bool IsError { get; set; }

        public async Task OnGet()
        {

            CourseName = null;
            ManualKey = null;
            ExpiresAtInput = null;
            KeyToDelete = null;

            await LoadAllKeysAsync();
        }

        private async Task LoadAllKeysAsync()
        {
            try
            {

                var response = await _http.GetAsync("api/key/byCourse");

                if (response.IsSuccessStatusCode)
                {
                    CourseKeys = await response.Content.ReadFromJsonAsync<List<KeyResponse>>() ?? new();
                }
                else
                {
                    CourseKeys = new();
                }
                await CheckExpiredKeysAsync();
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Avainten lataus epäonnistui: {ex.Message}");
                CourseKeys = new();
            }
        }


        public async Task<IActionResult> OnPostGenerate()
        {
            if (string.IsNullOrWhiteSpace(CourseName))
            {
                Message = _localizer["CourseNameRequiredMessage"];
                IsError = true;
                await LoadAllKeysAsync();
                return Page();
            }

            string? expiresAtParam = ExpiresAtInput?.ToString("yyyy-MM-dd");

            var response = await _http.PostAsync(
                $"api/key/auto?courseName={CourseName}&expiresAt={expiresAtParam}",
                null
            );

            if (response.StatusCode == System.Net.HttpStatusCode.Conflict)
            {
                Message = await response.Content.ReadAsStringAsync();
                IsError = true;
                await LoadAllKeysAsync();
                return Page();
            }

            if (response.IsSuccessStatusCode)
            {
                Message = string.Format(_localizer["AutoKeyCreatedMessage"], CourseName);
                IsError = false;

                CourseName = null;
                ManualKey = null;
                ExpiresAtInput = null;

                return RedirectToPage("/Opettaja");
            }

            Message = _localizer["AutoKeyError"];
            IsError = true;

            await LoadAllKeysAsync();
            return Page();
        }


        public async Task<IActionResult> OnPostSet()
        {
            if (string.IsNullOrWhiteSpace(CourseName))
            {
                Message = _localizer["CourseNameRequiredMessage"];
                IsError = true;
                await LoadAllKeysAsync();
                return Page();
            }

            string? expiresAtParam = ExpiresAtInput?.ToString("yyyy-MM-dd");

            var response = await _http.PostAsJsonAsync(
                $"api/key/manual?courseName={CourseName}&expiresAt={expiresAtParam}",
                ManualKey
            );

            if (response.StatusCode == System.Net.HttpStatusCode.Conflict)
            {
                Message = _localizer["ManualKeyConflictMessage"];
                IsError = true;
                await LoadAllKeysAsync();
                return Page();
            }

            if (response.IsSuccessStatusCode)
            {
                Message = string.Format(_localizer["ManualKeyCreatedMessage"], CourseName);
                IsError = false;

                CourseName = null;
                ManualKey = null;
                ExpiresAtInput = null;

                return RedirectToPage("/Opettaja");
            }

            Message = _localizer["ManualKeyError"];
            IsError = true;

            await LoadAllKeysAsync();
            return Page();
        }



        public async Task<IActionResult> OnPostDelete()
        {
            if (string.IsNullOrWhiteSpace(KeyToDelete))
            {
                Message = _localizer["DeleteNoKeySelectedMessage"];
                IsError = true;
                await LoadAllKeysAsync();
                return Page();
            }

            try
            {
                var response = await _http.DeleteAsync($"api/key/delete?key={KeyToDelete}");
                var resultText = await response.Content.ReadAsStringAsync();

                if (response.IsSuccessStatusCode)
                {
                    Message = string.Format(_localizer["DeleteSuccessMessage"], KeyToDelete);
                    IsError = false;
                    Console.WriteLine($"[INFO] Avain {KeyToDelete} poistettu onnistuneesti. Palvelimen vastaus: {resultText}");
                }
                else
                {
                    Message = string.Format(_localizer["DeleteErrorMessage"], KeyToDelete);
                    IsError = true;
                    Console.WriteLine($"[ERROR] Poisto epäonnistui ({response.StatusCode}). Palvelimen vastaus: {resultText}");
                }
            }
            catch (Exception ex)
            {
                Message = string.Format(_localizer["DeleteExceptionMessage"], ex.Message);
                IsError = true;
                Console.WriteLine($"[EXCEPTION] {ex}");
            }

            await LoadAllKeysAsync();
            return Page();
        }

        public async Task<IActionResult> OnPostExtend()
        {
            if (string.IsNullOrWhiteSpace(KeyToExtend) || NewExpiresAt == null)
            {
                Message = _localizer["ExtendMissingDataMessage"];
                IsError = true;
                await LoadAllKeysAsync();
                return Page();
            }

            var url = $"api/key/extendTo?key={KeyToExtend}&expiresAt={NewExpiresAt:yyyy-MM-dd}";

            var response = await _http.PostAsync(url, null);

            if (!response.IsSuccessStatusCode)
            {
                Message = _localizer["ExtendErrorMessage"];
                IsError = true;
            }
            else
            {
                Message = _localizer["ExtendSuccessMessage"];
                IsError = false;
            }

            await LoadAllKeysAsync();
            return Page();
        }

        private async Task CheckExpiredKeysAsync()
        {
            foreach (var key in CourseKeys)
            {
                if (key.ExpiresAt.HasValue && key.ExpiresAt.Value < DateTime.UtcNow)
                {
                    Console.WriteLine($"Avain {key.Key} kurssilla {key.CourseName} on vanhentunut.");
                }
            }
        }
        public class KeyResponse
        {
            public string? Key { get; set; }
            public string? CourseName { get; set; }
            public DateTime? CreatedAt { get; set; }
            public DateTime? ExpiresAt { get; set; }
        }
    }
}
