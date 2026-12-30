using System.Reflection;
using Pipewright;
using Pipewright.Entities;
using Pipewright.NotificationPublishers;
using Pipewright.Pipeline;

// Same namespace as IServiceCollection, so no extra using is needed at startup.
namespace Microsoft.Extensions.DependencyInjection;

/// <summary>Options for <see cref="PipewrightServiceCollectionExtensions.AddPipewright(IServiceCollection, Action{PipewrightServiceConfiguration})"/>.</summary>
public class PipewrightServiceConfiguration
{
    internal List<Assembly> AssembliesToRegister { get; } = [];

    /// <summary>Behaviors to register, in execution order.</summary>
    public List<ServiceDescriptor> BehaviorsToRegister { get; } = [];

    /// <summary>Stream behaviors to register, in execution order.</summary>
    public List<ServiceDescriptor> StreamBehaviorsToRegister { get; } = [];

    /// <summary>Request pre-processors to register, in execution order.</summary>
    public List<ServiceDescriptor> RequestPreProcessorsToRegister { get; } = [];

    /// <summary>Request post-processors to register, in execution order.</summary>
    public List<ServiceDescriptor> RequestPostProcessorsToRegister { get; } = [];

    /// <summary>Whether to register the request pre- and post-processors found in the scanned assemblies. Off by default.</summary>
    public bool AutoRegisterRequestProcessors { get; set; }

    /// <summary>
    /// Whether to register the open generic request handlers found in the scanned assemblies,
    /// such as <c>GetByIdHandler&lt;T&gt; : IRequestHandler&lt;GetById&lt;T&gt;, T&gt;</c>. Off by default.
    /// </summary>
    public bool RegisterGenericHandlers { get; set; }

    /// <summary>
    /// Whether to stop the application from starting when a request found in the scanned assemblies has no handler.
    /// Off by default. The check runs when the host starts, and skips open generic requests, requests marked with
    /// <see cref="AllowMissingHandlerAttribute"/> and the types rejected by <see cref="TypeEvaluator"/>.
    /// </summary>
    public bool ValidateHandlers { get; set; }

    /// <summary>
    /// Whether exception actions also run for exceptions that an exception handler recovers from.
    /// By default they run only for unhandled exceptions.
    /// </summary>
    public RequestExceptionActionProcessorStrategy RequestExceptionActionProcessorStrategy { get; set; }

    /// <summary>Filters the types considered during assembly scanning. Accepts every type by default.</summary>
    public Func<Type, bool> TypeEvaluator { get; set; } = _ => true;

    /// <summary>The <see cref="IMediator"/> implementation. Defaults to <see cref="Mediator"/>.</summary>
    public Type MediatorImplementationType { get; set; } = typeof(Mediator);

    /// <summary>The notification publisher instance. Ignored when <see cref="NotificationPublisherType"/> is set.</summary>
    public INotificationPublisher NotificationPublisher { get; set; } = new ForeachAwaitPublisher();

    /// <summary>The notification publisher type, resolved from the container.</summary>
    public Type? NotificationPublisherType { get; set; }

    /// <summary>
    /// Lifetime of <see cref="IMediator"/>, <see cref="ISender"/> and <see cref="IPublisher"/>.
    /// Handlers are always transient.
    /// </summary>
    public ServiceLifetime Lifetime { get; set; } = ServiceLifetime.Transient;

    /// <summary>Registers the handlers of the assembly that contains <typeparamref name="T"/>.</summary>
    /// <typeparam name="T">Any type of the assembly.</typeparam>
    /// <returns>This configuration.</returns>
    public PipewrightServiceConfiguration RegisterServicesFromAssemblyContaining<T>() =>
        RegisterServicesFromAssemblyContaining(typeof(T));

    /// <summary>Registers the handlers of the assembly that contains <paramref name="type"/>.</summary>
    /// <param name="type">Any type of the assembly.</param>
    /// <returns>This configuration.</returns>
    public PipewrightServiceConfiguration RegisterServicesFromAssemblyContaining(Type type) =>
        RegisterServicesFromAssembly(type.Assembly);

