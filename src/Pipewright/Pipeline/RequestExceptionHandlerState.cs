namespace Pipewright.Pipeline;

/// <summary>Tells whether an exception was handled, and with which response.</summary>
/// <typeparam name="TResponse">The response type.</typeparam>
public class RequestExceptionHandlerState<TResponse>
{
    /// <summary>Whether the exception was handled.</summary>
    public bool Handled { get; private set; }

    /// <summary>The response to return instead of throwing.</summary>
    public TResponse? Response { get; private set; }

    /// <summary>Marks the exception as handled.</summary>
    /// <param name="response">The response to return instead of throwing.</param>
    public void SetHandled(TResponse response)
    {
        Handled = true;
        Response = response;
    }
}
