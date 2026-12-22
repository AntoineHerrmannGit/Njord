using Njord.Composition;

namespace Njord.Data.Rates;

/// <summary>
/// A published rate curve, such as that of the ECB (DATA-11). One per curve, reached through
/// <see cref="IServiceFactory{TKey, TService}"/>.
/// </summary>
public interface IRateCurveProvider : IKeyedService<RateCurveId>
{
    /// <summary>The curve provided.</summary>
    RateCurveId Curve { get; }

    /// <summary>
    /// The days published since <paramref name="from"/> included, or all of them when it is null. A source that
    /// publishes its whole history at once may answer with earlier days too, which reveals their revisions.
    /// </summary>
    /// <param name="from">The first day wanted: usually some days before the last one recorded, so that there is always an answer.</param>
    /// <param name="cancellationToken">Cancels the download.</param>
    Task<RateCurveResponse> FetchAsync(DateOnly? from, CancellationToken cancellationToken);
}
