namespace Njord.Bus.Routing;

/// <summary>
/// What the routing tree does with each subscription that matches a frame. Implemented by structs passed by
/// reference, so that a walk through the tree neither allocates nor boxes.
/// </summary>
internal interface IRouteVisitor
{
    /// <summary>Visits a matching subscription; false stops the walk.</summary>
    bool Visit(RouteEntry entry);
}
