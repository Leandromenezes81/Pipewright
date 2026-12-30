using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace Pipewright.Internal;

/// <summary>The requests found by one call to <c>AddPipewright</c>.</summary>
internal sealed record RequestsToValidate(IReadOnlyList<Type> Types);

/// <summary>
/// Stops the application from starting when a request has no handler. It runs with the host, not during registration,
/// so handlers registered after <c>AddPipewright</c> count too.
/// </summary>
internal sealed class HandlerValidator(IServiceProvider services, IEnumerable<RequestsToValidate> requests) : IHostedLifecycleService
{
    private const string Hint = "Add the missing handlers, or mark the requests handled elsewhere with [AllowMissingHandler].";

    // The host calls this before it starts any other service, including the web server.
    public Task StartingAsync(CancellationToken cancellationToken)
    {
        Validate();
        return Task.CompletedTask;
    }

    public Task StartAsync(CancellationToken cancellationToken) => Task.CompletedTask;

    public Task StartedAsync(CancellationToken cancellationToken) => Task.CompletedTask;

    public Task StoppingAsync(CancellationToken cancellationToken) => Task.CompletedTask;

    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;

    public Task StoppedAsync(CancellationToken cancellationToken) => Task.CompletedTask;

    private void Validate()
    {
        var registrations = services.GetRequiredService<IServiceProviderIsService>();
        var openHandlers = services.GetService<OpenHandlerRegistry>();

        var missing = requests
            .SelectMany(request => request.Types)
            .Distinct()
            .SelectMany(HandlerInterfaces, (request, handler) => (Request: request, Handler: handler))
            .Where(pair => !registrations.IsService(pair.Handler) && openHandlers?.FindClosedType(pair.Handler) is null)
            .OrderBy(pair => pair.Request.FullName, StringComparer.Ordinal)
            .ToArray();

        if (missing.Length == 0)
        {
            return;
        }

        var requestTypes = missing.Select(pair => pair.Request).Distinct().ToArray();
        var lines = missing.Select(pair => $"  - {pair.Request.FullName} (expected {DisplayName(pair.Handler)})");
        var summary = requestTypes.Length == 1 ? "1 request has no handler:" : $"{requestTypes.Length} requests have no handler:";

        throw new PipewrightValidationException(
            string.Join(Environment.NewLine, [summary, .. lines, Hint]),
            requestTypes);
    }

    /// <summary>The handler interfaces that sending a request of this type may resolve.</summary>
    public static IEnumerable<Type> HandlerInterfaces(Type requestType)
    {
        foreach (var requestInterface in requestType.GetInterfaces())
        {
            if (requestInterface == typeof(IRequest))
            {
                yield return typeof(IRequestHandler<>).MakeGenericType(requestType);
            }
            else if (requestInterface.IsGenericType)
            {
                var definition = requestInterface.GetGenericTypeDefinition();
                var response = requestInterface.GetGenericArguments()[0];

                if (definition == typeof(IRequest<>))
                {
                    yield return typeof(IRequestHandler<,>).MakeGenericType(requestType, response);
                }
                else if (definition == typeof(IStreamRequest<>))
                {
                    yield return typeof(IStreamRequestHandler<,>).MakeGenericType(requestType, response);
                }
            }
        }
    }

    private static string DisplayName(Type type) =>
        type.IsGenericType
            ? $"{type.Name.Split('`')[0]}<{string.Join(", ", type.GetGenericArguments().Select(DisplayName))}>"
            : type.Name;
}
