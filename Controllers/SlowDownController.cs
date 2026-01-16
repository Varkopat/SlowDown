// Controllers/SlowDownController.cs
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.SignalR;
using SlowDown.Hubs;
using SlowDown.Services;

[ApiController]
[Route("api/[controller]")]
public class SlowDownController : ControllerBase
{
    private readonly SessionService _sessionService;
    private readonly SlowDownService _slowDownService;
    private readonly IHubContext<ClassHub> _hub;

    public SlowDownController(
        SessionService sessionService,
        SlowDownService slowDownService,
        IHubContext<ClassHub> hub)
    {
        _sessionService = sessionService;
        _slowDownService = slowDownService;
        _hub = hub;
    }

    public class SlowDownRequestDto
    {
        public string? Key { get; set; }
        public int ClientId { get; set; }
    }

    [HttpPost("request")]
    public async Task<IActionResult> RequestSlowDown([FromBody] SlowDownRequestDto request)
    {
        if (request == null || string.IsNullOrWhiteSpace(request.Key))
            return BadRequest(new { Message = "Session key missing." });

        var key = KeyNormalizer.Normalize(request.Key);

        
        var total = _sessionService.GetClientCount(key);
        if (total <= 0)
            return Conflict(new { Message = "Sessiossa ei ole osallistujia." });

        
        var (wasFirst, percentage) = _slowDownService.Vote(key, request.ClientId);

        
        var group = $"sess:{key}";
        if (wasFirst)
        {
            await _hub.Clients.Group(group).SendAsync("SlowModeStarted", new
            {
                sessionKey = key,
                percentage
            });
        }
        else
        {
            await _hub.Clients.Group(group).SendAsync("SlowModeUpdated", new
            {
                sessionKey = key,
                percentage
            });
        }

        return Ok(new { Message = "Hidastuspyyntö lähetetty." });
    }
}
