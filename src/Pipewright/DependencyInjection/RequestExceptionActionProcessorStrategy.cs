namespace Microsoft.Extensions.DependencyInjection;

/// <summary>Decides which exceptions trigger the exception actions.</summary>
public enum RequestExceptionActionProcessorStrategy
{
    /// <summary>Only the exceptions that no exception handler recovers from.</summary>
    ApplyForUnhandledExceptions,

    /// <summary>Every exception.</summary>
    ApplyForAllExceptions,
}
