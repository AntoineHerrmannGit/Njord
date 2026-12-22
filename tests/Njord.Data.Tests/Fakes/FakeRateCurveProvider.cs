using Njord.Data.Rates;

namespace Njord.Data.Tests.Fakes;

/// <summary>A publisher of one curve that gives the answer set by the test, and keeps the days asked from.</summary>
internal sealed class FakeRateCurveProvider : IRateCurveProvider
{
    public FakeRateCurveProvider(RateCurveId curve)
    {
        Curve = curve;
    }

    public RateCurveId Curve { get; }

    public RateCurveId Key
        => Curve;

    /// <summary>The next answers.</summary>
    public RateCurveResponse Answer { get; set; } = RateCurveResponse.Published([]);

    /// <summary>The first day of each request; null for the whole history.</summary>
    public List<DateOnly?> AskedFrom { get; } = [];

    public Task<RateCurveResponse> FetchAsync(DateOnly? from, CancellationToken cancellationToken)
    {
        AskedFrom.Add(from);
        return Task.FromResult(Answer);
    }
}
