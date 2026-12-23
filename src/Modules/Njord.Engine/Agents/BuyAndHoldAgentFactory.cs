using System.Globalization;
using Njord.Domain.Instruments;
using Njord.Engine.Trading;

namespace Njord.Engine.Agents;

/// <summary>
/// The agent <c>buy-and-hold</c>: the reference a strategy is compared with. Its only parameter, <c>invested</c>, is the
/// share of the initial value it invests: 0.95 unless given.
/// </summary>
internal sealed class BuyAndHoldAgentFactory : ITradingAgentFactory
{
    private const string Invested = "invested";
    private const decimal DefaultInvested = 0.95m;

    /// <inheritdoc />
    public string Key
        => "buy-and-hold";

    /// <inheritdoc />
    public ITradingAgent? TryCreate(IReadOnlyDictionary<string, string> parameters, IReadOnlyList<Instrument> instruments, out string? problem)
    {
        ArgumentNullException.ThrowIfNull(parameters);
        ArgumentNullException.ThrowIfNull(instruments);
        problem = null;
        var unknown = parameters.Keys.Where(name => name != Invested).ToList();
        if (unknown.Count > 0)
        {
            problem = $"{Key} has no parameter called {string.Join(", ", unknown)}; it has: {Invested}.";
            return null;
        }

        var invested = DefaultInvested;
        if (parameters.TryGetValue(Invested, out var text)
            && (!decimal.TryParse(text, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out invested) || invested <= 0m || invested > 1m))
        {
            problem = $"The parameter {Invested} of {Key} must be a number above 0 and up to 1, not '{text}'.";
            return null;
        }

        var shares = instruments.Where(instrument => instrument.AssetClass == AssetClass.Equity).Select(instrument => instrument.Id).ToList();
        if (shares.Count == 0)
        {
            problem = $"{Key} only holds shares and funds, and there is none.";
            return null;
        }

        return new BuyAndHoldAgent(shares, invested);
    }
}
