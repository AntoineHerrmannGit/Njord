namespace Njord.Portfolio.Derivatives;

/// <summary>Why an option cannot be exercised now.</summary>
public enum ExerciseRejection
{
    /// <summary>It was exercised.</summary>
    None = 0,

    /// <summary>The instrument is not an option of the session.</summary>
    NotAnOption = 1,

    /// <summary>A European option is only exercised at its expiry, without being asked for.</summary>
    OnlyAtExpiry = 2,

    /// <summary>The quantity is not positive, or more than the options held.</summary>
    NotHeld = 3,

    /// <summary>The option is out of the money: the market is cheaper than its strike.</summary>
    OutOfTheMoney = 4,

    /// <summary>The underlying has no price yet.</summary>
    NoUnderlyingPrice = 5,
}
