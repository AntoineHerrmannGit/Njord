using Njord.Domain.Time;
using Njord.Domain.Trading;

namespace Njord.Backtest.Running;

/// <summary>A round trip under way.</summary>
/// <param name="Side">Buy for a long position, sell for a short one.</param>
/// <param name="OpenedAt">When it was opened.</param>
/// <param name="ProfitBefore">What the instrument had brought before it.</param>
internal sealed record OpenRoundTrip(OrderSide Side, Timestamp OpenedAt, decimal ProfitBefore);
