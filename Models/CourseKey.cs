namespace SlowDown.Models
{
    public class CourseKey
    {
        public string Key { get; set; } = string.Empty;
        public string CourseName { get; set; } = string.Empty; 
        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
        public DateTime? ExpiresAt { get; set; }
    }
}
