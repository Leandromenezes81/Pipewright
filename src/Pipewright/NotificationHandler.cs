namespace Pipewright;

/// <summary>Base class for notification handlers that run synchronously.</summary>
/// <typeparam name="TNotification">The notification type.</typeparam>
public abstract class NotificationHandler<TNotification> : INotificationHandler<TNotification>
    where TNotification : INotification
{
    Task INotificationHandler<TNotification>.Handle(TNotification notification, CancellationToken cancellationToken)
    {
        Handle(notification);
        return Task.CompletedTask;
    }

    /// <summary>Handles the notification.</summary>
    /// <param name="notification">The notification.</param>
    protected abstract void Handle(TNotification notification);
}
