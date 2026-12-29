using System.Collections.Concurrent;
using Microsoft.Extensions.DependencyInjection;

namespace Pipewright.Internal;

/// <summary>Resolves the strongly typed handlers of a notification known only by its run-time type.</summary>
internal abstract class NotificationInvoker
{
    private static readonly ConcurrentDictionary<Type, NotificationInvoker> Cache = new();

    public abstract IEnumerable<NotificationHandlerExecutor> GetExecutors(IServiceProvider services);

    public static NotificationInvoker For(Type notificationType) =>
        Cache.GetOrAdd(
            notificationType,
            static type => (NotificationInvoker)Activator.CreateInstance(
                typeof(NotificationInvoker<>).MakeGenericType(type))!);
}

internal sealed class NotificationInvoker<TNotification> : NotificationInvoker
    where TNotification : INotification
{
    public override IEnumerable<NotificationHandlerExecutor> GetExecutors(IServiceProvider services) =>
        services.GetServices<INotificationHandler<TNotification>>()
            .Select(static handler => new NotificationHandlerExecutor(
                handler,
                (notification, token) => handler.Handle((TNotification)notification, token)));
}
