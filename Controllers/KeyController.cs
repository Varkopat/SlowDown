using Microsoft.AspNetCore.Mvc;
using SlowDown.Models;
using Azure.Storage.Blobs;
using System.Text.Json;

namespace SlowDown.Controllers
{
    [ApiController]
    [Route("api/[controller]")]
    public class KeyController : ControllerBase
    {
        private static CourseKey? _currentKey;
        private readonly BlobServiceClient _blobServiceClient;
        private readonly string _adminApiKey;

        private readonly string _containerName;

        private const string BlobName = "coursekey.json";

        public KeyController(BlobServiceClient blobServiceClient, IConfiguration config)
        {
             _blobServiceClient = blobServiceClient;

            _adminApiKey = config["AdminApiKey"]
                 ?? throw new InvalidOperationException("AdminApiKey puuttuu konfiguraatiosta.");

            _containerName = config["Azure:BlobContainerName"]
                ?? throw new InvalidOperationException("Azure:BlobContainerName puuttuu konfiguraatiosta.");
        }

        
        private bool IsAdminRequest()
        {
            if (!Request.Headers.TryGetValue("X-Admin-Key", out var keyFromHeader))
                return false;

            return string.Equals(
                keyFromHeader.ToString(),
                _adminApiKey,
                StringComparison.Ordinal
            );
        }

        private IActionResult? ForbidIfNotAdmin()
        {
            if (!IsAdminRequest())
            {
                return Unauthorized(new { message = "Admin API key puuttuu tai on virheellinen." });
            }

            return null;
        }

        
        [HttpPost("auto")]
        public async Task<IActionResult> CreateAutoKey(
            [FromQuery] string courseName,
            [FromQuery] DateTime? expiresAt,
            [FromQuery] int validDays = 30)
        {
            var fail = ForbidIfNotAdmin();
            if (fail != null) return fail;

            if (string.IsNullOrWhiteSpace(courseName))
                return BadRequest("Kurssin nimi on pakollinen.");

            if (expiresAt.HasValue && expiresAt.Value < DateTime.UtcNow.Date)
                return BadRequest("Voimassaolopäivä ei voi olla menneisyydessä.");

            courseName = courseName.Trim();

            var keys = await LoadAllKeysAsync() ?? new();

            
            if (keys.Any(k =>
                k.CourseName.Equals(courseName, StringComparison.OrdinalIgnoreCase) &&
                (!k.ExpiresAt.HasValue || k.ExpiresAt.Value > DateTime.UtcNow)))
            {
                return Conflict($"Kurssille '{courseName}' on jo aktiivinen avain.");
            }

            
            var proposedKey = Guid.NewGuid().ToString().Substring(0, 6);
            if (keys.Any(k =>
                k.Key.Equals(proposedKey, StringComparison.OrdinalIgnoreCase) &&
                (!k.ExpiresAt.HasValue || k.ExpiresAt.Value > DateTime.UtcNow)))
            {
                return Conflict($"Kurssille '{courseName}' on jo aktiivinen avain.");
            }

     var generatedKey = proposedKey;
    _currentKey = new CourseKey
    {
        Key = generatedKey,
        CourseName = courseName,
        CreatedAt = DateTime.UtcNow,
        ExpiresAt = (
            expiresAt.HasValue
                ? expiresAt.Value
                : DateTime.UtcNow.AddMonths(6) 
        )
        
        .Date
        .ToLocalTime() 
        .Date
        .AddHours(23).AddMinutes(59)
        .ToUniversalTime() 
    };

    await AddKeyToListAsync(_currentKey);
    return Ok(_currentKey);
}
        
