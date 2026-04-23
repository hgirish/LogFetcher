using Dapper;
using Microsoft.Data.SqlClient;

namespace LogFetcher;

public class SliceRepository : ISliceRepository
{
    private readonly string _connectionString;
    private const int SliceMinutes = 15;

    public SliceRepository(string connectionString)
    {
        _connectionString = connectionString;
    }

    /// <summary>
    /// Seeds the slices table for a given window — skips any already seeded slices
    /// so it's safe to call on every startup (idempotent).
    /// </summary>
    public async Task SeedSlicesAsync(DateTime from, DateTime to, CancellationToken ct = default)
    {
        using var conn = new SqlConnection(_connectionString);
        await conn.OpenAsync(ct);

        var sliceStart = from;
        while (sliceStart < to)
        {
            var sliceEnd = new DateTime(
                Math.Min((sliceStart + TimeSpan.FromMinutes(SliceMinutes)).Ticks, to.Ticks)
            );

            await conn.ExecuteAsync(
                @"IF NOT EXISTS (SELECT 1 FROM LogFetchSlices WHERE SliceStart = @SliceStart AND SliceEnd = @SliceEnd)
                  INSERT INTO LogFetchSlices (SliceStart, SliceEnd, Status) VALUES (@SliceStart, @SliceEnd, 'Pending')",
                new { SliceStart = sliceStart, SliceEnd = sliceEnd }
            );

            sliceStart = sliceEnd;
        }
    }

    /// <summary>
    /// Picks the next Pending slice ordered by SliceStart — the core resume mechanism.
    /// Also resets any stale InProgress slices (e.g. from a crashed run) back to Pending.
    /// </summary>
    public async Task<LogFetchSlice?> GetNextPendingSliceAsync(CancellationToken ct = default)
    {
        using var conn = new SqlConnection(_connectionString);
        await conn.OpenAsync(ct);

        // Reset slices stuck InProgress for more than 10 minutes (crash recovery)
        await conn.ExecuteAsync(
            @"UPDATE LogFetchSlices SET Status = 'Pending'
              WHERE Status = 'InProgress' AND StartedAt < @Threshold",
            new { Threshold = DateTime.UtcNow.AddMinutes(-10) }
        );

        return await conn.QueryFirstOrDefaultAsync<LogFetchSlice>(
            @"SELECT TOP 1 * FROM LogFetchSlices
              WHERE Status IN ('Pending', 'Failed') AND AttemptCount < 3
              ORDER BY SliceStart ASC"
        );
    }

    public async Task MarkInProgressAsync(int sliceId, CancellationToken ct = default)
    {
        using var conn = new SqlConnection(_connectionString);
        await conn.OpenAsync(ct);
        await conn.ExecuteAsync(
            @"UPDATE LogFetchSlices
              SET Status = 'InProgress', StartedAt = @Now, AttemptCount = AttemptCount + 1
              WHERE Id = @Id",
            new { Id = sliceId, Now = DateTime.UtcNow }
        );
    }

    public async Task MarkCompletedAsync(int sliceId, int logsCount, CancellationToken ct = default)
    {
        using var conn = new SqlConnection(_connectionString);
        await conn.OpenAsync(ct);
        await conn.ExecuteAsync(
            @"UPDATE LogFetchSlices
              SET Status = 'Completed', LogsCount = @LogsCount, CompletedAt = @Now, ErrorMessage = NULL
              WHERE Id = @Id",
            new { Id = sliceId, LogsCount = logsCount, Now = DateTime.UtcNow }
        );
    }

    public async Task MarkFailedAsync(int sliceId, string error, CancellationToken ct = default)
    {
        using var conn = new SqlConnection(_connectionString);
        await conn.OpenAsync(ct);
        await conn.ExecuteAsync(
            @"UPDATE LogFetchSlices
              SET Status = 'Failed', ErrorMessage = @Error, CompletedAt = @Now
              WHERE Id = @Id",
            new { Id = sliceId, Error = error, Now = DateTime.UtcNow }
        );
    }

    public async Task<bool> HasUnfinishedSlicesAsync(CancellationToken ct = default)
    {
        using var conn = new SqlConnection(_connectionString);
        await conn.OpenAsync(ct);
        return await conn.ExecuteScalarAsync<int>(
            "SELECT COUNT(1) FROM LogFetchSlices WHERE Status IN ('Pending', 'InProgress', 'Failed') AND AttemptCount < 3"
        ) > 0;
    }
}