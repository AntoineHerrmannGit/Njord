using Njord.Domain.MarketData;
using Njord.Domain.Time;

namespace Njord.Reference.CorporateActions;

/// <summary>When the corporate actions of an instrument were last asked of a source.</summary>
/// <param name="Source">The source.</param>
/// <param name="At">When it last answered.</param>
public sealed record CorporateActionCheck(DataSource Source, Timestamp At);
