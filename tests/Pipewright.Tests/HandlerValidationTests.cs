using System.Runtime.CompilerServices;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Pipewright;

namespace Pipewright.Tests;

public class HandlerValidationTests
{
    /// <summary>Every request has a handler.</summary>
    public static class Complete
    {
        public record Get : IRequest<string>;

        public record Delete : IRequest;

        public record List : IStreamRequest<int>;

        public record Find<T> : IRequest<T>;

        public record FindText : Find<string>;

        public class Handler : IRequestHandler<Get, string>, IRequestHandler<Delete>, IStreamRequestHandler<List, int>, IRequestHandler<FindText, string>
        {
            public Task<string> Handle(Get request, CancellationToken cancellationToken) => Task.FromResult("");

            public Task Handle(Delete request, CancellationToken cancellationToken) => Task.CompletedTask;

            public Task<string> Handle(FindText request, CancellationToken cancellationToken) => Task.FromResult("");

            public async IAsyncEnumerable<int> Handle(List request, [EnumeratorCancellation] CancellationToken cancellationToken)
            {
                await Task.Yield();
                yield return 1;
            }
        }
    }

    /// <summary>No request has a handler.</summary>
    public static class Incomplete
    {
        public record Cancel : IRequest<bool>;

        public record Export : IStreamRequest<int>;

        public readonly record struct Archive : IRequest;

        public abstract record Base : IRequest<bool>;

        public record Open<T> : IRequest<T>;
    }

    /// <summary>The handler is open generic, but its request is not.</summary>
    public static class Generic
    {
        public record Rename : IRequest<string>;

        public class Handler<TRequest> : IRequestHandler<TRequest, string>
            where TRequest : Rename
        {
            public Task<string> Handle(TRequest request, CancellationToken cancellationToken) => Task.FromResult("");
        }
    }

    /// <summary>Only the request that is not marked itself needs a handler.</summary>
    public static class Marked
    {
        [AllowMissingHandler]
        public record Invoice : IRequest<string>;

        [AllowMissingHandler]
        public readonly record struct Archive : IRequest;

        public record DetailedInvoice : Invoice;
    }

    public class InvoiceHandler : IRequestHandler<Marked.Invoice, string>
    {
        public Task<string> Handle(Marked.Invoice request, CancellationToken cancellationToken) => Task.FromResult("invoice");
    }

    public class CancelHandler : IRequestHandler<Incomplete.Cancel, bool>
    {
        public Task<bool> Handle(Incomplete.Cancel request, CancellationToken cancellationToken) => Task.FromResult(true);
    }

    /// <summary>Stands in for the web server.</summary>
    private sealed class Server(Journal journal) : IHostedService
    {
        public Task StartAsync(CancellationToken cancellationToken)
        {
            journal.Add("server started");
            return Task.CompletedTask;
        }

        public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;
    }

    private static async Task<List<string>> Start(Action<IServiceCollection> configure)
    {
        var journal = new Journal();
        var builder = Host.CreateEmptyApplicationBuilder(null);
        builder.Services.AddSingleton(journal).AddHostedService<Server>();
        configure(builder.Services);
        using var host = builder.Build();

        try
        {
            await host.StartAsync();
            await host.StopAsync();
        }
        catch (PipewrightValidationException)
        {
            Assert.Empty(journal.Entries);
            throw;
        }

        return journal.Entries;
    }

    private static Action<PipewrightServiceConfiguration> Scan(Type container, bool validate = true) => cfg =>
    {
        cfg.RegisterServicesFromAssemblyContaining<Journal>();
        cfg.TypeEvaluator = type => type.DeclaringType == container;
        cfg.ValidateHandlers = validate;
    };

    [Fact]
    public async Task Starts_when_every_request_has_a_handler()
    {
        Assert.Equal(["server started"], await Start(services => services.AddPipewright(Scan(typeof(Complete)))));
    }

    [Fact]
    public async Task Is_off_by_default()
    {
        Assert.False(new PipewrightServiceConfiguration().ValidateHandlers);
        Assert.Equal(["server started"], await Start(services => services.AddPipewright(Scan(typeof(Incomplete), validate: false))));
    }

