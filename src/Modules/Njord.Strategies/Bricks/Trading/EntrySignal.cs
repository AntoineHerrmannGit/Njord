using Njord.Domain.Trading;
using Njord.Strategies.Bricks.Conditions;

namespace Njord.Strategies.Bricks.Trading;

/// <summary>An entry the signals ask for.</summary>
/// <param name="Side">Buy to be long, sell to be short.</param>
/// <param name="Reason">The signal that is met.</param>
internal sealed record EntrySignal(OrderSide Side, Condition Reason);
