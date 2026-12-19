using System.Collections.ObjectModel;
using System.Diagnostics.CodeAnalysis;
using Njord.Domain.Instruments;
using Njord.Domain.Instruments.Terms;
using Njord.Domain.Numerics;

namespace Njord.Domain.Chains;

/// <summary>
/// The listed options on one underlying, by expiry, strike and call or put: the basis of volatility surfaces and of
/// option strategies (at-the-money series, strikes around a price).
/// </summary>
public sealed class OptionChain
{
    private readonly Dictionary<(DateOnly Expiry, Price Strike, OptionRight Right), Instrument> _bySeries;

    /// <summary>Creates a chain.</summary>
    /// <exception cref="ArgumentException">
    /// An instrument is not an option on <paramref name="underlying"/>, or two options share expiry, strike and right.
    /// </exception>
    public OptionChain(InstrumentId underlying, IReadOnlyList<Instrument> options)
    {
        Underlying = Guard.Assigned(underlying);
        ArgumentNullException.ThrowIfNull(options);
        _bySeries = [];
        foreach (var option in options)
        {
            ArgumentNullException.ThrowIfNull(option, nameof(options));
            var terms = option.Terms as OptionTerms;
            if (terms is null || terms.Underlying != underlying)
            {
                throw new ArgumentException($"{option} is not an option on {underlying}.", nameof(options));
            }

            if (!_bySeries.TryAdd((terms.ExpiryDate, terms.Strike, terms.Right), option))
            {
                throw new ArgumentException(
                    $"Two {terms.Right} options on {underlying} expire on {terms.ExpiryDate:yyyy-MM-dd} at {terms.Strike}.",
                    nameof(options));
            }
        }

        Expiries = new ReadOnlyCollection<DateOnly>([.. _bySeries.Keys.Select(series => series.Expiry).Distinct().Order()]);
    }

    /// <summary>The underlying.</summary>
    public InstrumentId Underlying { get; }

    /// <summary>The expiry dates, in order.</summary>
    public IReadOnlyList<DateOnly> Expiries { get; }

    /// <summary>The strikes listed for <paramref name="expiry"/> and <paramref name="right"/>, in increasing order.</summary>
    public IReadOnlyList<Price> StrikesOn(DateOnly expiry, OptionRight right)
        => [.. _bySeries.Keys.Where(series => series.Expiry == expiry && series.Right == right).Select(series => series.Strike).Order()];

    /// <summary>The option of the series; false when it is not listed.</summary>
    public bool TryGet(DateOnly expiry, Price strike, OptionRight right, [NotNullWhen(true)] out Instrument? option)
        => _bySeries.TryGetValue((expiry, strike, right), out option);

    /// <summary>
    /// The option of <paramref name="expiry"/> and <paramref name="right"/> whose strike is nearest to
    /// <paramref name="reference"/>, e.g. the underlying price for the at-the-money series; the lower strike on a tie.
    /// </summary>
    public bool TryGetNearestStrike(DateOnly expiry, Price reference, OptionRight right, [NotNullWhen(true)] out Instrument? option)
    {
        option = null;
        var strikes = StrikesOn(expiry, right);
        if (strikes.Count == 0 || !reference.IsDefined)
        {
            return false;
        }

        var nearest = strikes[0];
        foreach (var strike in strikes)
        {
            var distance = Math.Abs(strike.Raw - reference.Raw);
            var nearestDistance = Math.Abs(nearest.Raw - reference.Raw);
            if (distance < nearestDistance)
            {
                nearest = strike;
            }
        }

        return TryGet(expiry, nearest, right, out option);
    }

    /// <summary>The first expiry on or after <paramref name="day"/>; false when every option has expired.</summary>
    public bool TryGetExpiryOnOrAfter(DateOnly day, out DateOnly expiry)
    {
        foreach (var candidate in Expiries)
        {
            if (candidate >= day)
            {
                expiry = candidate;
                return true;
            }
        }

        expiry = default;
        return false;
    }
}