        [HttpPost("manual")]
        public async Task<IActionResult> CreateManualKey(
            [FromQuery] string courseName,
            [FromBody] string key,
            [FromQuery] DateTime? expiresAt,
            [FromQuery] int validDays = 30)
        {
            var fail = ForbidIfNotAdmin();
            if (fail != null) return fail;

            if (string.IsNullOrWhiteSpace(courseName))
                return BadRequest("Kurssin nimi on pakollinen.");
            if (string.IsNullOrWhiteSpace(key))
                return BadRequest("Avain ei voi olla tyhjä.");

            if (expiresAt.HasValue && expiresAt.Value < DateTime.UtcNow.Date)
                return BadRequest("Voimassaolopäivä ei voi olla menneisyydessä.");

            courseName = courseName.Trim();
            key = key.Trim();

            var keys = await LoadAllKeysAsync() ?? new();

            
            if (keys.Any(k =>
                k.CourseName.Equals(courseName, StringComparison.OrdinalIgnoreCase) &&
                (!k.ExpiresAt.HasValue || k.ExpiresAt.Value > DateTime.UtcNow)))
            {
                return Conflict($"Kurssille '{courseName}' on jo aktiivinen avain.");
            }

            
            if (keys.Any(k =>
                k.Key.Equals(key, StringComparison.OrdinalIgnoreCase) &&
                (!k.ExpiresAt.HasValue || k.ExpiresAt.Value > DateTime.UtcNow)))
            {
                return Conflict($"Avain '{key}' on jo käytössä toisella kurssilla.");
            }

_currentKey = new CourseKey
    {
        Key = key,
        CourseName = courseName,
        CreatedAt = DateTime.UtcNow,
        ExpiresAt = (
            expiresAt.HasValue
                ? expiresAt.Value
                : DateTime.UtcNow.AddMonths(6) 
        )
        
        .Date
        .ToLocalTime()
        .Date
        .AddHours(23)
        .AddMinutes(59)
        .ToUniversalTime()
    };

    await AddKeyToListAsync(_currentKey);
    return Ok(_currentKey);

}
        
