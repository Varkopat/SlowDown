using Microsoft.Extensions.Hosting;

namespace SlowDown.Services
{
    public class SessionCleanupService : BackgroundService
    {
        private readonly SessionService _sessions;
        private readonly TimeSpan _interval = TimeSpan.FromMinutes(1);

        public SessionCleanupService(SessionService sessions) => _sessions = sessions;

        protected override async Task ExecuteAsync(CancellationToken stoppingToken)
        {
            while (!stoppingToken.IsCancellationRequested)
            {
                try
                {
                    var n = _sessions.CleanupExpired();
                    if (n > 0) Console.WriteLine($"Removed {n} expired sessions.");
                }
                catch (Exception ex)
                {
                    Console.WriteLine($"SessionCleanupService error: {ex.Message}");
                }

                await Task.Delay(_interval, stoppingToken);
            }
        }
    }
}
