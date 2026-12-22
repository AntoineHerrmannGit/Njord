using Njord.Data.Rates;
using Njord.Domain.Rates;
using Njord.Domain.Time;

namespace Njord.Storage.Rates;

/// <summary>Turns the versions of a curve into their JSON records, and back.</summary>
internal static class RateCurveRecordMapper
{
    public static RateCurveRecord ToRecord(RateCurveVersion version)
    {
        var record = new RateCurveRecord { Day = version.Day, KnownSince = version.KnownSince.ToDateTime() };
        switch (version.Curve)
        {
            case SvenssonCurve curve:
                record.Svensson = ToSvenssonRecord(curve);
                break;
            case ParYieldCurve curve:
                record.ParYields = curve.Yields.Select(yield => new ParYieldRecord { Years = yield.Years, Percent = yield.Percent }).ToList();
                break;
            default:
                throw new NotSupportedException($"{version.Curve.GetType().Name} has no JSON form.");
        }

        return record;
    }

    /// <exception cref="InvalidDataException">The record of <paramref name="path"/> is not a curve.</exception>
    public static RateCurveVersion ToVersion(RateCurveRecord record, string path)
    {
        try
        {
            return new RateCurveVersion(record.Day, ToCurve(record), ToTimestamp(record.KnownSince));
        }
        catch (ArgumentException exception)
        {
            throw new InvalidDataException($"{path}: the curve of {record.Day:yyyy-MM-dd} is invalid: {exception.Message}", exception);
        }
    }

    public static Timestamp ToTimestamp(DateTime utc)
        => Timestamp.FromDateTime(DateTime.SpecifyKind(utc, DateTimeKind.Utc));

    private static RateCurve ToCurve(RateCurveRecord record)
    {
        if (record.Svensson is not null && record.ParYields is null)
        {
            var svensson = record.Svensson;
            var parameters = new SvenssonParameters(svensson.Beta0, svensson.Beta1, svensson.Beta2, svensson.Beta3, svensson.Tau1, svensson.Tau2);
            return new SvenssonCurve(parameters, svensson.MinimumYears, svensson.MaximumYears);
        }

        if (record.ParYields is not null && record.Svensson is null)
        {
            return new ParYieldCurve(record.ParYields.Select(yield => new ParYield(yield.Years, yield.Percent)).ToList());
        }

        throw new ArgumentException("Give either 'svensson' or 'parYields'.");
    }

    private static SvenssonRecord ToSvenssonRecord(SvenssonCurve curve)
        => new()
        {
            Beta0 = curve.Parameters.Beta0,
            Beta1 = curve.Parameters.Beta1,
            Beta2 = curve.Parameters.Beta2,
            Beta3 = curve.Parameters.Beta3,
            Tau1 = curve.Parameters.Tau1,
            Tau2 = curve.Parameters.Tau2,
            MinimumYears = curve.MinimumYears,
            MaximumYears = curve.MaximumYears,
        };
}
