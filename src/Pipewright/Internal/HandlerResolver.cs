using Microsoft.Extensions.DependencyInjection;

namespace Pipewright.Internal;

/// <summary>Resolves the single handler of a request.</summary>
internal static class HandlerResolver
{
    public static THandler Resolve<THandler>(IServiceProvider services)
        where THandler : notnull
    {
        if (services.GetService<THandler>() is { } handler)
        {
            return handler;
        }

        var closedType = services.GetService<OpenHandlerRegistry>()?.FindClosedType(typeof(THandler));

        return closedType is null
            ? services.GetRequiredService<THandler>()
            : (THandler)services.GetRequiredService(closedType);
    }
}
