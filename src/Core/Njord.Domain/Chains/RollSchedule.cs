using System.Collections.ObjectModel;
using Njord.Domain.Instruments;

namespace Njord.Domain.Chains;

/// <summary>
/// The contracts a strategy or a continuous series holds over time, from a first day: the first contract held, then a
/// roll to each following contract of the cycle, on the date given by the roll rule.
/// </summary>
public sealed class RollSchedule
{
    private RollSchedule(InstrumentId firstContract, IReadOnlyList<RollPoint> rolls)
    {
        FirstContract = firstContract;
        Rolls = rolls;
    }

    /// <summary>The contract held on the first day.</summary>
    public InstrumentId FirstContract { get; }

    /// <summary>The rolls, by date.</summary>
    public IReadOnlyList<RollPoint> Rolls { get; }

    /// <summary>
    /// The schedule of <paramref name="chain"/> from <paramref name="firstDay"/>, through the months of
    /// <paramref name="cycle"/>, rolling with <paramref name="rule"/>.
    /// </summary>
    /// <exception cref="ArgumentException">No contract of the cycle is still trading on <paramref name="firstDay"/>.</exception>
    public static RollSchedule Build(
        FutureChain chain,
        MonthCycle cycle,
        IRollRule rule,
        ContractActivityTable activity,
        DateOnly firstDay)
    {
        ArgumentNullException.ThrowIfNull(chain);
        ArgumentNullException.ThrowIfNull(rule);
        ArgumentNullException.ThrowIfNull(activity);
        var contracts = chain.ContractsIn(cycle).Where(contract => FutureChain.LastTradingDateOf(contract) >= firstDay).ToList();
        if (contracts.Count == 0)
        {
            throw new ArgumentException(
                $"No contract of {chain.ProductCode} in the cycle {cycle} trades on {firstDay:yyyy-MM-dd}.", nameof(firstDay));
        }

        var rolls = new List<RollPoint>();
        var current = contracts[0];
        var heldSince = firstDay;
        var firstContract = current;
        foreach (var following in contracts.Skip(1))
        {
            var rollDate = rule.RollDate(current, following, heldSince, activity);
            if (rollDate <= firstDay)
            {
                // Already past the roll of this contract on the first day: start with the following one.
                firstContract = following;
            }
            else
            {
                rolls.Add(new RollPoint(rollDate, current.Id, following.Id));
            }

            current = following;
            heldSince = rollDate > firstDay ? rollDate : firstDay;
        }

        return new RollSchedule(firstContract.Id, new ReadOnlyCollection<RollPoint>(rolls));
    }

    /// <summary>The contract held on <paramref name="day"/>; the first contract before the first roll.</summary>
    public InstrumentId ContractHeldOn(DateOnly day)
    {
        var held = FirstContract;
        foreach (var roll in Rolls)
        {
            if (roll.Date <= day)
            {
                held = roll.To;
            }
        }

        return held;
    }
}
