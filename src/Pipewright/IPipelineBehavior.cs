namespace Pipewright;

/// <summary>Invokes the next step of the pipeline: another behavior or the request handler.</summary>
/// <typeparam name="TResponse">The response type.</typeparam>
/// <param name="cancellationToken">
/// The token for the next step. When omitted, the token given to <c>Send</c> is used.
/// </param>
public delegate Task<TResponse> RequestHandlerDelegate<TResponse>(CancellationToken cancellationToken = default);

/// <summary>
/// Wraps the handling of a request. Behaviors run in registration order, the first one outermost.
/// For requests without a response, <typeparamref name="TResponse"/> is <see cref="Unit"/>.
/// </summary>
/// <typeparam name="TRequest">The request type.</typeparam>
/// <typeparam name="TResponse">The response type.</typeparam>
public interface IPipelineBehavior<in TRequest, TResponse>
    where TRequest : notnull
{
    /// <summary>Runs the behavior. Not calling <paramref name="next"/> short-circuits the pipeline.</summary>
    /// <param name="request">The request.</param>
    /// <param name="next">The next step of the pipeline.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The response.</returns>
    Task<TResponse> Handle(TRequest request, RequestHandlerDelegate<TResponse> next, CancellationToken cancellationToken);
}
