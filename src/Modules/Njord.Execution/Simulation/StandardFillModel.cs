using Njord.Domain.Instruments;
using Njord.Domain.MarketData;
using Njord.Domain.Numerics;
using Njord.Domain.Trading;

namespace Njord.Execution.Simulation;

/// <summary>
/// The fill model of Njord (architecture §5.1). An order that takes the market pays the price it finds, plus the
/// slippage; a limit order that waits is filled at its limit; nothing is filled at a price the data does not support.
/// </summary>
public sealed class StandardFillModel : IFillModel
{
    private readonly TickTableSet _tickTables;
    private readonly FillSettings _settings;

    /// <summary>Creates the model.</summary>
    /// <exception cref="ArgumentException">A setting is negative, or the share of volume is not above 0 and at most 1.</exception>
    public StandardFillModel(TickTableSet tickTables, FillSettings settings)
    {
        ArgumentNullException.ThrowIfNull(tickTables);
        ArgumentNullException.ThrowIfNull(settings);
        if (settings.SlippageTicks < 0 || settings.SlippageRate < 0m)
        {
            throw new ArgumentException("Slippage cannot be negative.", nameof(settings));
        }

        if (settings.MaxVolumeShare is <= 0m or > 1m)
        {
            throw new ArgumentException("The share of volume must be above 0 and at most 1.", nameof(settings));
        }

        _tickTables = tickTables;
        _settings = settings;
    }

    #region Matching with bars and trades

    /// <inheritdoc />
    public FillDecision Match(in Order order, in InstrumentSpec spec, in Bar bar)
        => MatchPrices(in order, in spec, bar.Open, bar.High, bar.Low, canTakeFirstPrice: true);

    /// <inheritdoc />
    public FillDecision Match(in Order order, in InstrumentSpec spec, in Trade trade, bool isResting)
        => MatchPrices(in order, in spec, trade.Price, trade.Price, trade.Price, canTakeFirstPrice: !isResting);

    private FillDecision MatchPrices(in Order order, in InstrumentSpec spec, Price first, Price high, Price low, bool canTakeFirstPrice)
    {
        var request = order.Request;
        var priceTowardsStop = request.Side == OrderSide.Buy ? high : low;
        var priceTowardsLimit = request.Side == OrderSide.Buy ? low : high;

        if (request.HasStop && !order.IsTriggered)
        {
            if (!HasReachedStop(in request, priceTowardsStop))
            {
                return FillDecision.None;
            }

            // A market that opens beyond the stop never traded at the stop price: the order starts at the open.
            var startsAtFirstPrice = HasReachedStop(in request, first);
            var startPrice = startsAtFirstPrice ? first : request.StopPrice;
            var moment = startsAtFirstPrice ? FillMoment.Open : FillMoment.Stop;
            return MatchStarted(in request, in spec, startPrice, moment);
        }

        if (!request.HasLimit)
        {
            return FillDecision.Fill(WithSlippage(in request, in spec, first), FillMoment.Open);
        }

        if (canTakeFirstPrice && IsBetterThanLimit(in request, first))
        {
            return FillDecision.Fill(WithSlippage(in request, in spec, first), FillMoment.Open);
        }

        return IsWaitingLimitFilled(in request, in spec, priceTowardsLimit)
            ? FillDecision.Fill(request.LimitPrice, FillMoment.Limit)
            : FillDecision.None;
    }

    private FillDecision MatchStarted(in OrderRequest request, in InstrumentSpec spec, Price startPrice, FillMoment moment)
    {
        // Whether the market came back to the limit after the stop is unknown: the order then waits for the next data.
        if (request.HasLimit && !IsBetterThanLimit(in request, startPrice))
        {
            return FillDecision.TriggerOnly(moment);
        }

        return FillDecision.Fill(WithSlippage(in request, in spec, startPrice), moment, triggers: true);
    }

    private bool IsWaitingLimitFilled(in OrderRequest request, in InstrumentSpec spec, Price bestPrice)
    {
        if (_settings.LimitRule == LimitFillRule.Touched)
        {
            return bestPrice == request.LimitPrice || IsBetterThanLimit(in request, bestPrice);
        }

        var oneTickBeyond = request.Side == OrderSide.Buy ? -1 : 1;
        if (!_tickTables.TryOffset(spec.TickTable, request.LimitPrice, oneTickBeyond, out var needed))
        {
            return false;
        }

        return request.Side == OrderSide.Buy ? bestPrice <= needed : bestPrice >= needed;
    }

    #endregion

    #region Matching with quotes

    /// <inheritdoc />
    public FillDecision Match(in Order order, in InstrumentSpec spec, in Quote quote, bool isResting)
    {
        var request = order.Request;
        var opposite = request.Side == OrderSide.Buy ? quote.Ask : quote.Bid;
        if (!opposite.IsDefined)
        {
            return FillDecision.None;
        }

        var starts = request.HasStop && !order.IsTriggered;
        if (starts && !HasReachedStop(in request, opposite))
        {
            return FillDecision.None;
        }

        var isLimitAvailable = !request.HasLimit || opposite == request.LimitPrice || IsBetterThanLimit(in request, opposite);
        if (!isLimitAvailable)
        {
            return starts ? FillDecision.TriggerOnly(FillMoment.Open) : FillDecision.None;
        }

        // Others come to the price of a waiting limit order; any other order takes the price displayed.
        var isTakenAtItsLimit = request.HasLimit && isResting && !starts;
        return FillDecision.Fill(isTakenAtItsLimit ? request.LimitPrice : opposite, FillMoment.Open, starts);
    }

    #endregion

    #region Price and quantity of a fill

    /// <inheritdoc />
    public Quantity QuantityAvailable(in InstrumentSpec spec, Quantity marketQuantity)
    {
        if (_settings.MaxVolumeShare is null)
        {
            return new Quantity(long.MaxValue);
        }

        var share = (long)(marketQuantity.Raw * _settings.MaxVolumeShare.Value);
        return new Quantity(share - (share % spec.LotSize.Raw));
    }

    /// <summary>
    /// <paramref name="price"/> made worse by the slippage, on the tick grid, and never worse than the limit price.
    /// </summary>
    private Price WithSlippage(in OrderRequest request, in InstrumentSpec spec, Price price)
    {
        var isBuy = request.Side == OrderSide.Buy;
        var lost = new Price((long)(Math.Abs(price.Raw) * _settings.SlippageRate));
        var worse = isBuy ? price + lost : price - lost;

        // A price that cannot be moved on the grid, such as a sale near zero, is kept as it is.
        var isOnGrid = isBuy
            ? _tickTables.TryRoundUp(spec.TickTable, worse, out var rounded)
            : _tickTables.TryRoundDown(spec.TickTable, worse, out rounded);
        var ticks = isBuy ? _settings.SlippageTicks : -_settings.SlippageTicks;
        if (isOnGrid && _tickTables.TryOffset(spec.TickTable, rounded, ticks, out var moved))
        {
            rounded = moved;
        }

        if (!request.HasLimit)
        {
            return rounded;
        }

        return isBuy ? Price.Min(rounded, request.LimitPrice) : Price.Max(rounded, request.LimitPrice);
    }

    #endregion

    private static bool HasReachedStop(in OrderRequest request, Price price)
        => request.Side == OrderSide.Buy ? price >= request.StopPrice : price <= request.StopPrice;

    private static bool IsBetterThanLimit(in OrderRequest request, Price price)
        => request.Side == OrderSide.Buy ? price < request.LimitPrice : price > request.LimitPrice;
}