    /// <summary>Registers the handlers of an assembly.</summary>
    /// <param name="assembly">The assembly to scan.</param>
    /// <returns>This configuration.</returns>
    public PipewrightServiceConfiguration RegisterServicesFromAssembly(Assembly assembly) =>
        RegisterServicesFromAssemblies(assembly);

    /// <summary>Registers the handlers of several assemblies.</summary>
    /// <param name="assemblies">The assemblies to scan.</param>
    /// <returns>This configuration.</returns>
    public PipewrightServiceConfiguration RegisterServicesFromAssemblies(params Assembly[] assemblies)
    {
        AssembliesToRegister.AddRange(assemblies);
        return this;
    }

    /// <summary>Adds a behavior for one specific request.</summary>
    /// <typeparam name="TServiceType">The closed <see cref="IPipelineBehavior{TRequest, TResponse}"/>.</typeparam>
    /// <typeparam name="TImplementationType">The behavior.</typeparam>
    /// <param name="serviceLifetime">The behavior's lifetime.</param>
    /// <returns>This configuration.</returns>
    public PipewrightServiceConfiguration AddBehavior<TServiceType, TImplementationType>(ServiceLifetime serviceLifetime = ServiceLifetime.Transient) =>
        AddBehavior(typeof(TServiceType), typeof(TImplementationType), serviceLifetime);

    /// <summary>Adds a behavior for every closed <see cref="IPipelineBehavior{TRequest, TResponse}"/> it implements.</summary>
    /// <typeparam name="TImplementationType">The behavior.</typeparam>
    /// <param name="serviceLifetime">The behavior's lifetime.</param>
    /// <returns>This configuration.</returns>
    public PipewrightServiceConfiguration AddBehavior<TImplementationType>(ServiceLifetime serviceLifetime = ServiceLifetime.Transient) =>
        AddBehavior(typeof(TImplementationType), serviceLifetime);

    /// <summary>Adds a behavior for every closed <see cref="IPipelineBehavior{TRequest, TResponse}"/> it implements.</summary>
    /// <param name="implementationType">The behavior.</param>
    /// <param name="serviceLifetime">The behavior's lifetime.</param>
    /// <returns>This configuration.</returns>
    /// <exception cref="InvalidOperationException">The type is not a behavior.</exception>
    public PipewrightServiceConfiguration AddBehavior(Type implementationType, ServiceLifetime serviceLifetime = ServiceLifetime.Transient) =>
        AddClosed(BehaviorsToRegister, typeof(IPipelineBehavior<,>), implementationType, serviceLifetime);

    /// <summary>Adds a behavior for one specific request.</summary>
    /// <param name="serviceType">The closed <see cref="IPipelineBehavior{TRequest, TResponse}"/>.</param>
    /// <param name="implementationType">The behavior.</param>
    /// <param name="serviceLifetime">The behavior's lifetime.</param>
    /// <returns>This configuration.</returns>
    public PipewrightServiceConfiguration AddBehavior(Type serviceType, Type implementationType, ServiceLifetime serviceLifetime = ServiceLifetime.Transient)
    {
        BehaviorsToRegister.Add(new ServiceDescriptor(serviceType, implementationType, serviceLifetime));
        return this;
    }

    /// <summary>Adds an open generic behavior, applied to every request that satisfies its constraints.</summary>
    /// <param name="openBehaviorType">The behavior, such as <c>typeof(LoggingBehavior&lt;,&gt;)</c>.</param>
    /// <param name="serviceLifetime">The behavior's lifetime.</param>
    /// <returns>This configuration.</returns>
    /// <exception cref="InvalidOperationException">The type is not an open generic behavior.</exception>
    public PipewrightServiceConfiguration AddOpenBehavior(Type openBehaviorType, ServiceLifetime serviceLifetime = ServiceLifetime.Transient) =>
        AddOpen(BehaviorsToRegister, typeof(IPipelineBehavior<,>), openBehaviorType, serviceLifetime);

    /// <summary>Adds several open generic behaviors, in execution order.</summary>
    /// <param name="openBehaviorTypes">The behaviors.</param>
    /// <param name="serviceLifetime">The lifetime of the behaviors.</param>
    /// <returns>This configuration.</returns>
    /// <exception cref="InvalidOperationException">One of the types is not an open generic behavior.</exception>
    public PipewrightServiceConfiguration AddOpenBehaviors(IEnumerable<Type> openBehaviorTypes, ServiceLifetime serviceLifetime = ServiceLifetime.Transient) =>
        AddOpenBehaviors(openBehaviorTypes.Select(type => new OpenBehavior(type, serviceLifetime)));

