using System.Net;

namespace Njord.Connector.Massive.Tests.Fakes;

/// <summary>An answer of the fake Massive server.</summary>
internal sealed record RecordedResponse(HttpStatusCode Status, string Body);
