using Njord.Domain.Instruments;
using Njord.Domain.Numerics;
using Njord.Domain.Trading;

namespace Njord.Execution.Simulation;

/// <summary>
/// Applies the commission schedule of each instrument. A fill pays the difference between what the order owes after it
/// and before it, so an order filled in ten times pays as much as one filled at once.
/// </summary>
public sealed class CommissionModel : ICostModel
{
    private readonly IReadOnlyDictionary<InstrumentId, CommissionSchedule> _schedules;

    /// <summary>Creates the model.</summary>
    /// <exception cref="ArgumentException">An amount or a rate is negative.</exception>
    public CommissionModel(IReadOnlyDictionary<InstrumentId, CommissionSchedule> schedules)
    {
        ArgumentNullException.ThrowIfNull(schedules);
        foreach (var (instrument, schedule) in schedules)
        {
            decimal[] settings =
                [schedule.PerOrder, schedule.PerUnit, schedule.Rate, schedule.Minimum, schedule.PurchaseTaxRate, schedule.SaleTaxRate];
            if (settings.Any(setting => setting < 0m))
            {
                throw new ArgumentException($"The commission schedule of {instrument} has a negative setting.", nameof(schedules));
            }
        }

        _schedules = schedules;
    }

    /// <inheritdoc />
    /// <exception cref="InvalidOperationException">The instrument has no schedule: a free one must be stated.</exception>
    public decimal FeesOf(in Order order, in InstrumentSpec spec, Quantity quantity, Price price)
    {
        if (!_schedules.TryGetValue(spec.Id, out var schedule))
        {
            throw new InvalidOperationException($"{spec.Id} has no commission schedule.");
        }

        var side = order.Request.Side;
        var before = TotalOf(schedule, side, order.FilledQuantity, order.FilledNotional, spec.Multiplier);
        var after = TotalOf(schedule, side, order.FilledQuantity + quantity, order.FilledNotional + Notional.Of(price, quantity), spec.Multiplier);
        return after - before;
    }

    private static decimal TotalOf(CommissionSchedule schedule, OrderSide side, Quantity quantity, Notional notional, Multiplier multiplier)
    {
        if (!quantity.IsPositive)
        {
            return 0m;
        }

        // A negative price, possible for some futures, is taxed on its size.
        var value = Notional.Abs(notional).ToDecimal() * multiplier.ToDecimal();
        var commission = schedule.PerOrder + (schedule.PerUnit * quantity.ToDecimal()) + (schedule.Rate * value);
        var taxRate = side == OrderSide.Buy ? schedule.PurchaseTaxRate : schedule.SaleTaxRate;
        return Math.Max(commission, schedule.Minimum) + (taxRate * value);
    }
}