    /// <summary>Adds several open generic behaviors, each with its own lifetime, in execution order.</summary>
    /// <param name="openBehaviors">The behaviors.</param>
    /// <returns>This configuration.</returns>
    /// <exception cref="InvalidOperationException">One of the types is not an open generic behavior.</exception>
    public PipewrightServiceConfiguration AddOpenBehaviors(IEnumerable<OpenBehavior> openBehaviors)
    {
        foreach (var behavior in openBehaviors)
        {
            AddOpenBehavior(behavior.OpenBehaviorType, behavior.ServiceLifetime);
        }

        return this;
    }

    /// <summary>Adds a stream behavior for one specific request.</summary>
    /// <typeparam name="TServiceType">The closed <see cref="IStreamPipelineBehavior{TRequest, TResponse}"/>.</typeparam>
    /// <typeparam name="TImplementationType">The implementation.</typeparam>
    /// <param name="serviceLifetime">The implementation's lifetime.</param>
    /// <returns>This configuration.</returns>
    public PipewrightServiceConfiguration AddStreamBehavior<TServiceType, TImplementationType>(ServiceLifetime serviceLifetime = ServiceLifetime.Transient) =>
        AddStreamBehavior(typeof(TServiceType), typeof(TImplementationType), serviceLifetime);

    /// <summary>Adds a stream behavior for one specific request.</summary>
    /// <param name="serviceType">The closed <see cref="IStreamPipelineBehavior{TRequest, TResponse}"/>.</param>
    /// <param name="implementationType">The implementation.</param>
    /// <param name="serviceLifetime">The implementation's lifetime.</param>
    /// <returns>This configuration.</returns>
    public PipewrightServiceConfiguration AddStreamBehavior(Type serviceType, Type implementationType, ServiceLifetime serviceLifetime = ServiceLifetime.Transient)
    {
        StreamBehaviorsToRegister.Add(new ServiceDescriptor(serviceType, implementationType, serviceLifetime));
        return this;
    }

    /// <summary>Adds a stream behavior for every closed <see cref="IStreamPipelineBehavior{TRequest, TResponse}"/> it implements.</summary>
    /// <typeparam name="TImplementationType">The implementation.</typeparam>
    /// <param name="serviceLifetime">The implementation's lifetime.</param>
    /// <returns>This configuration.</returns>
    /// <exception cref="InvalidOperationException">The type does not implement the interface.</exception>
    public PipewrightServiceConfiguration AddStreamBehavior<TImplementationType>(ServiceLifetime serviceLifetime = ServiceLifetime.Transient) =>
        AddStreamBehavior(typeof(TImplementationType), serviceLifetime);

    /// <summary>Adds a stream behavior for every closed <see cref="IStreamPipelineBehavior{TRequest, TResponse}"/> it implements.</summary>
    /// <param name="implementationType">The implementation.</param>
    /// <param name="serviceLifetime">The implementation's lifetime.</param>
    /// <returns>This configuration.</returns>
    /// <exception cref="InvalidOperationException">The type does not implement the interface.</exception>
    public PipewrightServiceConfiguration AddStreamBehavior(Type implementationType, ServiceLifetime serviceLifetime = ServiceLifetime.Transient) =>
        AddClosed(StreamBehaviorsToRegister, typeof(IStreamPipelineBehavior<,>), implementationType, serviceLifetime);

    /// <summary>Adds an open generic stream behavior, applied to every request that satisfies its constraints.</summary>
    /// <param name="openBehaviorType">The open generic type, such as <c>typeof(MyType&lt;,&gt;)</c>.</param>
    /// <param name="serviceLifetime">The implementation's lifetime.</param>
    /// <returns>This configuration.</returns>
    /// <exception cref="InvalidOperationException">The type is not open generic or does not implement the interface.</exception>
    public PipewrightServiceConfiguration AddOpenStreamBehavior(Type openBehaviorType, ServiceLifetime serviceLifetime = ServiceLifetime.Transient) =>
        AddOpen(StreamBehaviorsToRegister, typeof(IStreamPipelineBehavior<,>), openBehaviorType, serviceLifetime);

