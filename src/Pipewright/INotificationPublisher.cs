namespace Pipewright;

/// <summary>Decides how the handlers of a notification are invoked.</summary>
public interface INotificationPublisher
{
    /// <summary>Invokes the handlers.</summary>
    /// <param name="handlerExecutors">The handlers to invoke, in registration order.</param>
    /// <param name="notification">The notification.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    Task Publish(
        IEnumerable<NotificationHandlerExecutor> handlerExecutors,
        INotification notification,
        CancellationToken cancellationToken);
}

/// <summary>A notification handler and the callback that invokes it.</summary>
/// <param name="HandlerInstance">The handler.</param>
/// <param name="HandlerCallback">Invokes the handler.</param>
public record NotificationHandlerExecutor(
    object HandlerInstance,
    Func<INotification, CancellationToken, Task> HandlerCallback);
