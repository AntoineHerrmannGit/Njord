using Njord.Domain.Numerics;

namespace Njord.Domain.CorporateActions;

/// <summary>
/// A number of shares received for a number of shares held, e.g. 4 for 1 in a split, 1 for 10 in a reverse split, 1
/// new share for 20 held in a stock dividend.
/// </summary>
public readonly record struct ShareRatio
{
    /// <summary>Creates a ratio.</summary>
    /// <param name="received">Shares received.</param>
    /// <param name="held">For this number of shares held.</param>
    /// <exception cref="ArgumentOutOfRangeException">A number is not strictly positive.</exception>
    public ShareRatio(int received, int held)
    {
        if (received <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(received), received, "A ratio needs a strictly positive number of shares.");
        }

        if (held <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(held), held, "A ratio needs a strictly positive number of shares.");
        }

        Received = received;
        Held = held;
    }

    /// <summary>Shares received.</summary>
    public int Received { get; }

    /// <summary>For this number of shares held.</summary>
    public int Held { get; }

    /// <summary>The ratio as a number, e.g. 4 for 4:1, 0.1 for 1:10.</summary>
    public decimal Value
        => (decimal)Received / Held;

    /// <summary>
    /// Shares received for <paramref name="held"/>, rounded towards zero to the quantity scale (10⁻⁶); negative for a
    /// short position.
    /// </summary>
    public Quantity Apply(Quantity held)
    {
        var receivedRaw = (Int128)held.Raw * Received / Held;
        return new Quantity((long)receivedRaw);
    }

    /// <summary>Text such as <c>4:1</c>.</summary>
    public override string ToString()
        => $"{Received}:{Held}";
}
