namespace Pipewright.Pipeline;

/// <summary>Runs before the behaviors and the handler of a request.</summary>
/// <typeparam name="TRequest">The request type.</typeparam>
public interface IRequestPreProcessor<in TRequest>
    where TRequest : notnull
{
    /// <summary>Processes the request.</summary>
    /// <param name="request">The request.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    Task Process(TRequest request, CancellationToken cancellationToken);
}
