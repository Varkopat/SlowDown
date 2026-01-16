using Microsoft.AspNetCore.Mvc.RazorPages;

namespace SlowDown.Pages
{
    public class LuokkahuoneModel : PageModel
    {
        public string? JoinedKey { get; set; }
        public string? CourseName { get; set; }

        public void OnGet()
        {
            
            if (TempData.ContainsKey("Key"))
            {
                JoinedKey = TempData.Peek("Key")?.ToString();
            }

            if (TempData.ContainsKey("CourseName"))
            {
                CourseName = TempData.Peek("CourseName")?.ToString();
            }

        }
    }
}
