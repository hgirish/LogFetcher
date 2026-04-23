using System.Net.Http.Json;

namespace LogFetcher;

public class LogFetcherService
{
    private readonly HttpClient _httpClient;
    private readonly ISliceRepository _sliceRepo;
    private readonly string _apiBaseUrl;

    public LogFetcherService(HttpClient httpClient, ISliceRepository sliceRepo, string apiBaseUrl)
    {
        _httpClient = httpClient;
        _sliceRepo = sliceRepo;
        _apiBaseUrl = apiBaseUrl;
    }

    /// <summary>
    /// Seeds slices for the given window (idempotent), then processes all
    /// Pending/Failed slices in order, resuming from wherever the last run stopped.
    /// </summary>
    public async Task RunAsync(
        DateTime from,
        DateTime to,
        IProgress<LogFetchProgress> progress = null,
        CancellationToken ct = default)
    {
        if (from >= to) throw new ArgumentException("'from' must be earlier than 'to'.");
        if (to > DateTime.UtcNow) throw new ArgumentException("Cannot fetch logs for a future window.");

        // Seed slices — safe to call on every run; already-seeded slices are skipped
        await _sliceRepo.SeedSlicesAsync(from, to, ct);

        while (!ct.IsCancellationRequested)
        {
            var slice = await _sliceRepo.GetNextPendingSliceAsync(ct);
            if (slice == null) break; // All slices completed

            await _sliceRepo.MarkInProgressAsync(slice.Id, ct);

            progress?.Report(new LogFetchProgress
            {
                CurrentSliceStart = slice.SliceStart,
                CurrentSliceEnd = slice.SliceEnd,
                WindowEnd = to
            });

            try
            {
                var logs = await FetchSliceAsync(slice.SliceStart, slice.SliceEnd, ct);
                await _sliceRepo.MarkCompletedAsync(slice.Id, logs.Count, ct);

                Console.WriteLine($"✓ {slice.SliceStart:yyyy-MM-dd HH:mm}–{slice.SliceEnd:HH:mm} → {logs.Count} logs");
            }
            catch (Exception ex) when (!ct.IsCancellationRequested)
            {
                await _sliceRepo.MarkFailedAsync(slice.Id, ex.Message, ct);
                Console.WriteLine($"✗ {slice.SliceStart:yyyy-MM-dd HH:mm}–{slice.SliceEnd:HH:mm} failed: {ex.Message}");
            }
        }
    }

    private async Task<List<LogEntry>> FetchSliceAsync(DateTime from, DateTime to, CancellationToken ct)
    {
        var url = $"{_apiBaseUrl}/logs"
                  + $"?from={Uri.EscapeDataString(from.ToString("o"))}"
                  + $"&to={Uri.EscapeDataString(to.ToString("o"))}";

        var response = await _httpClient.GetAsync(url, ct);
        response.EnsureSuccessStatusCode();

        return await response.Content.ReadFromJsonAsync<List<LogEntry>>(cancellationToken: ct)
               ?? new List<LogEntry>();
    }
}
