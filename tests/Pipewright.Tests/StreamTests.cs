using System.Runtime.CompilerServices;
using Pipewright;

namespace Pipewright.Tests;

public class StreamTests
{
    public record Count(int To) : IStreamRequest<int>;

    public record Silent : IStreamRequest<int>;

    public record StreamToken : IStreamRequest<CancellationToken>;

    public class CountHandler(Journal journal) : IStreamRequestHandler<Count, int>
    {
        public async IAsyncEnumerable<int> Handle(Count request, [EnumeratorCancellation] CancellationToken cancellationToken)
        {
            journal.Add("handler");
            for (var i = 1; i <= request.To; i++)
            {
                cancellationToken.ThrowIfCancellationRequested();
                await Task.Yield();
                yield return i;
            }
        }
    }

    public class StreamTokenHandler : IStreamRequestHandler<StreamToken, CancellationToken>
    {
        public async IAsyncEnumerable<CancellationToken> Handle(StreamToken request, [EnumeratorCancellation] CancellationToken cancellationToken)
        {
            await Task.Yield();
            yield return cancellationToken;
        }
    }

    public class Outer<TRequest, TResponse>(Journal journal) : IStreamPipelineBehavior<TRequest, TResponse>
        where TRequest : notnull
    {
        public async IAsyncEnumerable<TResponse> Handle(
            TRequest request, StreamHandlerDelegate<TResponse> next, [EnumeratorCancellation] CancellationToken cancellationToken)
        {
            journal.Add("outer before");
            await foreach (var item in next().WithCancellation(cancellationToken))
            {
                yield return item;
            }

            journal.Add("outer after");
        }
    }

    public class Double(Journal journal) : IStreamPipelineBehavior<Count, int>
    {
        public async IAsyncEnumerable<int> Handle(
            Count request, StreamHandlerDelegate<int> next, [EnumeratorCancellation] CancellationToken cancellationToken)
        {
            journal.Add("double");
            await foreach (var item in next().WithCancellation(cancellationToken))
            {
                yield return item * 2;
            }
        }
    }

    private static async Task<List<T>> Collect<T>(IAsyncEnumerable<T> source, CancellationToken cancellationToken = default)
    {
        var items = new List<T>();
        await foreach (var item in source.WithCancellation(cancellationToken))
        {
            items.Add(item);
        }

        return items;
    }

    [Fact]
    public async Task Streams_the_items_of_the_handler()
    {
        var (mediator, _) = TestHost.Create();

        Assert.Equal([1, 2, 3], await Collect(mediator.CreateStream(new Count(3))));
    }

    [Fact]
    public async Task Streams_a_request_typed_as_object()
    {
        var (mediator, _) = TestHost.Create();

        Assert.Equal([1, 2, 3], await Collect(mediator.CreateStream((object)new Count(3))));
    }

    [Fact]
    public async Task Runs_stream_behaviors_in_registration_order()
    {
        var (mediator, journal) = TestHost.Create(cfg => cfg
            .AddOpenStreamBehavior(typeof(Outer<,>))
            .AddStreamBehavior<Double>());

        Assert.Equal([2, 4], await Collect(mediator.CreateStream(new Count(2))));
        Assert.Equal(["outer before", "double", "handler", "outer after"], journal.Entries);
    }

    [Fact]
    public async Task Starts_the_handler_only_when_enumerated()
    {
        var (mediator, journal) = TestHost.Create();
        var stream = mediator.CreateStream(new Count(1));

        Assert.Empty(journal.Entries);
        await Collect(stream);
        Assert.Equal(["handler"], journal.Entries);
    }

    [Fact]
    public async Task Passes_the_token_given_to_create_stream()
    {
        var (mediator, _) = TestHost.Create();
        using var source = new CancellationTokenSource();

        Assert.Equal([source.Token], await Collect(mediator.CreateStream(new StreamToken(), source.Token)));
    }

    [Fact]
    public async Task Passes_the_token_given_to_the_enumeration()
    {
        var (mediator, _) = TestHost.Create();
        using var source = new CancellationTokenSource();

        Assert.Equal([source.Token], await Collect(mediator.CreateStream(new StreamToken()), source.Token));
    }

    [Fact]
    public async Task Stops_when_cancelled_during_the_enumeration()
    {
        var (mediator, _) = TestHost.Create();
        using var source = new CancellationTokenSource();

        await Assert.ThrowsAsync<OperationCanceledException>(async () =>
        {
            await foreach (var _ in mediator.CreateStream((object)new Count(10), source.Token))
            {
                source.Cancel();
            }
        });
    }

    [Fact]
    public async Task Throws_when_the_stream_has_no_handler()
    {
        var (mediator, _) = TestHost.Create();

        await Assert.ThrowsAsync<InvalidOperationException>(() => Collect(mediator.CreateStream(new Silent())));
    }

    [Fact]
    public void Throws_right_away_when_the_request_is_invalid()
    {
        var (mediator, _) = TestHost.Create();

        Assert.Throws<ArgumentNullException>(() => { _ = mediator.CreateStream((Count)null!); });
        Assert.Throws<ArgumentNullException>(() => { _ = mediator.CreateStream((object)null!); });
        Assert.Throws<ArgumentException>(() => { _ = mediator.CreateStream(new object()); });
    }

    [Fact]
    public void Rejects_types_that_are_not_stream_behaviors()
    {
        Assert.Throws<InvalidOperationException>(() => TestHost.Create(cfg => cfg.AddStreamBehavior<CountHandler>()));
        Assert.Throws<InvalidOperationException>(() => TestHost.Create(cfg => cfg.AddOpenStreamBehavior(typeof(Double))));
    }
}
