using Njord.Data.Sources;

namespace Njord.Connector.Massive;

/// <summary>What a call to Massive gave: the value read from its answer, or why there is none.</summary>
internal sealed class MassiveAnswer<T>
{
    private MassiveAnswer(T? value, ProviderFailure? failure)
    {
        Value = value;
        Failure = failure;
    }

    /// <summary>The value read; meaningful only when <see cref="Failure"/> is null.</summary>
    public T? Value { get; }

    /// <summary>Why the call gave nothing; null when it succeeded.</summary>
    public ProviderFailure? Failure { get; }

    public static MassiveAnswer<T> Read(T value)
        => new(value, null);

    public static MassiveAnswer<T> Failed(ProviderFailure failure)
        => new(default, failure);
}
