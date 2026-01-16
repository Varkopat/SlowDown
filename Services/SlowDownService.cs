using System.Collections.Concurrent;
using Microsoft.AspNetCore.SignalR;
using SlowDown.Hubs;

namespace SlowDown.Services
{
    
    public class SlowDownService
    {
        private readonly IHubContext<ClassHub> _hub;
        private readonly SessionService _sessions;

        private static readonly TimeSpan VoteTtl = TimeSpan.FromSeconds(30);

        public SlowDownService(IHubContext<ClassHub> hub, SessionService sessions)
        {
            _hub = hub;
            _sessions = sessions;
        }

        private class SessionSlowState
        {
            public HashSet<int> Voters = new();
            public Dictionary<int, DateTime> Expires = new();
            public CancellationTokenSource? TimerCts;
        }

        private readonly ConcurrentDictionary<string, SessionSlowState> _state =
            new(StringComparer.OrdinalIgnoreCase);

        private SessionSlowState Get(string key) => _state.GetOrAdd(key, _ => new SessionSlowState());
        private static string Group(string key) => $"sess:{key}";

        private static double Percent(int voters, int total)
        {
            voters = Math.Min(voters, total);
            return total > 0 ? (double)voters / total * 100.0 : 0.0;
        }

       
        public (bool wasFirst, double percentage) Vote(string key, int clientId)
        {
            var s = Get(key);
            var now = DateTime.UtcNow;

            lock (s)
            {
                
                if (s.Expires.TryGetValue(clientId, out var exp) && exp > now)
                {
                    var total0 = _sessions.GetClientCount(key);
                    return (false, Percent(s.Voters.Count, total0));
                }

                
                s.Voters.Add(clientId);
                s.Expires[clientId] = now + VoteTtl;

                var wasFirst = (s.Voters.Count == 1);

                
                ArmNextTimer_NoLock(key, s);

                var total = _sessions.GetClientCount(key);
                return (wasFirst, Percent(s.Voters.Count, total));
            }
        }

        
        public (bool anyActive, double percentage, int voters, int total) Snapshot(string key)
        {
            var s = Get(key);
            lock (s)
            {
                var total = _sessions.GetClientCount(key);
                var pct = Percent(s.Voters.Count, total);
                return (s.Voters.Count > 0, pct, s.Voters.Count, total);
            }
        }

        private void ArmNextTimer_NoLock(string key, SessionSlowState s)
        {
            
            s.TimerCts?.Cancel();

            if (s.Expires.Count == 0)
            {
                s.TimerCts = null;
                return;
            }

            var now = DateTime.UtcNow;
            var next = s.Expires.Values.Min();
            var delay = next > now ? next - now : TimeSpan.Zero;

            var cts = new CancellationTokenSource();
            s.TimerCts = cts;
            _ = ExpiryLoop(key, s, delay, cts.Token);
        }

        private async Task ExpiryLoop(string key, SessionSlowState s, TimeSpan delay, CancellationToken ct)
        {
            try { await Task.Delay(delay, ct); }
            catch (TaskCanceledException) { return; }

            bool becameEmpty;
            double pct;

            lock (s)
            {
                var now = DateTime.UtcNow;

                
                foreach (var cid in s.Expires.Where(kv => kv.Value <= now).Select(kv => kv.Key).ToList())
                {
                    s.Expires.Remove(cid);
                    s.Voters.Remove(cid);
                }

                var total = _sessions.GetClientCount(key);
                pct = Percent(s.Voters.Count, total);
                becameEmpty = s.Voters.Count == 0;

                
                ArmNextTimer_NoLock(key, s);
            }

            
            if (becameEmpty)
                await _hub.Clients.Group(Group(key)).SendAsync("SlowModeEnded", new { sessionKey = key });
            else
                await _hub.Clients.Group(Group(key)).SendAsync("SlowModeUpdated", new { sessionKey = key, percentage = pct });
        }
    }
}
