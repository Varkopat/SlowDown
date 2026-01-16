using Microsoft.AspNetCore.SignalR;
using SlowDown.Services;
using System.Collections.Concurrent;

namespace SlowDown.Hubs
{
    public class ClassHub : Hub
    {
        private readonly SessionService _sessions;
        private static readonly ConcurrentDictionary<string, (string key, int clientId)> _connections = new();

        public ClassHub(SessionService sessions) => _sessions = sessions;

        public override async Task OnConnectedAsync()
{
    var ctx = Context.GetHttpContext();
    var rawKey = ctx?.Request.Query["key"].ToString();
    var cidStr = ctx?.Request.Query["cid"].ToString();
    int.TryParse(cidStr, out var cid);

    var key = KeyNormalizer.Normalize(rawKey);

    if (!string.IsNullOrWhiteSpace(key) && cid > 0)
    {
        _connections[Context.ConnectionId] = (key, cid);
        _sessions.JoinClient(key, cid);
        await Groups.AddToGroupAsync(Context.ConnectionId, $"sess:{key}");
    }

    await base.OnConnectedAsync();
}

public override async Task OnDisconnectedAsync(Exception? exception)
{
    if (_connections.TryRemove(Context.ConnectionId, out var info))
    {
        var key = KeyNormalizer.Normalize(info.key);
        _sessions.LeaveClient(key, info.clientId);
        await Groups.RemoveFromGroupAsync(Context.ConnectionId, $"sess:{key}");
    }

    await base.OnDisconnectedAsync(exception);
}
    }
}
