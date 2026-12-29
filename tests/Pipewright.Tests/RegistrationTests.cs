using Microsoft.Extensions.DependencyInjection;
using Pipewright;

namespace Pipewright.Tests;

public class RegistrationTests
{
    [Fact]
    public void Requires_at_least_one_assembly()
    {
        Assert.Throws<ArgumentException>(() => new ServiceCollection().AddPipewright(_ => { }));
    }

    [Fact]
    public void Resolves_sender_and_publisher_as_the_same_scoped_mediator()
    {
        using var provider = new ServiceCollection()
            .AddPipewright(cfg =>
            {
                cfg.RegisterServicesFromAssemblyContaining<Journal>();
                cfg.Lifetime = ServiceLifetime.Scoped;
            })
            .BuildServiceProvider(validateScopes: true);
        using var scope = provider.CreateScope();
        var mediator = scope.ServiceProvider.GetRequiredService<IMediator>();

        Assert.Same(mediator, scope.ServiceProvider.GetRequiredService<ISender>());
        Assert.Same(mediator, scope.ServiceProvider.GetRequiredService<IPublisher>());
    }

    [Fact]
    public async Task Ignores_types_rejected_by_the_type_evaluator()
    {
        var (mediator, _) = TestHost.Create(cfg => cfg.TypeEvaluator = type => type != typeof(SendTests.PingHandler));

        await Assert.ThrowsAsync<InvalidOperationException>(() => mediator.Send(new SendTests.Ping("ping")));
    }

    [Fact]
    public async Task Does_not_duplicate_notification_handlers_when_registered_twice()
    {
        using var provider = new ServiceCollection()
            .AddSingleton<Journal>()
            .AddPipewright(cfg => cfg.RegisterServicesFromAssemblyContaining<Journal>())
            .AddPipewright(cfg => cfg.RegisterServicesFromAssemblyContaining<Journal>())
            .BuildServiceProvider();

        await provider.GetRequiredService<IMediator>().Publish(new PublishTests.OrderPlaced(1));

        Assert.Equal(["email 1", "stock 1"], provider.GetRequiredService<Journal>().Entries);
    }
}
