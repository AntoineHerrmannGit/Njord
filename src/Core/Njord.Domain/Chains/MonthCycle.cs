namespace Njord.Domain.Chains;

/// <summary>
/// The delivery months a strategy or a continuous series goes through, e.g. March, June, September and December for
/// equity index futures (<c>HMUZ</c>). Written with the futures month codes: F G H J K M N Q U V X Z for January to
/// December.
/// </summary>
public readonly record struct MonthCycle
{
    private const string MonthCodes = "FGHJKMNQUVXZ";
    private const int AllMonths = 0b1111_1111_1111;

    private readonly int _months;

    private MonthCycle(int months)
        => _months = months;

    /// <summary>Every month.</summary>
    public static MonthCycle All
        => new(AllMonths);

    /// <summary>March, June, September and December.</summary>
    public static MonthCycle Quarterly
        => FromCodes("HMUZ");

    /// <summary>The cycle of the months given by their futures codes, e.g. <c>GJMQVZ</c> for gold.</summary>
    /// <exception cref="ArgumentException">The text is empty or holds a character that is not a month code.</exception>
    public static MonthCycle FromCodes(string codes)
    {
        ArgumentException.ThrowIfNullOrEmpty(codes);
        var months = 0;
        foreach (var code in codes)
        {
            var index = MonthCodes.IndexOf(code, StringComparison.Ordinal);
            if (index < 0)
            {
                throw new ArgumentException($"'{code}' is not a futures month code ({MonthCodes}).", nameof(codes));
            }

            months |= 1 << index;
        }

        return new MonthCycle(months);
    }

    /// <summary>True when <paramref name="month"/> (1 to 12) is in the cycle.</summary>
    public bool Contains(int month)
        => month >= 1 && month <= 12 && (_months & (1 << (month - 1))) != 0;

    /// <summary>The month codes, e.g. <c>HMUZ</c>.</summary>
    public override string ToString()
    {
        var codes = new System.Text.StringBuilder();
        for (var month = 1; month <= 12; month++)
        {
            if (Contains(month))
            {
                codes.Append(MonthCodes[month - 1]);
            }
        }

        return codes.ToString();
    }
}
