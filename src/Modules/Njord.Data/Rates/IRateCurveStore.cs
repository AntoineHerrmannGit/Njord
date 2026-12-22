namespace Njord.Data.Rates;

/// <summary>
/// Where the rate curves are kept between two runs, one history per curve, such as files of the data folder. The Host
/// writes them; any process reads them.
/// </summary>
public interface IRateCurveStore
{
    /// <summary>The history of <paramref name="id"/>; an empty one when nothing was ever saved.</summary>
    Task<RateCurveHistory> LoadAsync(RateCurveId id, CancellationToken cancellationToken);

    /// <summary>Replaces the history of its curve with <paramref name="history"/>, all or nothing.</summary>
    Task SaveAsync(RateCurveHistory history, CancellationToken cancellationToken);
}
