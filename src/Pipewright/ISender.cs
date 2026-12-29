namespace Pipewright;

/// <summary>Sends a request to its single handler, through the pipeline behaviors.</summary>
public interface ISender
{
    /// <summary>Sends a request that returns a value.</summary>
    /// <typeparam name="TResponse">The response type.</typeparam>
    /// <param name="request">The request.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The handler's response.</returns>
    Task<TResponse> Send<TResponse>(IRequest<TResponse> request, CancellationToken cancellationToken = default);

    /// <summary>Sends a request that does not return a value.</summary>
    /// <typeparam name="TRequest">The request type.</typeparam>
    /// <param name="request">The request.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    Task Send<TRequest>(TRequest request, CancellationToken cancellationToken = default)
        where TRequest : IRequest;

    /// <summary>Sends a request whose type is only known at run time.</summary>
    /// <param name="request">The request.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The handler's response, or <see cref="Unit"/> for requests without one.</returns>
    /// <exception cref="ArgumentException"><paramref name="request"/> is not a request.</exception>
    Task<object?> Send(object request, CancellationToken cancellationToken = default);

    /// <summary>Creates a stream from a request. The handler starts when the stream is enumerated.</summary>
    /// <typeparam name="TResponse">The type of the streamed items.</typeparam>
    /// <param name="request">The request.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The stream of items.</returns>
    IAsyncEnumerable<TResponse> CreateStream<TResponse>(IStreamRequest<TResponse> request, CancellationToken cancellationToken = default);

    /// <summary>Creates a stream from a request whose type is only known at run time.</summary>
    /// <param name="request">The request.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The stream of items.</returns>
    /// <exception cref="ArgumentException"><paramref name="request"/> is not a stream request.</exception>
    IAsyncEnumerable<object?> CreateStream(object request, CancellationToken cancellationToken = default);
}
