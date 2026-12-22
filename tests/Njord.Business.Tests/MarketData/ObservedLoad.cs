using Njord.Bus.Protocol;
using Njord.Contracts.History;

namespace Njord.Business.Tests.MarketData;

/// <summary>What a process saw of a load of history it asked for over the bus.</summary>
/// <param name="Acknowledgement">The Host's answer to the command.</param>
/// <param name="Started">The instrument, days and symbols of the load; null when the command was rejected.</param>
/// <param name="Days">The days told ready, in the order received.</param>
/// <param name="Finished">The end of the load; null when the command was rejected.</param>
internal sealed record ObservedLoad(
    CommandAcknowledgement Acknowledgement,
    HistoryLoadStarted? Started,
    IReadOnlyList<HistoryDayReady> Days,
    HistoryLoadFinished? Finished);
