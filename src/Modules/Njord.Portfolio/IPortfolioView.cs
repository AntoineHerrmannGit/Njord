using Njord.Domain.Currencies;
using Njord.Domain.Instruments;
using Njord.Domain.Numerics;

namespace Njord.Portfolio;

/// <summary>A portfolio as a strategy sees it: everything can be read, and only orders change it.</summary>
public interface IPortfolioView
{
    /// <summary>Currency the portfolio is valued in.</summary>
    Currency BaseCurrency { get; }

    /// <summary>The cash, one amount per settlement currency.</summary>
    IReadOnlyCollection<Money> Cash { get; }

    /// <summary>Dividends earned and owed, not paid yet.</summary>
    IReadOnlyList<PendingPayment> PendingPayments { get; }

    /// <summary>The position of every instrument that was traded or received, closed ones included.</summary>
    IEnumerable<Position> Positions { get; }

    /// <summary>The position on <paramref name="instrument"/>, empty when nothing is held.</summary>
    /// <exception cref="ArgumentException">The instrument is not one of the session.</exception>
    Position PositionOn(InstrumentId instrument);

    /// <summary>The last price of <paramref name="instrument"/>, traded or not; undefined before the first one.</summary>
    Price LastPriceOf(InstrumentId instrument);

    /// <summary>
    /// <paramref name="amount"/> in the base currency, at the last rates; false when no rate links the two currencies.
    /// </summary>
    bool TryConvertToBase(Money amount, out Money converted);

    /// <summary>Values the portfolio at the last prices and rates.</summary>
    PortfolioValuation Value();
}
