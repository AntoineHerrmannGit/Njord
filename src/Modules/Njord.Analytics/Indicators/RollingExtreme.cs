namespace Njord.Analytics.Indicators;

/// <summary>
/// The highest or the lowest of the last values. It only keeps the candidates: a value followed by a better one can
/// never be the extreme again. Each value enters and leaves once, so that the cost does not depend on the length, and
/// nothing is rounded.
/// </summary>
internal sealed class RollingExtreme
{
    private readonly bool _isHighest;

    /// <summary>The candidates, in a ring, from the best and oldest to the last value received.</summary>
    private readonly double[] _candidates;

    /// <summary>Rank in the series of each candidate, to know when it leaves the window.</summary>
    private readonly long[] _ranks;
    private int _first;
    private int _candidateCount;
    private long _received;

    private RollingExtreme(int length, bool isHighest)
    {
        _candidates = new double[length];
        _ranks = new long[length];
        _isHighest = isHighest;
    }

    /// <summary>True when as many values as the length were received.</summary>
    public bool IsFull
        => _received >= _candidates.Length;

    /// <summary>The extreme of the last values; at least one must have been received.</summary>
    public double Value
        => _candidates[_first];

    /// <summary>The highest of the last <paramref name="length"/> values.</summary>
    public static RollingExtreme Highest(int length)
        => new(length, isHighest: true);

    /// <summary>The lowest of the last <paramref name="length"/> values.</summary>
    public static RollingExtreme Lowest(int length)
        => new(length, isHighest: false);

    /// <summary>Adds a value; the oldest leaves a full window.</summary>
    public void Add(double value)
    {
        var hasFirstLeft = _candidateCount > 0 && _ranks[_first] <= _received - _candidates.Length;
        if (hasFirstLeft)
        {
            _first = IndexOf(1);
            _candidateCount--;
        }

        while (_candidateCount > 0 && IsAsGood(value, _candidates[IndexOf(_candidateCount - 1)]))
        {
            _candidateCount--;
        }

        var last = IndexOf(_candidateCount);
        _candidates[last] = value;
        _ranks[last] = _received;
        _candidateCount++;
        _received++;
    }

    /// <summary>Multiplies every value by <paramref name="factor"/>, positive: their order does not change.</summary>
    public void Rescale(double factor)
    {
        for (var position = 0; position < _candidateCount; position++)
        {
            _candidates[IndexOf(position)] *= factor;
        }
    }

    private bool IsAsGood(double value, double candidate)
        => _isHighest ? value >= candidate : value <= candidate;

    /// <summary>Place in the ring of the candidate at <paramref name="position"/>, from 0 for the first.</summary>
    private int IndexOf(int position)
    {
        var index = _first + position;
        return index < _candidates.Length ? index : index - _candidates.Length;
    }
}
