using Pipewright;

namespace Pipewright.Tests;

public class SynchronousNotificationHandlerTests
{
    public record Rang : INotification;

    public class OnRang(Journal journal) : NotificationHandler<Rang>
    {
        protected override void Handle(Rang notification) => journal.Add("rang");
    }

    [Fact]
    public async Task Runs_synchronous_handlers()
    {
        var (mediator, journal) = TestHost.Create();

        await mediator.Publish(new Rang());

        Assert.Equal(["rang"], journal.Entries);
    }
}
