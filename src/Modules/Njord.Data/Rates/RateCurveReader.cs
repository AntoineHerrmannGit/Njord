using Microsoft.Extensions.Options;
using Njord.Domain.Instruments;

namespace Njord.Data.Rates;

/// <summary>
/// Reads the rate curves recorded (DATA-11). A model asks for the rates of a currency and gets those of the curve the
/// configuration chose for it, without knowing who publishes them; any other curve is read by its identity.
/// </summary>
public sealed class RateCurveReader
{
    private readonly IRateCurveStore _store;
    private readonly IOptions<RateCurveOptions> _options;

    /// <summary>Creates the reader over the curves of the process.</summary>
    public RateCurveReader(IRateCurveStore store, IOptions<RateCurveOptions> options)
    {
        _store = store;
        _options = options;
    }

    /// <summary>The curve meant by <paramref name="currency"/> alone; null when the configuration names none.</summary>
    /// <exception cref="InvalidOperationException">The configuration names something else than a curve of this currency.</exception>
    public RateCurveId? DefaultCurveOf(Currency currency)
    {
        if (!_options.Value.DefaultRateCurves.TryGetValue(currency.ToString(), out var name))
        {
            return null;
        }

        if (!RateCurveId.TryParse(name, out var id) || id.Currency != currency)
        {
            throw new InvalidOperationException($"Njord:Data:DefaultRateCurves:{currency} is '{name}', which is not a {currency} curve such as {currency}.GOV.SOURCE.");
        }

        return id;
    }

    /// <summary>The history of the default curve of <paramref name="currency"/>; null when the configuration names none.</summary>
    /// <exception cref="InvalidOperationException">The configuration names something else than a curve of this currency.</exception>
    public async Task<RateCurveHistory?> LoadDefaultAsync(Currency currency, CancellationToken cancellationToken)
    {
        var id = DefaultCurveOf(currency);
        if (id is null)
        {
            return null;
        }

        return await _store.LoadAsync(id.Value, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>The history of <paramref name="id"/>; an empty one when nothing was ever recorded.</summary>
    public Task<RateCurveHistory> LoadAsync(RateCurveId id, CancellationToken cancellationToken)
        => _store.LoadAsync(id, cancellationToken);
}
