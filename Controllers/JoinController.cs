using Microsoft.AspNetCore.Mvc;
using SlowDown.Models;
using SlowDown.Services;
using Azure.Storage.Blobs;
using System.Text.Json;
using Microsoft.Extensions.Localization;
using SlowDown.Resources;

namespace SlowDown.Controllers
{
    [ApiController]
    [Route("api/[controller]")]
    public class JoinController : ControllerBase
    {
        private readonly SessionService _sessionService;
        private readonly BlobServiceClient _blobServiceClient;
        private readonly IStringLocalizer<Backend> _localizer;

        private readonly string _containerName;

        private const string BlobName = "coursekey.json";

        private static readonly JsonSerializerOptions JsonOpts = new()
        {
            PropertyNameCaseInsensitive = true,
            WriteIndented = false
        };

        public JoinController(SessionService sessionService, BlobServiceClient blobServiceClient, IStringLocalizer<Backend> localizer, IConfiguration config)
        {
            _sessionService = sessionService;
            _blobServiceClient = blobServiceClient;
            _localizer = localizer;

                _containerName = config["Azure:BlobContainerName"];
                if (string.IsNullOrWhiteSpace(_containerName))
                    throw new InvalidOperationException("Azure:BlobContainerName missing in configuration.");

        }

        public class JoinRequest
        {
            public string? Key { get; set; }
        }

        [HttpPost("join")]
        public async Task<IActionResult> Join([FromBody] JoinRequest? request, CancellationToken ct)
        {

            var raw = request?.Key?.Trim();
            if (string.IsNullOrWhiteSpace(raw))
                return BadRequest(new { message = _localizer["KeyRequired"] });


            var key = raw!;


            var keys = await LoadAllKeysFromBlobAsync(ct);
            if (keys.Count == 0)
                return NotFound(new { message = _localizer["KeyNotFound"] });



            var now = DateTime.UtcNow;
            var matchingKey = keys.FirstOrDefault(k =>
                k?.Key != null &&
                string.Equals(k.Key.Trim(), key, StringComparison.OrdinalIgnoreCase));

            if (matchingKey == null)
                return Unauthorized(new { message = _localizer["InvalidKey"] });



            if (matchingKey.ExpiresAt.HasValue && matchingKey.ExpiresAt.Value < now)
                return Unauthorized(new { message = _localizer["KeyExpired"] });



            var session = _sessionService.GetOrCreate(key);

            Console.WriteLine($"[Join] OK: key='{key}', sessionId='{session.SessionId}', created='{session.CreatedAt:o}'");

            return Ok(new
            {
                message = _localizer["JoinedSession"],
                session.SessionId,
                session.Key,
                session.CreatedAt,
                session.ExpiresAt,
                CourseName = matchingKey.CourseName
            });
        }


        private async Task<List<CourseKey>> LoadAllKeysFromBlobAsync(CancellationToken ct)
        {
            try
            {
                var containerClient = _blobServiceClient.GetBlobContainerClient(_containerName);
                var blobClient = containerClient.GetBlobClient(BlobName);

                if (!await blobClient.ExistsAsync(ct))
                    return new List<CourseKey>();

                var response = await blobClient.DownloadContentAsync(ct);
                var json = response.Value.Content.ToString();


                if (!string.IsNullOrWhiteSpace(json))
                {
                    try
                    {
                        var list = JsonSerializer.Deserialize<List<CourseKey>>(json, JsonOpts);
                        if (list != null) return list.Where(k => k != null).ToList();
                    }
                    catch
                    {

                    }


                    var single = JsonSerializer.Deserialize<CourseKey>(json, JsonOpts);
                    if (single != null) return new List<CourseKey> { single };
                }

                return new List<CourseKey>();
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[Join] Failed to load keys from blob: {ex.Message}");
                return new List<CourseKey>();
            }
        }
    }
}
