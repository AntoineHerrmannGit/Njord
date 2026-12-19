using System.Collections.ObjectModel;
using System.Diagnostics.CodeAnalysis;
using Njord.Domain.Instruments;
using Njord.Domain.Instruments.Terms;

namespace Njord.Domain.Chains;

/// <summary>
/// The listed contracts of one futures product, e.g. every <c>ES</c> contract, in order of last trading date: the
/// front contract, the next one, and so on. Rolls and continuous series are built on a chain.
/// </summary>
public sealed class FutureChain
{
    /// <summary>Creates a chain.</summary>
    /// <exception cref="ArgumentException">
    /// No contract, an instrument that is not a future, contracts of different products, or two contracts with the same
    /// last trading date.
    /// </exception>
    public FutureChain(IReadOnlyList<Instrument> contracts)
    {
        ArgumentNullException.ThrowIfNull(contracts);
        if (contracts.Count == 0)
        {
            throw new ArgumentException("A chain needs at least one contract.", nameof(contracts));
        }

        foreach (var contract in contracts)
        {
            ArgumentNullException.ThrowIfNull(contract, nameof(contracts));
            if (contract.Terms is not FutureTerms)
            {
                throw new ArgumentException($"{contract} is not a future.", nameof(contracts));
            }
        }

        var productCode = TermsOf(contracts[0]).ProductCode;
        if (contracts.Any(contract => TermsOf(contract).ProductCode != productCode))
        {
            throw new ArgumentException($"Every contract of a chain belongs to the product {productCode}.", nameof(contracts));
        }

        var ordered = contracts.OrderBy(contract => TermsOf(contract).LastTradingDate).ToArray();
        for (var index = 1; index < ordered.Length; index++)
        {
            if (LastTradingDateOf(ordered[index]) == LastTradingDateOf(ordered[index - 1]))
            {
                throw new ArgumentException(
                    $"Two contracts of {productCode} stop trading on {LastTradingDateOf(ordered[index]):yyyy-MM-dd}.", nameof(contracts));
            }
        }

        ProductCode = productCode;
        Contracts = new ReadOnlyCollection<Instrument>(ordered);
    }

    /// <summary>The product, e.g. <c>ES</c>.</summary>
    public string ProductCode { get; }

    /// <summary>The contracts, in order of last trading date.</summary>
    public IReadOnlyList<Instrument> Contracts { get; }

    /// <summary>The last trading date of <paramref name="contract"/>, a future.</summary>
    public static DateOnly LastTradingDateOf(Instrument contract)
        => TermsOf(contract).LastTradingDate;

    /// <summary>The contracts whose delivery month is in <paramref name="cycle"/>, in order of last trading date.</summary>
    public IReadOnlyList<Instrument> ContractsIn(MonthCycle cycle)
        => [.. Contracts.Where(contract => cycle.Contains(TermsOf(contract).ContractMonth.Month))];

    /// <summary>
    /// The first contract of <paramref name="cycle"/> still trading on <paramref name="day"/>; false when all have expired.
    /// </summary>
    public bool TryGetFront(DateOnly day, MonthCycle cycle, [NotNullWhen(true)] out Instrument? front)
    {
        front = ContractsIn(cycle).FirstOrDefault(contract => LastTradingDateOf(contract) >= day);
        return front is not null;
    }

    private static FutureTerms TermsOf(Instrument contract)
        => (FutureTerms)contract.Terms;
}
