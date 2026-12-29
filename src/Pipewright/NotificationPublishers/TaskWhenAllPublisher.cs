namespace Pipewright.NotificationPublishers;

/// <summary>Starts every handler and awaits them together with <see cref="Task.WhenAll(IEnumerable{Task})"/>.</summary>
public class TaskWhenAllPublisher : INotificationPublisher
{
    /// <inheritdoc />
    public Task Publish(
        IEnumerable<NotificationHandlerExecutor> handlerExecutors,
        INotification notification,
        CancellationToken cancellationToken) =>
        Task.WhenAll(handlerExecutors
            .Select(executor => executor.HandlerCallback(notification, cancellationToken))
            .ToArray());
}
