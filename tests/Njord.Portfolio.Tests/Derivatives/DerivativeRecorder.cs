using Njord.Domain.Numerics;
using Njord.Domain.Trading;
using Njord.Portfolio.Derivatives;

namespace Njord.Portfolio.Tests.Derivatives;

/// <summary>Writes down the events it is told of.</summary>
internal sealed class DerivativeRecorder : IDerivativeListener
{
    public List<string> Lines { get; } = [];

    public void OnDerivativeEvent(in DerivativeEvent derivativeEvent)
    {
        var delivery = derivativeEvent.Delivered == Quantity.Zero ? "" : $", {derivativeEvent.Delivered} of {derivativeEvent.Underlying}";
        Lines.Add(FormattableString.Invariant(
            $"{derivativeEvent.Instrument} {derivativeEvent.Kind} {derivativeEvent.Quantity} at {derivativeEvent.Value:0.##}{delivery}"));
    }
}
