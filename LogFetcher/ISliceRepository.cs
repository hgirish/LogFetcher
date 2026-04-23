namespace LogFetcher;

public interface ISliceRepository
{
    Task SeedSlicesAsync(DateTime from, DateTime to, CancellationToken ct = default);
    Task<LogFetchSlice?> GetNextPendingSliceAsync(CancellationToken ct = default);
    Task MarkInProgressAsync(int sliceId, CancellationToken ct = default);
    Task MarkCompletedAsync(int sliceId, int logsCount, CancellationToken ct = default);
    Task MarkFailedAsync(int sliceId, string error, CancellationToken ct = default);
    Task<bool> HasUnfinishedSlicesAsync(CancellationToken ct = default);
}
