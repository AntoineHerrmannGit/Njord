using Njord.Domain.Instruments;
using Njord.Domain.Numerics;
using Njord.Domain.Trading;

namespace Njord.Execution.Simulation;

/// <summary>Computes what a fill costs beside its price: commissions and taxes (BT-04).</summary>
public interface ICostModel
{
    /// <summary>
    /// Fees of a fill of <paramref name="quantity"/> at <paramref name="price"/>, in the currency of the instrument.
    /// <paramref name="order"/> is the order just before this fill.
    /// </summary>
    decimal FeesOf(in Order order, in InstrumentSpec spec, Quantity quantity, Price price);
}
