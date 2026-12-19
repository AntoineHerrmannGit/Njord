using Njord.Domain.Instruments;

namespace Njord.Domain.Chains;

/// <summary>The daily activity of contracts, by contract and day, for activity-based rolls.</summary>
public sealed class ContractActivityTable
{
    private readonly Dictionary<(InstrumentId Instrument, DateOnly Day), DailyActivity> _byContractAndDay;

    /// <summary>Creates a table.</summary>
    /// <exception cref="ArgumentException">Two activities for the same contract and day.</exception>
    public ContractActivityTable(IReadOnlyList<DailyActivity> activities)
    {
        ArgumentNullException.ThrowIfNull(activities);
        _byContractAndDay = [];
        foreach (var activity in activities)
        {
            if (!_byContractAndDay.TryAdd((activity.Instrument, activity.Day), activity))
            {
                throw new ArgumentException($"Two activities for {activity.Instrument} on {activity.Day:yyyy-MM-dd}.", nameof(activities));
            }
        }
    }

    /// <summary>A table without activity, for rolls that do not use it.</summary>
    public static ContractActivityTable Empty { get; } = new([]);

    /// <summary>The activity of <paramref name="contract"/> on <paramref name="day"/>; false when it is not known.</summary>
    public bool TryGet(InstrumentId contract, DateOnly day, out DailyActivity activity)
        => _byContractAndDay.TryGetValue((contract, day), out activity);
}
