using Microsoft.Extensions.DependencyInjection;

namespace Pipewright;

/// <summary>
/// Marks a request that may have no handler in this application, such as a contract handled by another one.
/// <see cref="PipewrightServiceConfiguration.ValidateHandlers"/> skips it. Sending it without a handler still fails.
/// </summary>
/// <remarks>Requests that derive from a marked request are not marked.</remarks>
[AttributeUsage(AttributeTargets.Class | AttributeTargets.Struct, Inherited = false)]
public sealed class AllowMissingHandlerAttribute : Attribute;
