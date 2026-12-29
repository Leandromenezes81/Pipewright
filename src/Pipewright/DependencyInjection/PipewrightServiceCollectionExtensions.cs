using Microsoft.Extensions.DependencyInjection.Extensions;
using Pipewright;
using Pipewright.Internal;
using Pipewright.Pipeline;

namespace Microsoft.Extensions.DependencyInjection;

/// <summary>Registers Pipewright in an <see cref="IServiceCollection"/>.</summary>
public static class PipewrightServiceCollectionExtensions
{
    /// <summary>Registers the mediator, the configured behaviors and the handlers found in the given assemblies.</summary>
    /// <param name="services">The service collection.</param>
    /// <param name="configuration">Configures the registration.</param>
    /// <returns>The service collection.</returns>
    /// <exception cref="ArgumentException">No assembly was given to scan.</exception>
    public static IServiceCollection AddPipewright(
        this IServiceCollection services,
        Action<PipewrightServiceConfiguration> configuration)
    {
        var options = new PipewrightServiceConfiguration();
        configuration(options);

        return services.AddPipewright(options);
    }

    /// <summary>Registers the mediator, the configured behaviors and the handlers found in the given assemblies.</summary>
    /// <param name="services">The service collection.</param>
    /// <param name="configuration">The registration options.</param>
    /// <returns>The service collection.</returns>
    /// <exception cref="ArgumentException">No assembly was given to scan.</exception>
    public static IServiceCollection AddPipewright(
        this IServiceCollection services,
        PipewrightServiceConfiguration configuration)
    {
        if (configuration.AssembliesToRegister.Count == 0)
        {
            throw new ArgumentException("No assemblies to scan. Supply at least one assembly to scan for handlers.", nameof(configuration));
        }

        HandlerScanner.Register(services, configuration);

        services.TryAdd(new ServiceDescriptor(typeof(IMediator), configuration.MediatorImplementationType, configuration.Lifetime));
        services.TryAdd(new ServiceDescriptor(typeof(ISender), sp => sp.GetRequiredService<IMediator>(), configuration.Lifetime));
        services.TryAdd(new ServiceDescriptor(typeof(IPublisher), sp => sp.GetRequiredService<IMediator>(), configuration.Lifetime));
        services.TryAdd(configuration.NotificationPublisherType is { } publisherType
            ? new ServiceDescriptor(typeof(INotificationPublisher), publisherType, configuration.Lifetime)
            : new ServiceDescriptor(typeof(INotificationPublisher), configuration.NotificationPublisher));

        services.TryAddEnumerable(configuration.RequestPreProcessorsToRegister);
        services.TryAddEnumerable(configuration.RequestPostProcessorsToRegister);

        // The first behavior registered is the outermost: exceptions, then processors, then the configured behaviors.
        AddExceptionBehaviors(services, configuration.RequestExceptionActionProcessorStrategy);
        AddBehaviorIfUsed(services, typeof(IRequestPreProcessor<>), typeof(RequestPreProcessorBehavior<,>));
        AddBehaviorIfUsed(services, typeof(IRequestPostProcessor<,>), typeof(RequestPostProcessorBehavior<,>));
        services.TryAddEnumerable(configuration.BehaviorsToRegister);
        services.TryAddEnumerable(configuration.StreamBehaviorsToRegister);

        return services;
    }

    private static void AddExceptionBehaviors(IServiceCollection services, RequestExceptionActionProcessorStrategy strategy)
    {
        // Actions placed outside the handlers only see the exceptions that the handlers let through.
        if (strategy == RequestExceptionActionProcessorStrategy.ApplyForUnhandledExceptions)
        {
            AddBehaviorIfUsed(services, typeof(IRequestExceptionAction<,>), typeof(RequestExceptionActionProcessorBehavior<,>));
            AddBehaviorIfUsed(services, typeof(IRequestExceptionHandler<,,>), typeof(RequestExceptionProcessorBehavior<,>));
        }
        else
        {
            AddBehaviorIfUsed(services, typeof(IRequestExceptionHandler<,,>), typeof(RequestExceptionProcessorBehavior<,>));
            AddBehaviorIfUsed(services, typeof(IRequestExceptionAction<,>), typeof(RequestExceptionActionProcessorBehavior<,>));
        }
    }

    // Applications that do not use a feature do not pay for its behavior.
    private static void AddBehaviorIfUsed(IServiceCollection services, Type openInterface, Type behaviorType)
    {
        if (services.Any(service => service.ServiceType == openInterface
            || (service.ServiceType.IsGenericType && service.ServiceType.GetGenericTypeDefinition() == openInterface)))
        {
            services.TryAddEnumerable(ServiceDescriptor.Transient(typeof(IPipelineBehavior<,>), behaviorType));
        }
    }
}
