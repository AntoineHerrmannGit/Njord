using Njord.Data.Sources;

namespace Njord.Data.Rates;

/// <summary>The answer of a provider of rate curves: the days published, or why it could not answer.</summary>
public sealed class RateCurveResponse
{
    private RateCurveResponse(IReadOnlyList<PublishedRateCurve> curves, ProviderFailure? failure)
    {
        Curves = curves;
        Failure = failure;
    }

    /// <summary>The curves, at most one a day; empty on failure.</summary>
    public IReadOnlyList<PublishedRateCurve> Curves { get; }

    /// <summary>Why the provider could not answer; null on success.</summary>
    public ProviderFailure? Failure { get; }

    /// <summary>The provider answered with <paramref name="curves"/>.</summary>
    public static RateCurveResponse Published(IReadOnlyList<PublishedRateCurve> curves)
    {
        ArgumentNullException.ThrowIfNull(curves);
        return new RateCurveResponse(curves, null);
    }

    /// <summary>The provider could not answer.</summary>
    public static RateCurveResponse Failed(ProviderFailure failure)
    {
        ArgumentNullException.ThrowIfNull(failure);
        return new RateCurveResponse([], failure);
    }
}
