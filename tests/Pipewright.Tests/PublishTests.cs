using Pipewright;
using Pipewright.NotificationPublishers;

namespace Pipewright.Tests;

public class PublishTests
{
    public record OrderPlaced(int Id) : INotification;

    public record Unheard : INotification;

    public record Failing : INotification;

    public record BaseEvent : INotification;

    public record DerivedEvent : BaseEvent;

    public class SendEmail(Journal journal) : INotificationHandler<OrderPlaced>
    {
        public Task Handle(OrderPlaced notification, CancellationToken cancellationToken)
        {
            journal.Add($"email {notification.Id}");
            return Task.CompletedTask;
        }
    }

    public class UpdateStock(Journal journal) : INotificationHandler<OrderPlaced>
    {
        public Task Handle(OrderPlaced notification, CancellationToken cancellationToken)
        {
            journal.Add($"stock {notification.Id}");
            return Task.CompletedTask;
        }
    }

    public class FirstFailure(Journal journal) : INotificationHandler<Failing>
    {
        public async Task Handle(Failing notification, CancellationToken cancellationToken)
        {
            await Task.Yield();
            journal.Add("first");
            throw new InvalidOperationException("first");
        }
    }

    public class SecondFailure(Journal journal) : INotificationHandler<Failing>
    {
        public Task Handle(Failing notification, CancellationToken cancellationToken)
        {
            journal.Add("second");
            return Task.CompletedTask;
        }
    }

    public class BaseEventHandler(Journal journal) : INotificationHandler<BaseEvent>
    {
        public Task Handle(BaseEvent notification, CancellationToken cancellationToken)
        {
            journal.Add("base");
            return Task.CompletedTask;
        }
    }

    public class DerivedEventHandler(Journal journal) : INotificationHandler<DerivedEvent>
    {
        public Task Handle(DerivedEvent notification, CancellationToken cancellationToken)
        {
            journal.Add("derived");
            return Task.CompletedTask;
        }
    }

    public class LogEverything<TNotification>(Journal journal) : INotificationHandler<TNotification>
        where TNotification : BaseEvent
    {
        public Task Handle(TNotification notification, CancellationToken cancellationToken)
        {
            journal.Add("open");
            return Task.CompletedTask;
        }
    }

    [Fact]
    public async Task Runs_every_handler()
    {
        var (mediator, journal) = TestHost.Create();

        await mediator.Publish(new OrderPlaced(1));

        Assert.Equal(["email 1", "stock 1"], journal.Entries);
    }

    [Fact]
    public async Task Dispatches_a_notification_typed_as_object()
    {
        var (mediator, journal) = TestHost.Create();

        await mediator.Publish((object)new OrderPlaced(1));

        Assert.Equal(["email 1", "stock 1"], journal.Entries);
    }

    [Fact]
    public async Task Does_nothing_without_handlers()
    {
        var (mediator, journal) = TestHost.Create();

        await mediator.Publish(new Unheard());

        Assert.Empty(journal.Entries);
    }

    [Fact]
    public async Task Runs_base_and_open_generic_handlers_for_a_derived_notification()
    {
        var (mediator, journal) = TestHost.Create();

        await mediator.Publish<BaseEvent>(new DerivedEvent());

        Assert.Equal(["base", "derived", "open"], journal.Entries.Order());
    }

    [Fact]
    public async Task Stops_at_the_first_failure_by_default()
    {
        var (mediator, journal) = TestHost.Create();

        await Assert.ThrowsAsync<InvalidOperationException>(() => mediator.Publish(new Failing()));

        Assert.Equal(["first"], journal.Entries);
    }

    [Fact]
    public async Task Runs_every_handler_despite_failures_with_TaskWhenAllPublisher()
    {
        var (mediator, journal) = TestHost.Create(cfg => cfg.NotificationPublisherType = typeof(TaskWhenAllPublisher));

        await Assert.ThrowsAsync<InvalidOperationException>(() => mediator.Publish(new Failing()));

        Assert.Contains("second", journal.Entries);
    }

    [Fact]
    public async Task Rejects_objects_that_are_not_notifications()
    {
        var (mediator, _) = TestHost.Create();

        await Assert.ThrowsAsync<ArgumentException>(() => mediator.Publish(new object()));
        await Assert.ThrowsAsync<ArgumentNullException>(() => mediator.Publish((object)null!));
    }
}
