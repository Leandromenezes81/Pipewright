using Pipewright;

namespace Pipewright.Tests;

public class SendTests
{
    public record Ping(string Text) : IRequest<string>;

    public record Delete(int Id) : IRequest;

    public record Orphan : IRequest<string>;

    public record GetToken : IRequest<CancellationToken>;

    public class PingHandler : IRequestHandler<Ping, string>
    {
        public Task<string> Handle(Ping request, CancellationToken cancellationToken) =>
            Task.FromResult(request.Text + " pong");
    }

    public class DeleteHandler(Journal journal) : IRequestHandler<Delete>
    {
        public Task Handle(Delete request, CancellationToken cancellationToken)
        {
            journal.Add($"deleted {request.Id}");
            return Task.CompletedTask;
        }
    }

    public class GetTokenHandler : IRequestHandler<GetToken, CancellationToken>
    {
        public Task<CancellationToken> Handle(GetToken request, CancellationToken cancellationToken) =>
            Task.FromResult(cancellationToken);
    }

    [Fact]
    public async Task Returns_the_handler_response()
    {
        var (mediator, _) = TestHost.Create();

        Assert.Equal("ping pong", await mediator.Send(new Ping("ping")));
    }

    [Fact]
    public async Task Runs_the_handler_of_a_request_without_response()
    {
        var (mediator, journal) = TestHost.Create();

        await mediator.Send(new Delete(7));

        Assert.Equal(["deleted 7"], journal.Entries);
    }

    [Fact]
    public async Task Dispatches_a_request_typed_as_object()
    {
        var (mediator, journal) = TestHost.Create();

        Assert.Equal("ping pong", await mediator.Send((object)new Ping("ping")));
        Assert.Equal(Unit.Value, await mediator.Send((object)new Delete(7)));
        Assert.Equal(["deleted 7"], journal.Entries);
    }

    [Fact]
    public async Task Dispatches_on_the_runtime_type_of_a_request_without_response()
    {
        var (mediator, journal) = TestHost.Create();
        IRequest request = new Delete(7);

        await mediator.Send(request);

        Assert.Equal(["deleted 7"], journal.Entries);
    }

    [Fact]
    public async Task Passes_the_cancellation_token_to_the_handler()
    {
        var (mediator, _) = TestHost.Create();
        using var source = new CancellationTokenSource();

        Assert.Equal(source.Token, await mediator.Send(new GetToken(), source.Token));
    }

    [Fact]
    public async Task Throws_when_the_request_has_no_handler()
    {
        var (mediator, _) = TestHost.Create();

        await Assert.ThrowsAsync<InvalidOperationException>(() => mediator.Send(new Orphan()));
    }

    [Fact]
    public async Task Throws_when_the_object_is_not_a_request()
    {
        var (mediator, _) = TestHost.Create();

        await Assert.ThrowsAsync<ArgumentException>(() => mediator.Send(new object()));
    }

    [Fact]
    public async Task Throws_when_the_request_is_null()
    {
        var (mediator, _) = TestHost.Create();

        await Assert.ThrowsAsync<ArgumentNullException>(() => mediator.Send((Ping)null!));
        await Assert.ThrowsAsync<ArgumentNullException>(() => mediator.Send((Delete)null!));
        await Assert.ThrowsAsync<ArgumentNullException>(() => mediator.Send((object)null!));
    }
}
