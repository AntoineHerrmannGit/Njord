using Njord.Domain.Trading;
using Njord.Portfolio.Derivatives;

namespace Njord.Business.Tests.Trading;

/// <summary>Keeps what happened to the futures and options held.</summary>
internal sealed class DerivativeJournal : IDerivativeListener
{
    public List<DerivativeEventKind> Kinds { get; } = [];

    public void OnDerivativeEvent(in DerivativeEvent derivativeEvent)
        => Kinds.Add(derivativeEvent.Kind);
}
