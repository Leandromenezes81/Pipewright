using Pipewright.Internal;
using Pipewright.NotificationPublishers;

namespace Pipewright;

/// <summary>Default <see cref="IMediator"/>, which resolves handlers and behaviors from an <see cref="IServiceProvider"/>.</summary>
public class Mediator : IMediator
{
    private readonly IServiceProvider _serviceProvider;
    private readonly INotificationPublisher _publisher;

    /// <summary>Creates a mediator that awaits notification handlers one at a time.</summary>
    /// <param name="serviceProvider">Resolves handlers and behaviors.</param>
    public Mediator(IServiceProvider serviceProvider)
        : this(serviceProvider, new ForeachAwaitPublisher())
    {
    }

    /// <summary>Creates a mediator with a custom notification publisher.</summary>
    /// <param name="serviceProvider">Resolves handlers and behaviors.</param>
    /// <param name="publisher">Decides how notification handlers are invoked.</param>
    public Mediator(IServiceProvider serviceProvider, INotificationPublisher publisher)
    {
        _serviceProvider = serviceProvider;
        _publisher = publisher;
    }

    /// <inheritdoc />
    public Task<TResponse> Send<TResponse>(IRequest<TResponse> request, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        return RequestInvoker.For<TResponse>(request.GetType()).Invoke(request, _serviceProvider, cancellationToken);
    }

    /// <inheritdoc />
    public Task Send<TRequest>(TRequest request, CancellationToken cancellationToken = default)
        where TRequest : IRequest
    {
        ArgumentNullException.ThrowIfNull(request);

        return RequestInvoker.ForVoid(request.GetType()).Invoke(request, _serviceProvider, cancellationToken);
    }

    /// <inheritdoc />
    public Task<object?> Send(object request, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        return RequestInvoker.ForUntyped(request.GetType()).InvokeUntyped(request, _serviceProvider, cancellationToken);
    }

    /// <inheritdoc />
    public IAsyncEnumerable<TResponse> CreateStream<TResponse>(IStreamRequest<TResponse> request, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        return StreamInvoker.For<TResponse>(request.GetType()).Invoke(request, _serviceProvider, cancellationToken);
    }

    /// <inheritdoc />
    public IAsyncEnumerable<object?> CreateStream(object request, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        return StreamInvoker.ForUntyped(request.GetType()).InvokeUntyped(request, _serviceProvider, cancellationToken);
    }

    /// <inheritdoc />
    public Task Publish(object notification, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(notification);

        return notification is INotification typed
            ? PublishNotification(typed, cancellationToken)
            : throw new ArgumentException($"{notification.GetType()} does not implement {nameof(INotification)}.", nameof(notification));
    }

    /// <inheritdoc />
    public Task Publish<TNotification>(TNotification notification, CancellationToken cancellationToken = default)
        where TNotification : INotification
    {
        ArgumentNullException.ThrowIfNull(notification);

        return PublishNotification(notification, cancellationToken);
    }

    /// <summary>Invokes the handlers of a notification. Override to customize publishing.</summary>
    /// <param name="handlerExecutors">The handlers to invoke, in registration order.</param>
    /// <param name="notification">The notification.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    protected virtual Task PublishCore(
        IEnumerable<NotificationHandlerExecutor> handlerExecutors,
        INotification notification,
        CancellationToken cancellationToken) =>
        _publisher.Publish(handlerExecutors, notification, cancellationToken);

    private Task PublishNotification(INotification notification, CancellationToken cancellationToken) =>
        PublishCore(
            NotificationInvoker.For(notification.GetType()).GetExecutors(_serviceProvider),
            notification,
            cancellationToken);
}
