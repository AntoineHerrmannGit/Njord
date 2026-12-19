using System.Collections.ObjectModel;
using Njord.Domain.Instruments;
using Njord.Domain.Numerics;

namespace Njord.Domain.Chains;

/// <summary>
/// A continuous futures series for research: on each day, the price of the contract held by a <see cref="RollSchedule"/>,
/// adjusted backwards so the latest prices stay as traded and earlier ones absorb the gap at each later roll.
/// </summary>
public sealed class ContinuousContract
{
    private ContinuousContract(RollSchedule schedule, ContinuousAdjustment adjustment, IReadOnlyList<RollGap> gaps)
    {
        Schedule = schedule;
        Adjustment = adjustment;
        Gaps = gaps;
    }

    /// <summary>The contracts held over time.</summary>
    public RollSchedule Schedule { get; }

    /// <summary>How the gaps are bridged.</summary>
    public ContinuousAdjustment Adjustment { get; }

    /// <summary>The gap at each roll whose prices are known.</summary>
    public IReadOnlyList<RollGap> Gaps { get; }

    /// <summary>
    /// The series of <paramref name="schedule"/>. A roll whose closes are missing or not positive is left out of the
    /// adjustment and reported in <paramref name="skipped"/>, so the user can complete the market data.
    /// </summary>
    /// <exception cref="ArgumentException"><paramref name="adjustment"/> is not set.</exception>
    public static ContinuousContract Build(
        RollSchedule schedule,
        ContinuousAdjustment adjustment,
        Func<RollPoint, RollPrices> pricesOf,
        out IReadOnlyList<RollPoint> skipped)
    {
        ArgumentNullException.ThrowIfNull(schedule);
        ArgumentNullException.ThrowIfNull(pricesOf);
        Guard.Defined(adjustment);
        var gaps = new List<RollGap>();
        var missing = new List<RollPoint>();
        foreach (var roll in schedule.Rolls)
        {
            var prices = pricesOf(roll);
            var known = prices.Outgoing.IsDefined && prices.Incoming.IsDefined
                && prices.Outgoing > Price.Zero && prices.Incoming > Price.Zero;
            if (!known)
            {
                missing.Add(roll);
                continue;
            }

            var outgoing = prices.Outgoing.ToDecimal();
            var incoming = prices.Incoming.ToDecimal();
            gaps.Add(new RollGap(roll.Date, incoming - outgoing, incoming / outgoing));
        }

        skipped = missing;
        return new ContinuousContract(schedule, adjustment, new ReadOnlyCollection<RollGap>(gaps));
    }

    /// <summary>The contract whose price makes the series on <paramref name="day"/>.</summary>
    public InstrumentId ContractOn(DateOnly day)
        => Schedule.ContractHeldOn(day);

    /// <summary>
    /// <paramref name="price"/> of the contract held on <paramref name="day"/>, adjusted for every later roll and rounded
    /// to the price scale (10⁻⁹, half away from zero); an undefined price stays undefined.
    /// </summary>
    public Price Adjust(Price price, DateOnly day)
    {
        if (!price.IsDefined || Adjustment == ContinuousAdjustment.Unadjusted)
        {
            return price;
        }

        var adjusted = price.ToDecimal();
        foreach (var gap in Gaps)
        {
            if (gap.RollDate <= day)
            {
                continue;
            }

            adjusted = Adjustment == ContinuousAdjustment.Difference ? adjusted + gap.Difference : adjusted * gap.Ratio;
        }

        return Price.FromDecimal(Math.Round(adjusted, 9, MidpointRounding.AwayFromZero));
    }
}
