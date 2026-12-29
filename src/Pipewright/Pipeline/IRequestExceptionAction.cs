namespace Pipewright.Pipeline;

/// <summary>
/// Reacts to an exception thrown while a request is processed, without recovering from it.
/// Actions run from the most to the least specific exception type.
/// </summary>
/// <typeparam name="TRequest">The request type.</typeparam>
/// <typeparam name="TException">The exception type. Derived exceptions are included.</typeparam>
public interface IRequestExceptionAction<in TRequest, in TException>
    where TRequest : notnull
    where TException : Exception
{
    /// <summary>Runs the action.</summary>
    /// <param name="request">The request.</param>
    /// <param name="exception">The exception.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    Task Execute(TRequest request, TException exception, CancellationToken cancellationToken);
}
