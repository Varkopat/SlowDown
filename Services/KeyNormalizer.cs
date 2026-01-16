using System.Text;

namespace SlowDown.Services
{
    public static class KeyNormalizer
    {
        public static string Normalize(string? key)
        {
            return (key ?? string.Empty)
                .Trim()  
                .Normalize(NormalizationForm.FormC); 
        }
    }
}
