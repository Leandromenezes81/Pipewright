using System.Reflection;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using Pipewright.Pipeline;

namespace Pipewright.Internal;

/// <summary>Finds handlers in assemblies and registers them as transient services.</summary>
internal static class HandlerScanner
{
    private static readonly Type[] SingleHandlerInterfaces =
    [
        typeof(IRequestHandler<,>),
        typeof(IRequestHandler<>),
        typeof(IStreamRequestHandler<,>),
    ];

    public static void Register(IServiceCollection services, PipewrightServiceConfiguration configuration)
    {
        var concreteTypes = configuration.AssembliesToRegister
            .Distinct()
            .SelectMany(assembly => assembly.DefinedTypes)
            .Where(type => !type.IsAbstract && configuration.TypeEvaluator(type))
            .ToArray<Type>();
        var types = concreteTypes.Where(type => type.IsClass).ToArray();
        var closedTypes = types.Where(type => !type.ContainsGenericParameters).ToArray();
        var openTypes = types.Where(type => type.IsGenericTypeDefinition).ToArray();

        foreach (var openInterface in SingleHandlerInterfaces)
        {
            RegisterSingleHandlers(services, closedTypes, openInterface);
        }

        if (configuration.RegisterGenericHandlers)
        {
            RegisterOpenRequestHandlers(services, openTypes);
        }

        RegisterMultipleHandlers(services, closedTypes, openTypes, typeof(INotificationHandler<>));
        RegisterMultipleHandlers(services, closedTypes, openTypes, typeof(IRequestExceptionHandler<,,>));
        RegisterMultipleHandlers(services, closedTypes, openTypes, typeof(IRequestExceptionAction<,>));

        if (configuration.AutoRegisterRequestProcessors)
        {
            RegisterMultipleHandlers(services, closedTypes, openTypes, typeof(IRequestPreProcessor<>));
            RegisterMultipleHandlers(services, closedTypes, openTypes, typeof(IRequestPostProcessor<,>));
        }

        if (configuration.ValidateHandlers)
        {
            RegisterValidation(services, concreteTypes);
        }
    }

    // Requests can be structs, unlike handlers.
    private static void RegisterValidation(IServiceCollection services, Type[] concreteTypes)
    {
        var requests = concreteTypes
            .Where(type => !type.ContainsGenericParameters
                && !type.IsDefined(typeof(AllowMissingHandlerAttribute), inherit: false)
                && HandlerValidator.HandlerInterfaces(type).Any())
            .ToArray();

        services.AddSingleton(new RequestsToValidate(requests));
        services.TryAddEnumerable(ServiceDescriptor.Singleton<IHostedService, HandlerValidator>());
    }

    // A request has a single handler: the first one registered wins.
    private static void RegisterSingleHandlers(IServiceCollection services, Type[] closedTypes, Type openInterface)
    {
        foreach (var type in closedTypes)
        {
            foreach (var handlerInterface in InterfacesClosing(type, openInterface))
            {
                services.TryAddTransient(handlerInterface, type);
            }
        }
    }

    private static void RegisterOpenRequestHandlers(IServiceCollection services, Type[] openTypes)
    {
        foreach (var type in openTypes.Where(type => SingleHandlerInterfaces.Any(i => InterfacesClosing(type, i).Any())))
        {
            services.TryAddTransient(type, type);
            services.AddSingleton(new OpenHandler(type));
        }

        services.TryAddSingleton<OpenHandlerRegistry>();
    }

    private static void RegisterMultipleHandlers(IServiceCollection services, Type[] closedTypes, Type[] openTypes, Type openInterface)
    {
        var handlerInterfaces = closedTypes.SelectMany(type => InterfacesClosing(type, openInterface)).Distinct();

        foreach (var handlerInterface in handlerInterfaces)
        {
            foreach (var type in closedTypes.Where(type => Handles(type, handlerInterface, openInterface)))
            {
                services.TryAddEnumerable(ServiceDescriptor.Transient(handlerInterface, type));
            }
        }

        // The container closes these itself, as long as both sides have the same type parameters.
        foreach (var type in openTypes.Where(type => InterfacesClosing(type, openInterface)
            .Any(i => i.GetGenericArguments().SequenceEqual(type.GetGenericArguments()))))
        {
            services.TryAddEnumerable(ServiceDescriptor.Transient(openInterface, type));
        }
    }

    // These interfaces are contravariant, so a handler of a base message is also registered
    // for every derived message that has a handler of its own. Exception types must match exactly,
    // because the base exceptions are looked up separately, after the more specific ones.
    private static bool Handles(Type type, Type handlerInterface, Type openInterface)
    {
        if (!handlerInterface.IsAssignableFrom(type))
        {
            return false;
        }

        var exceptionType = handlerInterface.GetGenericArguments()[^1];

        return !typeof(Exception).IsAssignableFrom(exceptionType)
            || InterfacesClosing(type, openInterface).Any(i =>
                i.GetGenericArguments()[^1] == exceptionType && handlerInterface.IsAssignableFrom(i));
    }

    private static IEnumerable<Type> InterfacesClosing(Type type, Type openInterface) =>
        type.GetInterfaces().Where(i => i.IsGenericType && i.GetGenericTypeDefinition() == openInterface);
}
