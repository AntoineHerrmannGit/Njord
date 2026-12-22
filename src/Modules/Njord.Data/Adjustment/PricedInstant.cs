using Njord.Domain.Numerics;
using Njord.Domain.Time;

namespace Njord.Data.Adjustment;

/// <summary>A price of a series, and when it was made.</summary>
internal sealed record PricedInstant(Timestamp Time, Price Price);