    /// <summary>Adds a request pre-processor for one specific request.</summary>
    /// <typeparam name="TServiceType">The closed <see cref="IRequestPreProcessor{TRequest}"/>.</typeparam>
    /// <typeparam name="TImplementationType">The implementation.</typeparam>
    /// <param name="serviceLifetime">The implementation's lifetime.</param>
    /// <returns>This configuration.</returns>
    public PipewrightServiceConfiguration AddRequestPreProcessor<TServiceType, TImplementationType>(ServiceLifetime serviceLifetime = ServiceLifetime.Transient) =>
        AddRequestPreProcessor(typeof(TServiceType), typeof(TImplementationType), serviceLifetime);

    /// <summary>Adds a request pre-processor for one specific request.</summary>
    /// <param name="serviceType">The closed <see cref="IRequestPreProcessor{TRequest}"/>.</param>
    /// <param name="implementationType">The implementation.</param>
    /// <param name="serviceLifetime">The implementation's lifetime.</param>
    /// <returns>This configuration.</returns>
    public PipewrightServiceConfiguration AddRequestPreProcessor(Type serviceType, Type implementationType, ServiceLifetime serviceLifetime = ServiceLifetime.Transient)
    {
        RequestPreProcessorsToRegister.Add(new ServiceDescriptor(serviceType, implementationType, serviceLifetime));
        return this;
    }

    /// <summary>Adds a request pre-processor for every closed <see cref="IRequestPreProcessor{TRequest}"/> it implements.</summary>
    /// <typeparam name="TImplementationType">The implementation.</typeparam>
    /// <param name="serviceLifetime">The implementation's lifetime.</param>
    /// <returns>This configuration.</returns>
    /// <exception cref="InvalidOperationException">The type does not implement the interface.</exception>
    public PipewrightServiceConfiguration AddRequestPreProcessor<TImplementationType>(ServiceLifetime serviceLifetime = ServiceLifetime.Transient) =>
        AddRequestPreProcessor(typeof(TImplementationType), serviceLifetime);

    /// <summary>Adds a request pre-processor for every closed <see cref="IRequestPreProcessor{TRequest}"/> it implements.</summary>
    /// <param name="implementationType">The implementation.</param>
    /// <param name="serviceLifetime">The implementation's lifetime.</param>
    /// <returns>This configuration.</returns>
    /// <exception cref="InvalidOperationException">The type does not implement the interface.</exception>
    public PipewrightServiceConfiguration AddRequestPreProcessor(Type implementationType, ServiceLifetime serviceLifetime = ServiceLifetime.Transient) =>
        AddClosed(RequestPreProcessorsToRegister, typeof(IRequestPreProcessor<>), implementationType, serviceLifetime);

    /// <summary>Adds an open generic request pre-processor, applied to every request that satisfies its constraints.</summary>
    /// <param name="openBehaviorType">The open generic type, such as <c>typeof(MyType&lt;&gt;)</c>.</param>
    /// <param name="serviceLifetime">The implementation's lifetime.</param>
    /// <returns>This configuration.</returns>
    /// <exception cref="InvalidOperationException">The type is not open generic or does not implement the interface.</exception>
    public PipewrightServiceConfiguration AddOpenRequestPreProcessor(Type openBehaviorType, ServiceLifetime serviceLifetime = ServiceLifetime.Transient) =>
        AddOpen(RequestPreProcessorsToRegister, typeof(IRequestPreProcessor<>), openBehaviorType, serviceLifetime);

    /// <summary>Adds a request post-processor for one specific request.</summary>
    /// <typeparam name="TServiceType">The closed <see cref="IRequestPostProcessor{TRequest, TResponse}"/>.</typeparam>
    /// <typeparam name="TImplementationType">The implementation.</typeparam>
    /// <param name="serviceLifetime">The implementation's lifetime.</param>
    /// <returns>This configuration.</returns>
    public PipewrightServiceConfiguration AddRequestPostProcessor<TServiceType, TImplementationType>(ServiceLifetime serviceLifetime = ServiceLifetime.Transient) =>
        AddRequestPostProcessor(typeof(TServiceType), typeof(TImplementationType), serviceLifetime);

