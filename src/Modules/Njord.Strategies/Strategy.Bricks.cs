using Njord.Domain.CorporateActions;
using Njord.Domain.MarketData;
using Njord.Domain.Trading;

namespace Njord.Strategies;

/// <summary>
/// What a <see cref="ComposedStrategy"/> does after each event. Kept apart from the events, so that its author can
/// override them without having to call the base class.
/// </summary>
public abstract partial class Strategy
{
    internal virtual void StartBricks()
    {
    }

    internal virtual void TellBricks(in Bar bar)
    {
    }

    internal virtual void TellBricks(CorporateAction action)
    {
    }

    internal virtual void TellBricks(in Order order, in OrderEvent orderEvent)
    {
    }

    internal virtual void TellBricks(in DerivativeEvent derivativeEvent)
    {
    }
}
