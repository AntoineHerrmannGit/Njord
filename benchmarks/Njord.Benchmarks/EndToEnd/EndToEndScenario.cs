namespace Njord.Benchmarks.EndToEnd;

/// <summary>One run of the end-to-end measure.</summary>
/// <param name="Name">What it shows.</param>
/// <param name="WarmUp">Events sent first and not measured, while the processes compile and warm their caches.</param>
/// <param name="Events">Events measured.</param>
/// <param name="EventsPerSecond">Pace of the publisher; 0 for as fast as it can.</param>
/// <param name="Instruments">Topics the events are spread over.</param>
internal sealed record EndToEndScenario(string Name, int WarmUp, int Events, int EventsPerSecond, int Instruments);
