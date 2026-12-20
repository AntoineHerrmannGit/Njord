namespace Njord.Bus;

/// <summary>Answers a request, or acknowledges a command.</summary>
/// <typeparam name="TRequest">Type of the request or command.</typeparam>
/// <typeparam name="TReply">Type of the reply.</typeparam>
public delegate ValueTask<TReply> BusResponder<in TRequest, TReply>(TRequest request, MessageContext context, CancellationToken cancellationToken);
