namespace Njord.Benchmarks.Storage;

/// <summary>What one combination of library, data and settings measured: medians over the runs.</summary>
internal sealed record ParquetMeasure(
    string Library,
    string Data,
    ParquetSettings Settings,
    long FileBytes,
    double WriteMilliseconds,
    double ReadMilliseconds,
    double ReadHourMilliseconds,
    long WriteAllocatedBytes,
    long ReadAllocatedBytes,
    bool IsExact);
