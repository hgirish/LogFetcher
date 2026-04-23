namespace LogFetcher;

public class LogFetchProgress
{
    public DateTime CurrentSliceStart { get; set; }
    public DateTime WindowEnd { get; set; }
    public int SlicesFetched { get; set; }
    public int TotalSlices { get; set; }
    public int PercentComplete => TotalSlices == 0 ? 0 : (int)((double)SlicesFetched / TotalSlices * 100);

    public DateTime CurrentSliceEnd { get; internal set; }
}