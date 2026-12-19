namespace Njord.Domain.Instruments.Terms;

/// <summary>When an option can be exercised.</summary>
public enum ExerciseStyle
{
    /// <summary>Not set.</summary>
    None = 0,

    /// <summary>At expiry only.</summary>
    European = 1,

    /// <summary>At any time up to expiry.</summary>
    American = 2,
}
