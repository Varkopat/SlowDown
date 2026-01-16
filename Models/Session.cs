using System;

namespace SlowDown.Models
{
    public class Session
    {
        public string SessionId { get; set; } = Guid.NewGuid().ToString();
        public string Key { get; set; } = string.Empty;  
        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

        public DateTime ExpiresAt { get; set; } = DateTime.UtcNow.AddHours(4);
        public DateTime LastActivityUtc { get; set; } = DateTime.UtcNow;

        public bool IsExpired => DateTime.UtcNow > ExpiresAt;

        
        private int _clientCount;
        public int ClientCount => Volatile.Read(ref _clientCount);

        public int IncrementClients() => Interlocked.Increment(ref _clientCount);
        public int DecrementClients() => Interlocked.Decrement(ref _clientCount);

    }
}
