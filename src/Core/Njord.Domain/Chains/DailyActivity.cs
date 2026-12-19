using Njord.Domain.Instruments;
using Njord.Domain.Numerics;

namespace Njord.Domain.Chains;

/// <summary>The activity of a contract on one trading day, known at the end of that day.</summary>
/// <param name="Instrument">The contract.</param>
/// <param name="Day">The trading day.</param>
/// <param name="Volume">Quantity traded during the day.</param>
/// <param name="OpenInterest">Contracts open at the end of the day.</param>
public readonly record struct DailyActivity(InstrumentId Instrument, DateOnly Day, Quantity Volume, Quantity OpenInterest)
{
    /// <summary>The value of <paramref name="measure"/>.</summary>
    /// <exception cref="ArgumentException">The measure is not set.</exception>
    public Quantity Of(ActivityMeasure measure)
        => measure switch
        {
            ActivityMeasure.Volume => Volume,
            ActivityMeasure.OpenInterest => OpenInterest,
            _ => throw new ArgumentException($"'{measure}' is not an activity measure.", nameof(measure)),
        };
}
