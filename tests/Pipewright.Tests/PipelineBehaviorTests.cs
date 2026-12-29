using Microsoft.Extensions.DependencyInjection;
using Pipewright;
using Pipewright.Entities;

namespace Pipewright.Tests;

public class PipelineBehaviorTests
{
    public interface IAudited;

    public record Echo(string Text) : IRequest<string>;

    public record AuditedEcho(string Text) : IRequest<string>, IAudited;

    public record Touch : IRequest;

    public record ReadToken : IRequest<CancellationToken>;

    public class EchoHandler(Journal journal) : IRequestHandler<Echo, string>, IRequestHandler<AuditedEcho, string>
    {
        public Task<string> Handle(Echo request, CancellationToken cancellationToken) => Reply(request.Text);

        public Task<string> Handle(AuditedEcho request, CancellationToken cancellationToken) => Reply(request.Text);

        private Task<string> Reply(string text)
        {
            journal.Add("handler");
            return Task.FromResult(text);
        }
    }

    public class TouchHandler(Journal journal) : IRequestHandler<Touch>
    {
        public Task Handle(Touch request, CancellationToken cancellationToken)
        {
            journal.Add("handler");
            return Task.CompletedTask;
        }
    }

    public class ReadTokenHandler : IRequestHandler<ReadToken, CancellationToken>
    {
        public Task<CancellationToken> Handle(ReadToken request, CancellationToken cancellationToken) =>
            Task.FromResult(cancellationToken);
    }

    public class Outer<TRequest, TResponse>(Journal journal) : IPipelineBehavior<TRequest, TResponse>
        where TRequest : notnull
    {
        public async Task<TResponse> Handle(TRequest request, RequestHandlerDelegate<TResponse> next, CancellationToken cancellationToken)
        {
            journal.Add("outer before");
            var response = await next();
            journal.Add("outer after");
            return response;
        }
    }

    public class Inner<TRequest, TResponse>(Journal journal) : IPipelineBehavior<TRequest, TResponse>
        where TRequest : notnull
    {
        public async Task<TResponse> Handle(TRequest request, RequestHandlerDelegate<TResponse> next, CancellationToken cancellationToken)
        {
            journal.Add("inner before");
            var response = await next(cancellationToken);
            journal.Add("inner after");
            return response;
        }
    }

    public class Audit<TRequest, TResponse>(Journal journal) : IPipelineBehavior<TRequest, TResponse>
        where TRequest : IAudited
    {
        public Task<TResponse> Handle(TRequest request, RequestHandlerDelegate<TResponse> next, CancellationToken cancellationToken)
        {
            journal.Add("audit");
            return next();
        }
    }

    public class CachedEcho : IPipelineBehavior<Echo, string>
    {
        public Task<string> Handle(Echo request, RequestHandlerDelegate<string> next, CancellationToken cancellationToken) =>
            Task.FromResult("cached");
    }

    public class ReplaceToken(CancellationTokenSource source) : IPipelineBehavior<ReadToken, CancellationToken>
    {
        public Task<CancellationToken> Handle(ReadToken request, RequestHandlerDelegate<CancellationToken> next, CancellationToken cancellationToken) =>
            next(source.Token);
    }

    [Fact]
    public async Task Runs_behaviors_in_registration_order_around_the_handler()
    {
        var (mediator, journal) = TestHost.Create(cfg => cfg
            .AddOpenBehavior(typeof(Outer<,>))
            .AddOpenBehavior(typeof(Inner<,>)));

        await mediator.Send(new Echo("hi"));

        Assert.Equal(["outer before", "inner before", "handler", "inner after", "outer after"], journal.Entries);
    }

    [Fact]
    public async Task Runs_behaviors_for_requests_without_response()
    {
        var (mediator, journal) = TestHost.Create(cfg => cfg.AddOpenBehavior(typeof(Outer<,>)));

        await mediator.Send(new Touch());

        Assert.Equal(["outer before", "handler", "outer after"], journal.Entries);
    }

    [Fact]
    public async Task Skips_open_behaviors_whose_constraints_are_not_met()
    {
        var (mediator, journal) = TestHost.Create(cfg => cfg.AddOpenBehavior(typeof(Audit<,>)));

        await mediator.Send(new Echo("hi"));
        await mediator.Send(new AuditedEcho("hi"));

        Assert.Equal(["handler", "audit", "handler"], journal.Entries);
    }

    [Fact]
    public async Task Lets_a_behavior_short_circuit_the_handler()
    {
        var (mediator, journal) = TestHost.Create(cfg => cfg.AddBehavior<CachedEcho>());

        Assert.Equal("cached", await mediator.Send(new Echo("hi")));
        Assert.Empty(journal.Entries);
    }

    [Fact]
    public async Task Uses_the_token_given_to_send_when_next_is_called_without_one()
    {
        var (mediator, _) = TestHost.Create(cfg => cfg.AddOpenBehavior(typeof(Outer<,>)));
        using var source = new CancellationTokenSource();

        Assert.Equal(source.Token, await mediator.Send(new ReadToken(), source.Token));
    }

    [Fact]
    public async Task Lets_a_behavior_replace_the_token()
    {
        using var source = new CancellationTokenSource();
        var behavior = new ReplaceToken(source);
        var (mediator, _) = TestHost.Create(cfg => cfg.BehaviorsToRegister.Add(
            new(typeof(IPipelineBehavior<ReadToken, CancellationToken>), behavior)));

        Assert.Equal(source.Token, await mediator.Send(new ReadToken()));
    }

    [Fact]
    public async Task Adds_several_open_behaviors_at_once()
    {
        var (mediator, journal) = TestHost.Create(cfg => cfg
            .AddOpenBehaviors([typeof(Outer<,>)])
            .AddOpenBehaviors([new OpenBehavior(typeof(Inner<,>), ServiceLifetime.Scoped)]));

        await mediator.Send(new Echo("hi"));

        Assert.Equal(["outer before", "inner before", "handler", "inner after", "outer after"], journal.Entries);
    }

    [Fact]
    public void Rejects_types_that_are_not_behaviors()
    {
        Assert.Throws<InvalidOperationException>(() => TestHost.Create(cfg => cfg.AddBehavior<EchoHandler>()));
        Assert.Throws<InvalidOperationException>(() => TestHost.Create(cfg => cfg.AddOpenBehavior(typeof(List<>))));
        Assert.Throws<InvalidOperationException>(() => TestHost.Create(cfg => cfg.AddOpenBehavior(typeof(CachedEcho))));
    }
}
