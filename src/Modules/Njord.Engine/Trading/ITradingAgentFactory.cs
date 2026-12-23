using Njord.Composition;
using Njord.Domain.Instruments;

namespace Njord.Engine.Trading;

/// <summary>Creates the agents of one kind, known by its name; each trades one session.</summary>
public interface ITradingAgentFactory : IKeyedService<string>
{
    /// <summary>Creates an agent; returns null and why when it cannot trade so.</summary>
    /// <param name="parameters">Its parameters, by name.</param>
    /// <param name="instruments">The instruments of the session.</param>
    /// <param name="problem">What is wrong, for the user.</param>
    ITradingAgent? TryCreate(IReadOnlyDictionary<string, string> parameters, IReadOnlyList<Instrument> instruments, out string? problem);
}
