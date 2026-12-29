using Microsoft.Extensions.DependencyInjection;
using Pipewright;

namespace Pipewright.Tests;

public class GenericHandlerTests
{
    public interface IEntity;

    public class Customer : IEntity;

    public class Invoice : IEntity;

    public record GetName<T> : IRequest<string>
        where T : IEntity;

    public record Purge<T> : IRequest
        where T : IEntity;

    public record Pair<T1, T2> : IRequest<string>
        where T1 : IEntity
        where T2 : IEntity;

    public class GetNameHandler<T>(Journal journal) : IRequestHandler<GetName<T>, string>, IDisposable
        where T : IEntity
    {
        public Task<string> Handle(GetName<T> request, CancellationToken cancellationToken) => Task.FromResult(typeof(T).Name);

        public void Dispose()
        {
            journal.Add("disposed");
            GC.SuppressFinalize(this);
        }
    }

    public class PurgeHandler<T>(Journal journal) : IRequestHandler<Purge<T>>
        where T : IEntity
    {
        public Task Handle(Purge<T> request, CancellationToken cancellationToken)
        {
            journal.Add($"purged {typeof(T).Name}");
            return Task.CompletedTask;
        }
    }

    public class PairHandler<T1, T2> : IRequestHandler<Pair<T1, T2>, string>
        where T1 : IEntity
        where T2 : IEntity
    {
        public Task<string> Handle(Pair<T1, T2> request, CancellationToken cancellationToken) =>
            Task.FromResult($"{typeof(T1).Name}+{typeof(T2).Name}");
    }

    [Fact]
    public async Task Runs_open_generic_handlers_when_asked()
    {
        var (mediator, journal) = TestHost.Create(cfg => cfg.RegisterGenericHandlers = true);

        Assert.Equal("Customer", await mediator.Send(new GetName<Customer>()));
        Assert.Equal("Invoice", await mediator.Send(new GetName<Invoice>()));
        Assert.Equal("Invoice+Customer", await mediator.Send(new Pair<Invoice, Customer>()));
        await mediator.Send(new Purge<Invoice>());
        Assert.Equal(["purged Invoice"], journal.Entries);
    }

    [Fact]
    public async Task Ignores_open_generic_handlers_by_default()
    {
        var (mediator, _) = TestHost.Create();

        await Assert.ThrowsAsync<InvalidOperationException>(() => mediator.Send(new GetName<Customer>()));
    }

    [Fact]
    public async Task Disposes_generic_handlers_with_their_scope()
    {
        using var provider = new ServiceCollection()
            .AddSingleton<Journal>()
            .AddPipewright(cfg =>
            {
                cfg.RegisterServicesFromAssemblyContaining<Journal>();
                cfg.RegisterGenericHandlers = true;
            })
            .BuildServiceProvider();

        using (var scope = provider.CreateScope())
        {
            await scope.ServiceProvider.GetRequiredService<IMediator>().Send(new GetName<Customer>());
        }

        Assert.Equal(["disposed"], provider.GetRequiredService<Journal>().Entries);
    }
}