    [Fact]
    public async Task Lists_every_missing_handler_before_the_server_starts()
    {
        var exception = await Assert.ThrowsAsync<PipewrightValidationException>(
            () => Start(services => services.AddPipewright(Scan(typeof(Incomplete)))));

        Assert.Equal([typeof(Incomplete.Archive), typeof(Incomplete.Cancel), typeof(Incomplete.Export)], exception.RequestTypes);
        Assert.Equal(
            string.Join(
                Environment.NewLine,
                "3 requests have no handler:",
                "  - Pipewright.Tests.HandlerValidationTests+Incomplete+Archive (expected IRequestHandler<Archive>)",
                "  - Pipewright.Tests.HandlerValidationTests+Incomplete+Cancel (expected IRequestHandler<Cancel, Boolean>)",
                "  - Pipewright.Tests.HandlerValidationTests+Incomplete+Export (expected IStreamRequestHandler<Export, Int32>)",
                "Add the missing handlers, or mark the requests handled elsewhere with [AllowMissingHandler]."),
            exception.Message);
    }

    [Fact]
    public async Task Accepts_handlers_registered_after_the_scan()
    {
        var exception = await Assert.ThrowsAsync<PipewrightValidationException>(() => Start(services => services
            .AddPipewright(Scan(typeof(Incomplete)))
            .AddTransient<IRequestHandler<Incomplete.Cancel, bool>, CancelHandler>()));

        Assert.DoesNotContain(typeof(Incomplete.Cancel), exception.RequestTypes);
    }

    [Fact]
    public async Task Checks_the_requests_of_every_registration()
    {
        var exception = await Assert.ThrowsAsync<PipewrightValidationException>(() => Start(services => services
            .AddPipewright(Scan(typeof(Incomplete)))
            .AddPipewright(Scan(typeof(Complete)))));

        Assert.Equal(3, exception.RequestTypes.Count);
    }

    [Fact]
    public async Task Skips_requests_rejected_by_the_type_evaluator()
    {
        await Start(services => services.AddPipewright(cfg =>
        {
            cfg.RegisterServicesFromAssemblyContaining<Journal>();
            cfg.TypeEvaluator = type => type.DeclaringType == typeof(Incomplete) && !type.IsAssignableTo(typeof(IBaseRequest)) && type != typeof(Incomplete.Export);
            cfg.ValidateHandlers = true;
        }));
    }

    [Fact]
    public async Task Skips_marked_requests_but_not_the_ones_derived_from_them()
    {
        var exception = await Assert.ThrowsAsync<PipewrightValidationException>(
            () => Start(services => services.AddPipewright(Scan(typeof(Marked)))));

        Assert.Equal([typeof(Marked.DetailedInvoice)], exception.RequestTypes);
    }

    [Fact]
    public async Task Sending_a_marked_request_without_a_handler_still_fails()
    {
        using var provider = new ServiceCollection().AddPipewright(Scan(typeof(Marked))).BuildServiceProvider();

        await Assert.ThrowsAsync<InvalidOperationException>(
            () => provider.GetRequiredService<ISender>().Send(new Marked.Invoice()));
    }

    [Fact]
    public async Task Marked_requests_can_have_a_handler()
    {
        using var provider = new ServiceCollection()
            .AddPipewright(Scan(typeof(Marked)))
            .AddTransient<IRequestHandler<Marked.Invoice, string>, InvoiceHandler>()
            .BuildServiceProvider();

        Assert.Equal("invoice", await provider.GetRequiredService<ISender>().Send(new Marked.Invoice()));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Considers_generic_handlers_only_when_they_are_registered(bool registerGenericHandlers)
    {
        var start = () => Start(services => services.AddPipewright(cfg =>
        {
            Scan(typeof(Generic))(cfg);
            cfg.RegisterGenericHandlers = registerGenericHandlers;
        }));

        if (registerGenericHandlers)
        {
            await start();
        }
        else
        {
            var exception = await Assert.ThrowsAsync<PipewrightValidationException>(start);
            Assert.StartsWith("1 request has no handler:", exception.Message);
        }
    }
}
