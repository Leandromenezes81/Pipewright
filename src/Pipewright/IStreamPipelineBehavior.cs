namespace Pipewright;

/// <summary>Invokes the next step of a stream pipeline: another behavior or the stream handler.</summary>
/// <typeparam name="TResponse">The type of the streamed items.</typeparam>
public delegate IAsyncEnumerable<TResponse> StreamHandlerDelegate<out TResponse>();

/// <summary>Wraps the handling of a stream request. Behaviors run in registration order, the first one outermost.</summary>
/// <typeparam name="TRequest">The request type.</typeparam>
/// <typeparam name="TResponse">The type of the streamed items.</typeparam>
public interface IStreamPipelineBehavior<in TRequest, TResponse>
    where TRequest : notnull
{
    /// <summary>Runs the behavior. Not calling <paramref name="next"/> short-circuits the pipeline.</summary>
    /// <param name="request">The request.</param>
    /// <param name="next">The next step of the pipeline.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The stream of items.</returns>
    IAsyncEnumerable<TResponse> Handle(TRequest request, StreamHandlerDelegate<TResponse> next, CancellationToken cancellationToken);
}
