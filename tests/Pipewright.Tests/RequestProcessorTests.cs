using Pipewright;
using Pipewright.Pipeline;

namespace Pipewright.Tests;

public class RequestProcessorTests
{
    public interface ITracked;

    public record Greet(string Name) : IRequest<string>, ITracked;

    public record Forget : IRequest, ITracked;

    public class GreetHandler(Journal journal) : IRequestHandler<Greet, string>
    {
        public Task<string> Handle(Greet request, CancellationToken cancellationToken)
        {
            journal.Add("handler");
            return Task.FromResult($"hello {request.Name}");
        }
    }

    public class ForgetHandler(Journal journal) : IRequestHandler<Forget>
    {
        public Task Handle(Forget request, CancellationToken cancellationToken)
        {
            journal.Add("handler");
            return Task.CompletedTask;
        }
    }

    public class BeforeGreet(Journal journal) : IRequestPreProcessor<Greet>
    {
        public Task Process(Greet request, CancellationToken cancellationToken)
        {
            journal.Add($"pre {request.Name}");
            return Task.CompletedTask;
        }
    }

    public class AfterGreet(Journal journal) : IRequestPostProcessor<Greet, string>
    {
        public Task Process(Greet request, string response, CancellationToken cancellationToken)
        {
            journal.Add($"post {response}");
            return Task.CompletedTask;
        }
    }

    public class BeforeTracked<TRequest>(Journal journal) : IRequestPreProcessor<TRequest>
        where TRequest : ITracked
    {
        public Task Process(TRequest request, CancellationToken cancellationToken)
        {
            journal.Add("open pre");
            return Task.CompletedTask;
        }
    }

    public class AfterTracked<TRequest, TResponse>(Journal journal) : IRequestPostProcessor<TRequest, TResponse>
        where TRequest : ITracked
    {
        public Task Process(TRequest request, TResponse response, CancellationToken cancellationToken)
        {
            journal.Add($"open post {response}");
            return Task.CompletedTask;
        }
    }

    [Fact]
    public async Task Runs_processors_outside_the_behaviors()
    {
        var (mediator, journal) = TestHost.Create(cfg => cfg
            .AddOpenBehavior(typeof(PipelineBehaviorTests.Outer<,>))
            .AddRequestPreProcessor<BeforeGreet>()
            .AddRequestPostProcessor<AfterGreet>());

        await mediator.Send(new Greet("ana"));

        Assert.Equal(["pre ana", "outer before", "handler", "outer after", "post hello ana"], journal.Entries);
    }

    [Fact]
    public async Task Does_not_register_processors_found_in_the_assembly_by_default()
    {
        var (mediator, journal) = TestHost.Create();

        await mediator.Send(new Greet("ana"));

        Assert.Equal(["handler"], journal.Entries);
    }

    [Fact]
    public async Task Registers_processors_found_in_the_assembly_when_asked()
    {
        var (mediator, journal) = TestHost.Create(cfg => cfg.AutoRegisterRequestProcessors = true);

        await mediator.Send(new Greet("ana"));

        Assert.Equal(["pre ana", "open pre", "handler", "post hello ana", "open post hello ana"], journal.Entries);
    }

    [Fact]
    public async Task Runs_open_processors_for_requests_without_response()
    {
        var (mediator, journal) = TestHost.Create(cfg => cfg
            .AddOpenRequestPreProcessor(typeof(BeforeTracked<>))
            .AddOpenRequestPostProcessor(typeof(AfterTracked<,>)));

        await mediator.Send(new Forget());
        await mediator.Send(new SendTests.Ping("not tracked"));

        Assert.Equal(["open pre", "handler", "open post ()"], journal.Entries);
    }

    [Fact]
    public void Rejects_types_that_are_not_processors()
    {
        Assert.Throws<InvalidOperationException>(() => TestHost.Create(cfg => cfg.AddRequestPreProcessor<AfterGreet>()));
        Assert.Throws<InvalidOperationException>(() => TestHost.Create(cfg => cfg.AddRequestPostProcessor<BeforeGreet>()));
        Assert.Throws<InvalidOperationException>(() => TestHost.Create(cfg => cfg.AddOpenRequestPreProcessor(typeof(BeforeGreet))));
        Assert.Throws<InvalidOperationException>(() => TestHost.Create(cfg => cfg.AddOpenRequestPostProcessor(typeof(BeforeTracked<>))));
    }
}
