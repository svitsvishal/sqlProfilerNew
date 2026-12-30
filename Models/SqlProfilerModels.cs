namespace SQLPRofiler.Models
{
    
    public class ProfilerStartRequest
    {
        public string Server { get; set; } = "localhost";
        public string? Database { get; set; }
        public string AuthType { get; set; } = "Windows"; // "Windows" or "SQL"
        public string? Username { get; set; }
        public string? Password { get; set; }
    }

    public class CapturedSqlEvent
    {
        public DateTime Time { get; set; }
        public string EventName { get; set; } = "";
        public string Database { get; set; } = "";
        public double DurationMs { get; set; }
        public string SqlText { get; set; } = "";
    }
}
