using System.Collections.ObjectModel;
using Njord.Domain.Numerics;

namespace Njord.Domain.CorporateActions;

/// <summary>
/// The adjustment factors of one instrument, to adjust a price series backwards: the latest prices stay as traded, and
/// a price on a given day is multiplied by the factors of every action whose ex-date comes after that day. Off the hot
/// path, for research and charts; a backtest trades raw prices.
/// </summary>
public sealed class PriceAdjustmentSchedule
{
    private readonly DateOnly? _referenceDay;

    /// <summary>Creates a schedule whose latest prices stay as traded.</summary>
    public PriceAdjustmentSchedule(IReadOnlyList<AdjustmentFactor> factors)
        : this(factors, null)
    {
    }

    private PriceAdjustmentSchedule(IReadOnlyList<AdjustmentFactor> factors, DateOnly? referenceDay)
    {
        ArgumentNullException.ThrowIfNull(factors);
        Factors = new ReadOnlyCollection<AdjustmentFactor>([.. factors.OrderBy(factor => factor.ExDate)]);
        _referenceDay = referenceDay;
    }

    /// <summary>A schedule without adjustment: raw prices.</summary>
    public static PriceAdjustmentSchedule None { get; } = new([]);

    /// <summary>The factors, by ex-date.</summary>
    public IReadOnlyList<AdjustmentFactor> Factors { get; }

    /// <summary>
    /// The schedule of <paramref name="actions"/> for <paramref name="adjustment"/>: none for raw prices, capital changes
    /// only, or every action for a total-return series. An action whose factor cannot be computed from the prices given
    /// is left out and reported in <paramref name="skipped"/>, so the user can complete the market data.
    /// </summary>
    /// <param name="actions">Actions of one instrument, as known at the chosen instant.</param>
    /// <param name="adjustment">Which actions to adjust for.</param>
    /// <param name="pricesOf">Market prices around the ex-date of an action.</param>
    /// <param name="skipped">Actions left out for lack of prices.</param>
    /// <exception cref="ArgumentException"><paramref name="adjustment"/> is not set.</exception>
    public static PriceAdjustmentSchedule Build(
        IEnumerable<CorporateAction> actions,
        PriceAdjustment adjustment,
        Func<CorporateAction, AdjustmentPrices> pricesOf,
        out IReadOnlyList<CorporateAction> skipped)
    {
        ArgumentNullException.ThrowIfNull(actions);
        ArgumentNullException.ThrowIfNull(pricesOf);
        Guard.Defined(adjustment);
        var factors = new List<AdjustmentFactor>();
        var missing = new List<CorporateAction>();
        foreach (var action in actions)
        {
            if (!action.IsAdjustedIn(adjustment))
            {
                continue;
            }

            if (action.TryGetPriceFactor(pricesOf(action), out var factor))
            {
                factors.Add(new AdjustmentFactor(action.ExDate, factor, action.VolumeFactor));
            }
            else
            {
                missing.Add(action);
            }
        }

        skipped = missing;
        return new PriceAdjustmentSchedule(factors);
    }

    /// <summary>
    /// The same factors, brought to <paramref name="referenceDay"/>, whose prices then stay as traded: the prices after
    /// it are adjusted the other way.
    /// </summary>
    public PriceAdjustmentSchedule RelativeTo(DateOnly referenceDay)
        => new(Factors, referenceDay);

    /// <summary>What multiplies the prices and volumes of <paramref name="day"/>.</summary>
    public DayAdjustment AdjustmentOn(DateOnly day)
    {
        var product = ProductAfter(day);
        if (_referenceDay is null)
        {
            return product;
        }

        var reference = ProductAfter(_referenceDay.Value);
        return new DayAdjustment(product.PriceFactor / reference.PriceFactor, product.VolumeFactor / reference.VolumeFactor);
    }

    /// <summary>What multiplies the prices of <paramref name="day"/>: the product of the factors of the actions after it.</summary>
    public decimal CumulativeFactorOn(DateOnly day)
        => AdjustmentOn(day).PriceFactor;

    /// <summary>
    /// <paramref name="price"/> observed on <paramref name="day"/>, adjusted and rounded to the price scale (10⁻⁹, half
    /// away from zero); an undefined price stays undefined.
    /// </summary>
    public Price Adjust(Price price, DateOnly day)
        => AdjustmentOn(day).ApplyTo(price);

    /// <summary>The products of the factors of the actions whose ex-date is after <paramref name="day"/>.</summary>
    private DayAdjustment ProductAfter(DateOnly day)
    {
        var price = 1m;
        var volume = 1m;
        foreach (var factor in Factors)
        {
            if (factor.ExDate > day)
            {
                price *= factor.Factor;
                volume *= factor.VolumeFactor;
            }
        }

        return new DayAdjustment(price, volume);
    }
}
