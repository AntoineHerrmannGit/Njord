using Njord.Domain.Time;

namespace Njord.Domain.Calendars;

/// <summary>A trading session placed in time, in UTC: from its opening instant, included, to its closing instant, excluded.</summary>
public readonly record struct SessionWindow
{
    /// <summary>Creates a window.</summary>
    /// <exception cref="ArgumentException"><paramref name="close"/> is not after <paramref name="open"/>.</exception>
    public SessionWindow(Timestamp open, Timestamp close)
    {
        if (close <= open)
        {
            throw new ArgumentException($"A session must close after it opens ({open} to {close}).", nameof(close));
        }

        Open = open;
        Close = close;
    }

    /// <summary>Opening instant, included.</summary>
    public Timestamp Open { get; }

    /// <summary>Closing instant, excluded.</summary>
    public Timestamp Close { get; }

    /// <summary>True when the market is open at <paramref name="time"/> in this window.</summary>
    public bool Contains(Timestamp time)
        => time >= Open && time < Close;

    /// <summary>The window, e.g. <c>[2026-12-18T14:30:00.000000000Z, 2026-12-18T21:00:00.000000000Z)</c>.</summary>
    public override string ToString()
        => $"[{Open}, {Close})";
}
