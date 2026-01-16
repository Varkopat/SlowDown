using System.Collections.Concurrent;
using SlowDown.Models;
using System.Text;

namespace SlowDown.Services
{
    public class SessionService
    {
        private class SessionInfo
        {
            public Session Session { get; set; } = default!;
            public ConcurrentDictionary<int, int> Clients = new();
        }

        private readonly ConcurrentDictionary<string, SessionInfo> _sessions = new();

        private static readonly TimeSpan IdleTtl = TimeSpan.FromMinutes(10);

        private static string N(string key) => KeyNormalizer.Normalize(key);

        public Session GetOrCreate(string key)
        {
            key = N(key);

            var info = _sessions.GetOrAdd(key, _ => new SessionInfo
            {
                Session = new Session
                {
                    SessionId = Guid.NewGuid().ToString(),
                    Key = key,
                    CreatedAt = DateTime.UtcNow,
                    ExpiresAt = DateTime.UtcNow.AddHours(2),
                    LastActivityUtc = DateTime.UtcNow
                }
            });

            return info.Session;
        }

        public void JoinClient(string key, int clientId)
        {
            key = N(key);

            var info = _sessions.GetOrAdd(key, _ => new SessionInfo
            {
                Session = new Session { Key = key, CreatedAt = DateTime.UtcNow, LastActivityUtc = DateTime.UtcNow }
            });

            info.Clients.AddOrUpdate(clientId, 1, (_, c) => c + 1);
            info.Session.LastActivityUtc = DateTime.UtcNow;
        }

        public void LeaveClient(string key, int clientId)
        {
            key = N(key);

            if (_sessions.TryGetValue(key, out var info))
            {
                if (info.Clients.AddOrUpdate(clientId, 0, (_, c) => Math.Max(c - 1, 0)) == 0)
                    info.Clients.TryRemove(clientId, out _);

                info.Session.LastActivityUtc = DateTime.UtcNow;
            }
        }

        public int GetClientCount(string key)
        {
            key = N(key);

            return _sessions.TryGetValue(key, out var info) ? info.Clients.Count : 0;
        }

        public IEnumerable<Session> GetAllSessions() =>
            _sessions.Values.Select(v => v.Session);

        public int CleanupExpired()
        {
            var now = DateTime.UtcNow;
            var removed = 0;

            foreach (var kv in _sessions.ToArray())
            {
                var key = kv.Key;
                var info = kv.Value;

                var hasClients = info.Clients.Count > 0;
                var expired = info.Session.IsExpired;
                var idleTooLong = !hasClients && (now - info.Session.LastActivityUtc) >= IdleTtl;

                if (expired || idleTooLong)
                {
                    if (_sessions.TryRemove(key, out _))
                        removed++;
                }
            }

            return removed;
        }
    }
}
