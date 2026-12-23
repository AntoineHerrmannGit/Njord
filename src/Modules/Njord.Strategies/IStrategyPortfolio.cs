using Njord.Domain.Currencies;
using Njord.Domain.Instruments;
using Njord.Domain.Numerics;

namespace Njord.Strategies;

/// <summary>The portfolio as a strategy sees it: everything can be read, and only orders change it.</summary>
public interface IStrategyPortfolio
{
    /// <summary>The currency the portfolio is valued in.</summary>
    Currency BaseCurrency { get; }

    /// <summary>The cash, one amount per currency.</summary>
    IReadOnlyCollection<Money> Cash { get; }

    /// <summary>What is held, closed positions left out.</summary>
    IReadOnlyList<StrategyPosition> OpenPositions { get; }

    /// <summary>
    /// The total value at the last prices and rates, in the base currency; null when a position has no price or an
    /// amount no exchange rate, because the total would be wrong.
    /// </summary>
    Money? TotalValue { get; }

    /// <summary>The position on <paramref name="instrument"/>, flat when nothing is held.</summary>
    StrategyPosition PositionOn(InstrumentId instrument);

    /// <summary>The last price of <paramref name="instrument"/>; undefined before the first one.</summary>
    Price LastPriceOf(InstrumentId instrument);

    /// <summary><paramref name="amount"/> in the base currency at the last rates; null when no rate links the two currencies.</summary>
    Money? ConvertToBase(Money amount);
}