        [HttpGet("current")]
        public async Task<IActionResult> GetCurrentKey()
        {
            if (_currentKey == null)
                _currentKey = await LoadLatestKeyAsync();

            if (_currentKey == null)
                return NotFound(new { message = "Ei voimassa olevaa avainta." });

            if (_currentKey.ExpiresAt.HasValue && _currentKey.ExpiresAt.Value < DateTime.UtcNow)
            {
                _currentKey = null;
                return NotFound(new { message = "Avain on vanhentunut." });
            }

            return Ok(_currentKey);
        }

        
        [HttpGet("byCourse")]
        public async Task<IActionResult> GetKeysByCourse([FromQuery] string? courseName)
        {
            var fail = ForbidIfNotAdmin();
            if (fail != null) return fail;

            var keys = await LoadAllKeysAsync();
            if (keys == null || !keys.Any())
                return NotFound(new { message = "Yhtään avainta ei löytynyt." });

            if (string.IsNullOrWhiteSpace(courseName) ||
                courseName.Equals("all", StringComparison.OrdinalIgnoreCase))
                return Ok(keys.OrderByDescending(k => k.CreatedAt));

            var courseKeys = keys
                .Where(k => k.CourseName.Equals(courseName, StringComparison.OrdinalIgnoreCase))
                .OrderByDescending(k => k.CreatedAt)
                .ToList();

            if (!courseKeys.Any())
                return NotFound(new { message = $"Kurssilla '{courseName}' ei ole avaimia." });

            return Ok(courseKeys);
        }

        
[HttpPost("extendTo")]
public async Task<IActionResult> ExtendKeyTo(
    [FromQuery] string key,
    [FromQuery] DateTime? expiresAt)
{
   
    var keys = await LoadAllKeysAsync();
    var target = keys?.FirstOrDefault(k => k.Key == key);

    if (target == null)
        return NotFound(new { message = "Avainta ei löytynyt." });

    
    DateTime localDate = DateTime.SpecifyKind(expiresAt.Value.Date, DateTimeKind.Local);
    
    
    var expiresLocal = localDate.AddHours(23).AddMinutes(59);
    
    
    target.ExpiresAt = expiresLocal.ToUniversalTime();

    await SaveAllKeysAsync(keys);

    Console.WriteLine($" Avaimen {key} voimassaolo päivitetty {target.ExpiresAt}");
    return Ok(new
    {
        message = "Avaimen voimassaolo päivitetty onnistuneesti.",
        target.Key,
        target.CourseName,
        target.ExpiresAt
    });
}

        
        [HttpDelete("delete")]
        public async Task<IActionResult> DeleteKey([FromQuery] string key)
        {
            var fail = ForbidIfNotAdmin();
            if (fail != null) return fail;

            if (string.IsNullOrWhiteSpace(key))
                return BadRequest(new { message = "Avain on pakollinen." });

            var keys = await LoadAllKeysAsync();
            if (keys == null || keys.Count == 0)
                return NotFound(new { message = "Ei avaimia poistettavaksi." });

            var target = keys.FirstOrDefault(k => k.Key == key);
            if (target == null)
                return NotFound(new { message = "Avainta ei löytynyt." });

            keys.Remove(target);
            await SaveAllKeysAsync(keys);

            Console.WriteLine($"Avain {key} poistettu pysyvästi.");

            return Ok(new { message = $"Avain {key} poistettu onnistuneesti." });
        }

        
        private async Task AddKeyToListAsync(CourseKey newKey)
        {
            try
            {
                Console.WriteLine($" Lisätään avain {newKey.Key} kurssille {newKey.CourseName}");

                var container = _blobServiceClient.GetBlobContainerClient(_containerName);
                await container.CreateIfNotExistsAsync();

                var blob = container.GetBlobClient(BlobName);

                
                List<CourseKey> keys = new();
                if (await blob.ExistsAsync())
                {
                    var data = await blob.DownloadContentAsync();
                    var json = data.Value.Content.ToString();

                    if (!string.IsNullOrWhiteSpace(json))
                    {
                        try
                        {
                            keys = JsonSerializer.Deserialize<List<CourseKey>>(json) ?? new();
                        }
                        catch
                        {
                            
                            var singleKey = JsonSerializer.Deserialize<CourseKey>(json);
                            if (singleKey != null)
                                keys = new List<CourseKey> { singleKey };
                        }
                    }
                }

                
                keys.Add(newKey);

                
                var updatedJson = JsonSerializer.Serialize(keys, new JsonSerializerOptions { WriteIndented = true });
                using var stream = new MemoryStream(System.Text.Encoding.UTF8.GetBytes(updatedJson));

                await blob.UploadAsync(stream, overwrite: true);

                Console.WriteLine($" Avain {newKey.Key} lisätty ja tallennettu blobiin. Lista sisältää nyt {keys.Count} avainta.");
            }
            catch (Exception ex)
            {
                Console.WriteLine($" Avaimen lisääminen epäonnistui: {ex.Message}");
            }
        }

        
        private async Task<List<CourseKey>?> LoadAllKeysAsync()
        {
            try
            {
                var containerClient = _blobServiceClient.GetBlobContainerClient(_containerName);
                var blobClient = containerClient.GetBlobClient(BlobName);

                if (!await blobClient.ExistsAsync())
                    return new List<CourseKey>();

                var response = await blobClient.DownloadContentAsync();
                var json = response.Value.Content.ToString();

                
                try
                {
                    var keys = JsonSerializer.Deserialize<List<CourseKey>>(json) ?? new();

                    
                    var threshold = DateTime.UtcNow.AddDays(-30);

                    int removed = keys.RemoveAll(k =>
                        k.ExpiresAt.HasValue &&
                        k.ExpiresAt.Value < threshold
                    );

                    if (removed > 0)
                    {
                        Console.WriteLine($"Poistettu {removed} vanhentunutta avainta (yli 30 päivää vanhat).");
                        await SaveAllKeysAsync(keys);
                    }

                    return keys;
                }
                catch
                {
                    
                    var singleKey = JsonSerializer.Deserialize<CourseKey>(json);
                    if (singleKey != null)
                    {
                        Console.WriteLine("Vanha yksittäinen avain havaittu – muunnetaan listaksi.");
                        return new List<CourseKey> { singleKey };
                    }

                    Console.WriteLine("JSON oli virheellinen eikä sitä voitu lukea.");
                    return new List<CourseKey>();
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Avainten lataus epäonnistui: {ex.Message}");
                return new List<CourseKey>();
            }
        }

        
        private async Task<CourseKey?> LoadLatestKeyAsync()
        {
            var keys = await LoadAllKeysAsync();
            return keys?.OrderByDescending(k => k.CreatedAt).FirstOrDefault();
        }

        
        private async Task SaveAllKeysAsync(List<CourseKey>? keys)
        {
            if (keys == null) return;

            try
            {
                var container = _blobServiceClient.GetBlobContainerClient(_containerName);
                await container.CreateIfNotExistsAsync();

                var blob = container.GetBlobClient(BlobName);
                var json = JsonSerializer.Serialize(keys, new JsonSerializerOptions { WriteIndented = true });
                using var stream = new MemoryStream(System.Text.Encoding.UTF8.GetBytes(json));
                await blob.UploadAsync(stream, overwrite: true);
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Avainten tallennus epäonnistui: {ex.Message}");
            }
        }
    }
}
