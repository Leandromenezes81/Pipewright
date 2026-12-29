namespace Pipewright.Pipeline;

/// <summary>
/// Handles an exception thrown while a request is processed, and may recover from it by supplying a response.
/// Handlers run from the most to the least specific exception type, until one of them recovers.
/// </summary>
/// <typeparam name="TRequest">The request type.</typeparam>
/// <typeparam name="TResponse">The response type.</typeparam>
/// <typeparam name="TException">The exception type. Derived exceptions are handled too.</typeparam>
public interface IRequestExceptionHandler<in TRequest, TResponse, in TException>
    where TRequest : notnull
    where TException : Exception
{
    /// <summary>Handles the exception.</summary>
    /// <param name="request">The request.</param>
    /// <param name="exception">The exception.</param>
    /// <param name="state">Call <see cref="RequestExceptionHandlerState{TResponse}.SetHandled"/> to recover.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    Task Handle(
        TRequest request,
        TException exception,
        RequestExceptionHandlerState<TResponse> state,
        CancellationToken cancellationToken);
}