    /// <summary>Adds a request post-processor for one specific request.</summary>
    /// <param name="serviceType">The closed <see cref="IRequestPostProcessor{TRequest, TResponse}"/>.</param>
    /// <param name="implementationType">The implementation.</param>
    /// <param name="serviceLifetime">The implementation's lifetime.</param>
    /// <returns>This configuration.</returns>
    public PipewrightServiceConfiguration AddRequestPostProcessor(Type serviceType, Type implementationType, ServiceLifetime serviceLifetime = ServiceLifetime.Transient)
    {
        RequestPostProcessorsToRegister.Add(new ServiceDescriptor(serviceType, implementationType, serviceLifetime));
        return this;
    }

    /// <summary>Adds a request post-processor for every closed <see cref="IRequestPostProcessor{TRequest, TResponse}"/> it implements.</summary>
    /// <typeparam name="TImplementationType">The implementation.</typeparam>
    /// <param name="serviceLifetime">The implementation's lifetime.</param>
    /// <returns>This configuration.</returns>
    /// <exception cref="InvalidOperationException">The type does not implement the interface.</exception>
    public PipewrightServiceConfiguration AddRequestPostProcessor<TImplementationType>(ServiceLifetime serviceLifetime = ServiceLifetime.Transient) =>
        AddRequestPostProcessor(typeof(TImplementationType), serviceLifetime);

    /// <summary>Adds a request post-processor for every closed <see cref="IRequestPostProcessor{TRequest, TResponse}"/> it implements.</summary>
    /// <param name="implementationType">The implementation.</param>
    /// <param name="serviceLifetime">The implementation's lifetime.</param>
    /// <returns>This configuration.</returns>
    /// <exception cref="InvalidOperationException">The type does not implement the interface.</exception>
    public PipewrightServiceConfiguration AddRequestPostProcessor(Type implementationType, ServiceLifetime serviceLifetime = ServiceLifetime.Transient) =>
        AddClosed(RequestPostProcessorsToRegister, typeof(IRequestPostProcessor<,>), implementationType, serviceLifetime);

    /// <summary>Adds an open generic request post-processor, applied to every request that satisfies its constraints.</summary>
    /// <param name="openBehaviorType">The open generic type, such as <c>typeof(MyType&lt;,&gt;)</c>.</param>
    /// <param name="serviceLifetime">The implementation's lifetime.</param>
    /// <returns>This configuration.</returns>
    /// <exception cref="InvalidOperationException">The type is not open generic or does not implement the interface.</exception>
    public PipewrightServiceConfiguration AddOpenRequestPostProcessor(Type openBehaviorType, ServiceLifetime serviceLifetime = ServiceLifetime.Transient) =>
        AddOpen(RequestPostProcessorsToRegister, typeof(IRequestPostProcessor<,>), openBehaviorType, serviceLifetime);

    private PipewrightServiceConfiguration AddClosed(
        List<ServiceDescriptor> descriptors,
        Type openInterface,
        Type implementationType,
        ServiceLifetime serviceLifetime)
    {
        descriptors.AddRange(InterfacesClosing(implementationType, openInterface)
            .Select(serviceType => new ServiceDescriptor(serviceType, implementationType, serviceLifetime)));
        return this;
    }

    private PipewrightServiceConfiguration AddOpen(
        List<ServiceDescriptor> descriptors,
        Type openInterface,
        Type implementationType,
        ServiceLifetime serviceLifetime)
    {
        if (!implementationType.IsGenericTypeDefinition)
        {
            throw new InvalidOperationException($"{implementationType} must be an open generic type.");
        }

        _ = InterfacesClosing(implementationType, openInterface);
        descriptors.Add(new ServiceDescriptor(openInterface, implementationType, serviceLifetime));
        return this;
    }

    private static Type[] InterfacesClosing(Type implementationType, Type openInterface)
    {
        var interfaces = Array.FindAll(
            implementationType.GetInterfaces(),
            i => i.IsGenericType && i.GetGenericTypeDefinition() == openInterface);

        return interfaces.Length > 0
            ? interfaces
            : throw new InvalidOperationException($"{implementationType} must implement {openInterface}.");
    }
}
