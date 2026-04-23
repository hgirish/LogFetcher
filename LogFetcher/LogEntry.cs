namespace LogFetcher;

public class LogEntry
{
    public string Id { get; set; }
    public DateTime Timestamp { get; set; }
    public string Level { get; set; }
    public string Message { get; set; }
}
