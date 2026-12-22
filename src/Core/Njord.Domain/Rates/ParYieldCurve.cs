namespace Njord.Domain.Rates;

/// <summary>
/// A curve published as par yields, such as the daily curve of the US Treasury. The zero-coupon rates are deduced from
/// them: up to six months a bill pays once, at its end; beyond, the discount factor of each half-year is the one that
/// makes a bond with semiannual coupons worth its face value, par yields being read on straight lines between the
/// published maturities. Between two half-years the forward rate is constant.
/// </summary>
public sealed class ParYieldCurve : RateCurve
{
    private const double HalfYear = 0.5;
    private const double PercentToFraction = 0.01;

    /// <summary>The maturities the discount factors were deduced for, from 0, and minus the logarithm of each factor.</summary>
    private readonly double[] _nodeYears;
    private readonly double[] _nodeExponents;

    /// <summary>Creates a curve from its published yields.</summary>
    /// <param name="yields">The yields, by strictly increasing maturity; those beyond six months end on a half-year.</param>
    /// <exception cref="ArgumentException">
    /// There is no yield, the maturities are not strictly increasing, the last one is not a half-year, or the yields
    /// contradict each other (a discount factor would not be positive).
    /// </exception>
    public ParYieldCurve(IReadOnlyList<ParYield> yields)
        : base(FirstOf(yields).Years, yields[^1].Years)
    {
        CheckMaturities(yields);
        Yields = [.. yields];
        var nodes = BuildNodes(Yields);
        _nodeYears = nodes.Select(node => node.Years).ToArray();
        _nodeExponents = nodes.Select(node => -Math.Log(node.Factor)).ToArray();
    }

    /// <summary>The yields as published, by maturity.</summary>
    public IReadOnlyList<ParYield> Yields { get; }

    /// <inheritdoc />
    public override bool HasSameFiguresAs(RateCurve other)
        => other is ParYieldCurve curve && curve.Yields.SequenceEqual(Yields);

    /// <inheritdoc />
    protected override double ComputeZeroRate(double years)
    {
        if (years <= _nodeYears[1])
        {
            return _nodeExponents[1] / _nodeYears[1];
        }

        var next = Array.FindIndex(_nodeYears, node => node >= years);
        var previous = next - 1;
        var share = (years - _nodeYears[previous]) / (_nodeYears[next] - _nodeYears[previous]);
        var exponent = _nodeExponents[previous] + (share * (_nodeExponents[next] - _nodeExponents[previous]));
        return exponent / years;
    }

    private static ParYield FirstOf(IReadOnlyList<ParYield> yields)
    {
        ArgumentNullException.ThrowIfNull(yields);
        if (yields.Count == 0)
        {
            throw new ArgumentException("A curve needs at least one yield.", nameof(yields));
        }

        return yields[0];
    }

    private static void CheckMaturities(IReadOnlyList<ParYield> yields)
    {
        var previousYears = 0.0;
        foreach (var yield in yields)
        {
            if (!double.IsFinite(yield.Percent) || !(yield.Years > previousYears))
            {
                throw new ArgumentException($"{yield} is not a yield after {previousYears} years.", nameof(yields));
            }

            previousYears = yield.Years;
        }

        if (previousYears > HalfYear && !double.IsInteger(previousYears / HalfYear))
        {
            throw new ArgumentException($"The last maturity, {previousYears} years, must be a whole number of half-years.", nameof(yields));
        }
    }

    private static List<(double Years, double Factor)> BuildNodes(IReadOnlyList<ParYield> yields)
    {
        var nodes = new List<(double Years, double Factor)> { (0, 1) };
        foreach (var bill in yields.Where(yield => yield.Years < HalfYear))
        {
            AddNode(nodes, bill.Years, 1 / (1 + (bill.Percent * PercentToFraction * bill.Years)));
        }

        var couponFactors = 0.0;
        var halfYears = (int)(yields[^1].Years / HalfYear);
        for (var index = 1; index <= halfYears; index++)
        {
            var years = index * HalfYear;
            var coupon = InterpolatePercent(yields, years) * PercentToFraction * HalfYear;
            var factor = (1 - (coupon * couponFactors)) / (1 + coupon);
            AddNode(nodes, years, factor);
            couponFactors += factor;
        }

        return nodes;
    }

    private static void AddNode(List<(double Years, double Factor)> nodes, double years, double factor)
    {
        if (!double.IsFinite(factor) || factor <= 0)
        {
            throw new ArgumentException($"The yields contradict each other: 1 paid in {years} years would be worth {factor}.");
        }

        nodes.Add((years, factor));
    }

    /// <summary>The par yield of a maturity, on the straight line between its two neighbours; the first yield before it.</summary>
    private static double InterpolatePercent(IReadOnlyList<ParYield> yields, double years)
    {
        var previous = yields[0];
        foreach (var next in yields)
        {
            if (next.Years >= years)
            {
                return next.Years.Equals(previous.Years)
                    ? next.Percent
                    : previous.Percent + ((years - previous.Years) / (next.Years - previous.Years) * (next.Percent - previous.Percent));
            }

            previous = next;
        }

        return previous.Percent;
    }
}
