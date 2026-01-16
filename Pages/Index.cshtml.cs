using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using System.Net.Http.Json;
using SlowDown.Models;
using Microsoft.AspNetCore.Mvc.Localization;
using System.Text.Json;
using Microsoft.Extensions.Localization;


namespace SlowDown.Pages
{
    public class IndexModel : PageModel
    {
        private readonly HttpClient _http;
        private readonly IStringLocalizer<IndexModel> _localizer;

        public IndexModel(IHttpClientFactory httpFactory, IStringLocalizer<IndexModel> localizer)
        {
            _http = httpFactory.CreateClient("backend");
            _localizer = localizer;
        }

        [BindProperty]
        public string Key { get; set; } = string.Empty;

        public string? Message { get; set; }

        public async Task<IActionResult> OnPost()
        {
            var response = await _http.PostAsJsonAsync("api/join/join", new { Key = this.Key });

            if (response.IsSuccessStatusCode)
            {
                var json = await response.Content.ReadFromJsonAsync<JsonElement>();

                TempData["Key"] = this.Key;
                TempData["CourseName"] = json.GetProperty("courseName").GetString();

                return RedirectToPage("/Luokkahuone");
            }
            else
            {
                Message = _localizer["KeyNotAvailable"];
                return Page();
            }
        }
    }
}
