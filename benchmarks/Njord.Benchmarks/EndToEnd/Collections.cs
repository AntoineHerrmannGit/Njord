using System.Globalization;

namespace Njord.Benchmarks.EndToEnd;

/// <summary>The garbage collections of this process so far: how many of each generation, and how long they paused it.</summary>
internal readonly record struct Collections(int Generation0, int Generation1, int Generation2, TimeSpan Pause)
{
    public static Collections Now()
        => new(GC.CollectionCount(0), GC.CollectionCount(1), GC.CollectionCount(2), GC.GetTotalPauseDuration());

    public Collections Since(Collections earlier)
        => new(Generation0 - earlier.Generation0, Generation1 - earlier.Generation1, Generation2 - earlier.Generation2, Pause - earlier.Pause);

    public override string ToString()
        => string.Create(CultureInfo.InvariantCulture, $"{Generation0}/{Generation1}/{Generation2} {Pause.TotalMilliseconds:F1} ms");
}
