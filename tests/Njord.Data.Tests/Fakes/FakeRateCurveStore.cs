using Njord.Data.Rates;

namespace Njord.Data.Tests.Fakes;

/// <summary>Rate curves kept in memory.</summary>
internal sealed class FakeRateCurveStore : IRateCurveStore
{
    private readonly Dictionary<RateCurveId, RateCurveHistory> _histories = [];

    public Task<RateCurveHistory> LoadAsync(RateCurveId id, CancellationToken cancellationToken)
        => Task.FromResult(_histories.GetValueOrDefault(id) ?? RateCurveHistory.Empty(id));

    public Task SaveAsync(RateCurveHistory history, CancellationToken cancellationToken)
    {
        _histories[history.Id] = history;
        return Task.CompletedTask;
    }
}
