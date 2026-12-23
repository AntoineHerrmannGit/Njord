using Njord.Domain.Instruments;
using Njord.Domain.Numerics;

namespace Njord.Portfolio.Derivatives;

/// <summary>A change of position on a derivative that no order asked for, or an exercise.</summary>
/// <param name="Instrument">The contract.</param>
/// <param name="Kind">What happened.</param>
/// <param name="Quantity">Contracts that ended, negative when they were sold.</param>
/// <param name="Value">Value of a contract, as a price: the intrinsic value of an option, the last price of a future.</param>
/// <param name="Underlying">The instrument delivered; none when nothing was.</param>
/// <param name="Delivered">Quantity of the underlying received, negative when it was given.</param>
public readonly record struct DerivativeEvent(
    InstrumentId Instrument,
    DerivativeEventKind Kind,
    Quantity Quantity,
    decimal Value,
    InstrumentId Underlying,
    Quantity Delivered);
