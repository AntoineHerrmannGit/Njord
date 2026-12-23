using Njord.Domain.Instruments.Terms;

namespace Njord.Reference.MarketRules;

/// <summary>
/// How the instruments of some symbols are quoted and traded. Several rules may cover one instrument: each setting comes
/// from the most precise rule that gives it, so that an exception only states what differs.
/// </summary>
public sealed class MarketRuleSettings
{
    /// <summary>
    /// The symbols covered, where <c>*</c> stands for any characters: <c>EQ:*.US</c>, <c>FUT:ES.*</c>, or
    /// <c>EQ:BRK-A.US</c> alone. The more characters a pattern spells out, the more precise it is.
    /// </summary>
    public List<string> Symbols { get; } = [];

    /// <summary>The market identifier code (ISO 10383), such as <c>XCME</c>.</summary>
    public string? Venue { get; set; }

    /// <summary>The currency of the price; useless for a currency pair, whose symbol tells it.</summary>
    public string? Currency { get; set; }

    /// <summary>The price increment from each price on: <c>{ "0": 0.0001, "1": 0.01 }</c>.</summary>
    public Dictionary<string, decimal> Ticks { get; } = new(StringComparer.Ordinal);

    /// <summary>The smallest quantity, of which every order is a multiple.</summary>
    public decimal? Lot { get; set; }

    /// <summary>The value of one point of price for a quantity of one, in the currency of the price.</summary>
    public decimal? Multiplier { get; set; }

    /// <summary>The name of the trading calendar.</summary>
    public string? Calendar { get; set; }

    /// <summary>What a future or an option delivers.</summary>
    public SettlementMethod? Settlement { get; set; }

    /// <summary>When an option can be exercised.</summary>
    public ExerciseStyle? Exercise { get; set; }

    /// <summary>
    /// The symbol of the underlying of a future or an option, such as <c>IDX:SPX</c>. An option on a share or a fund
    /// needs none: its root names it.
    /// </summary>
    public string? Underlying { get; set; }
}
