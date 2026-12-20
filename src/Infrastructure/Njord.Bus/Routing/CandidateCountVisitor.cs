namespace Njord.Bus.Routing;

/// <summary>Counts the subscriptions that could handle a command or a request, before one is chosen.</summary>
internal struct CandidateCountVisitor : IRouteVisitor
{
    /// <summary>How many subscriptions match.</summary>
    public int Count { get; private set; }

    public bool Visit(RouteEntry entry)
    {
        Count++;
        return true;
    }
}
