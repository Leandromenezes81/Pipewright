namespace Pipewright;

/// <summary>Publishes a notification to all of its handlers.</summary>
public interface IPublisher
{
    /// <summary>Publishes a notification whose type is only known at run time.</summary>
    /// <param name="notification">The notification.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <exception cref="ArgumentException"><paramref name="notification"/> is not a notification.</exception>
    Task Publish(object notification, CancellationToken cancellationToken = default);

    /// <summary>Publishes a notification.</summary>
    /// <typeparam name="TNotification">The notification type.</typeparam>
    /// <param name="notification">The notification.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    Task Publish<TNotification>(TNotification notification, CancellationToken cancellationToken = default)
        where TNotification : INotification;
}
