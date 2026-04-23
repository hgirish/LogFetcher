using Microsoft.Azure.Functions.Worker;
using Microsoft.Extensions.Logging;

namespace LogFetcher;

public class Function1
{
    private readonly ILogger _logger;

    public Function1(ILoggerFactory loggerFactory)
    {
        _logger = loggerFactory.CreateLogger<Function1>();
    }

    [Function("Function1")]
    public async Task RunAsync([TimerTrigger("0 */5 * * * *")] TimerInfo myTimer)
    {
        _logger.LogInformation("C# Timer trigger function executed at: {executionTime}", DateTime.Now);

        if (myTimer.ScheduleStatus is not null)
        {
            _logger.LogInformation("Next timer schedule at: {nextSchedule}", myTimer.ScheduleStatus.Next);
        }
        var repo = new SliceRepository("Server=...;Database=Logs;");
        var service = new LogFetcherService(new HttpClient(), repo, "https://api.example.com");

        var progress = new Progress<LogFetchProgress>(p =>
            Console.WriteLine($"Processing {p.CurrentSliceStart:yyyy-MM-dd HH:mm}–{p.CurrentSliceEnd:HH:mm}")
        );

        // First run — seeds all slices and starts fetching
        await service.RunAsync(DateTime.UtcNow.AddDays(-30), DateTime.UtcNow, progress);

        // Crashed halfway? Just call RunAsync again with the same window —
        // SeedSlices is idempotent, and GetNextPending picks up from the first non-Completed slice
        await service.RunAsync(DateTime.UtcNow.AddDays(-30), DateTime.UtcNow, progress);
    }
}
