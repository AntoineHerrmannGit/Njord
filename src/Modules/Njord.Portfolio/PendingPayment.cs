using Njord.Domain.Currencies;

namespace Njord.Portfolio;

/// <summary>Cash already earned or owed, that moves later: a dividend between its ex-date and its payment.</summary>
/// <param name="Amount">The amount, negative when owed.</param>
/// <param name="Date">The day it is paid.</param>
public sealed record PendingPayment(Money Amount, DateOnly Date);
