namespace Pipewright;

/// <summary>Thrown when the application starts and some requests have no handler.</summary>
public class PipewrightValidationException : Exception
{
    /// <summary>Creates the exception.</summary>
    /// <param name="message">Lists the requests and the handlers they need.</param>
    /// <param name="requestTypes">The requests without a handler.</param>
    public PipewrightValidationException(string message, IReadOnlyList<Type> requestTypes)
        : base(message)
    {
        RequestTypes = requestTypes;
    }

    /// <summary>The requests without a handler.</summary>
    public IReadOnlyList<Type> RequestTypes { get; }
}
