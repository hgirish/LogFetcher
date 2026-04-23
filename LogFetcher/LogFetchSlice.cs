namespace LogFetcher;

public class LogFetchSlice
{
    public int Id { get; set; }
    public DateTime SliceStart { get; set; }
    public DateTime SliceEnd { get; set; }
    public SliceStatus Status { get; set; }
    public int? LogsCount { get; set; }
    public int AttemptCount { get; set; }
    public DateTime? StartedAt { get; set; }
    public DateTime? CompletedAt { get; set; }
    public string ErrorMessage { get; set; }
}
