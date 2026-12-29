namespace Pipewright.Pipeline;

/// <summary>
/// Runs after the behaviors and the handler of a request complete successfully.
/// For requests without a response, <typeparamref name="TResponse"/> is <see cref="Unit"/>.
/// </summary>
/// <typeparam name="TRequest">The request type.</typeparam>
/// <typeparam name="TResponse">The response type.</typeparam>
public interface IRequestPostProcessor<in TRequest, in TResponse>
    where TRequest : notnull
{
    /// <summary>Processes the request and its response.</summary>
    /// <param name="request">The request.</param>
    /// <param name="response">The response.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    Task Process(TRequest request, TResponse response, CancellationToken cancellationToken);
}
