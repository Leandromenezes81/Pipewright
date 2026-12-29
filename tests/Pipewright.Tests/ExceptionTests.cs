using Microsoft.Extensions.DependencyInjection;
using Pipewright;
using Pipewright.Pipeline;

namespace Pipewright.Tests
{
    public class ExceptionTests
    {
        public interface IGuarded;

        /// <summary>Its handler throws <paramref name="Error"/>.</summary>
        public record Fragile(Exception Error) : IRequest<string?>;

        public record FragileCommand(Exception Error) : IRequest;

        public record Observed(Exception Error) : IRequest<string>;

        public record Guarded(Exception Error) : IRequest<string>, IGuarded;

        public record Overridden(Exception Error) : IRequest<string>;

        public record Nullable(Exception Error) : IRequest<string?>;

        public record Nearby(Exception Error) : IRequest<string>;

        public class Throwing :
            IRequestHandler<Fragile, string?>,
            IRequestHandler<FragileCommand>,
            IRequestHandler<Observed, string>,
            IRequestHandler<Guarded, string>,
            IRequestHandler<Overridden, string>,
            IRequestHandler<Nullable, string?>,
            IRequestHandler<Nearby, string>
        {
            public Task<string?> Handle(Fragile request, CancellationToken cancellationToken) => throw request.Error;

            public Task Handle(FragileCommand request, CancellationToken cancellationToken) => throw request.Error;

            public Task<string> Handle(Observed request, CancellationToken cancellationToken) => throw request.Error;

            public Task<string> Handle(Guarded request, CancellationToken cancellationToken) => throw request.Error;

            public Task<string> Handle(Overridden request, CancellationToken cancellationToken) => throw request.Error;

            public Task<string?> Handle(Nullable request, CancellationToken cancellationToken) => throw request.Error;

            public Task<string> Handle(Nearby request, CancellationToken cancellationToken) => throw request.Error;
        }

        // Declared before the more specific handlers on purpose: declaration order must not matter.
        public class OnAny(Journal journal) : IRequestExceptionHandler<Fragile, string?, Exception>
        {
            public Task Handle(Fragile request, Exception exception, RequestExceptionHandlerState<string?> state, CancellationToken cancellationToken)
            {
                journal.Add("any");
                if (exception is not TimeoutException)
                {
                    state.SetHandled("any");
                }

                return Task.CompletedTask;
            }
        }

        public class OnArgument(Journal journal) : IRequestExceptionHandler<Fragile, string?, ArgumentException>
        {
            public Task Handle(Fragile request, ArgumentException exception, RequestExceptionHandlerState<string?> state, CancellationToken cancellationToken)
            {
                journal.Add("argument");
                return Task.CompletedTask;
            }
        }

        public class OnArgumentNull(Journal journal) : IRequestExceptionHandler<Fragile, string?, ArgumentNullException>
        {
            public Task Handle(Fragile request, ArgumentNullException exception, RequestExceptionHandlerState<string?> state, CancellationToken cancellationToken)
            {
                journal.Add("argument null");
                return Task.CompletedTask;
            }
        }

        public class RecoverWithNull : IRequestExceptionHandler<Nullable, string?, Exception>
        {
            public Task Handle(Nullable request, Exception exception, RequestExceptionHandlerState<string?> state, CancellationToken cancellationToken)
            {
                state.SetHandled(null);
                return Task.CompletedTask;
            }
        }

        public class OnCommand(Journal journal) : IRequestExceptionHandler<FragileCommand, Unit, InvalidOperationException>
        {
            public Task Handle(FragileCommand request, InvalidOperationException exception, RequestExceptionHandlerState<Unit> state, CancellationToken cancellationToken)
            {
                journal.Add("command");
                state.SetHandled(Unit.Value);
                return Task.CompletedTask;
            }
        }

        public class ObserveAny(Journal journal) : IRequestExceptionAction<Observed, Exception>
        {
            public Task Execute(Observed request, Exception exception, CancellationToken cancellationToken)
            {
                journal.Add("action any");
                return Task.CompletedTask;
            }
        }

        public class ObserveArgument(Journal journal) : IRequestExceptionAction<Observed, ArgumentException>
        {
            public Task Execute(Observed request, ArgumentException exception, CancellationToken cancellationToken)
            {
                journal.Add("action argument");
                return Task.CompletedTask;
            }
        }

        public class RecoverObserved : IRequestExceptionHandler<Observed, string, TimeoutException>
        {
            public Task Handle(Observed request, TimeoutException exception, RequestExceptionHandlerState<string> state, CancellationToken cancellationToken)
            {
                state.SetHandled("recovered");
                return Task.CompletedTask;
            }
        }

        public class Guard<TRequest, TResponse, TException>(Journal journal) : IRequestExceptionHandler<TRequest, TResponse, TException>
            where TRequest : IGuarded
            where TException : Exception
        {
            public Task Handle(TRequest request, TException exception, RequestExceptionHandlerState<TResponse> state, CancellationToken cancellationToken)
            {
                journal.Add($"guard {typeof(TException).Name}");
                return Task.CompletedTask;
            }
        }

        public class BaseRecovery(Journal journal) : IRequestExceptionHandler<Overridden, string, Exception>
        {
            public virtual Task Handle(Overridden request, Exception exception, RequestExceptionHandlerState<string> state, CancellationToken cancellationToken)
            {
                journal.Add("base");
                return Task.CompletedTask;
            }
        }

        public class DerivedRecovery(Journal journal) : BaseRecovery(journal)
        {
            private readonly Journal _journal = journal;

            public override Task Handle(Overridden request, Exception exception, RequestExceptionHandlerState<string> state, CancellationToken cancellationToken)
            {
                _journal.Add("derived");
                return Task.CompletedTask;
            }
        }

        [Fact]
        public async Task Returns_the_response_of_the_handler_that_recovers()
        {
            var (mediator, _) = TestHost.Create();

            Assert.Equal("any", await mediator.Send(new Fragile(new InvalidOperationException())));
        }

        [Fact]
        public async Task Tries_handlers_from_the_most_to_the_least_specific_exception()
        {
            var (mediator, journal) = TestHost.Create();

            await mediator.Send(new Fragile(new ArgumentNullException()));

            Assert.Equal(["argument null", "argument", "any"], journal.Entries);
        }

        [Fact]
        public async Task Rethrows_the_original_exception_when_no_handler_recovers()
        {
            var (mediator, journal) = TestHost.Create();
            var error = new TimeoutException();

            Assert.Same(error, await Assert.ThrowsAsync<TimeoutException>(() => mediator.Send(new Fragile(error))));
            Assert.Equal(["any"], journal.Entries);
        }

        [Fact]
        public async Task Accepts_null_as_the_recovered_response()
        {
            var (mediator, _) = TestHost.Create();

            Assert.Null(await mediator.Send(new Nullable(new FormatException())));
        }

        [Fact]
        public async Task Recovers_requests_without_response()
        {
            var (mediator, journal) = TestHost.Create();

            await mediator.Send(new FragileCommand(new InvalidOperationException()));

            Assert.Equal(["command"], journal.Entries);
        }

        [Fact]
        public async Task Handles_exceptions_thrown_by_behaviors()
        {
            var (mediator, journal) = TestHost.Create(cfg => cfg.AddBehavior<FailingBehavior>());

            Assert.Equal("any", await mediator.Send(new Fragile(new ArgumentNullException())));
            Assert.Equal(["any"], journal.Entries);
        }

        public class FailingBehavior : IPipelineBehavior<Fragile, string?>
        {
            public Task<string?> Handle(Fragile request, RequestHandlerDelegate<string?> next, CancellationToken cancellationToken) =>
                throw new InvalidOperationException();
        }

        [Fact]
        public async Task Runs_actions_from_the_most_specific_and_rethrows()
        {
            var (mediator, journal) = TestHost.Create();
            var error = new ArgumentNullException();

            Assert.Same(error, await Assert.ThrowsAsync<ArgumentNullException>(() => mediator.Send(new Observed(error))));
            Assert.Equal(["action argument", "action any"], journal.Entries);
        }

        [Fact]
        public async Task Skips_actions_for_handled_exceptions_by_default()
        {
            var (mediator, journal) = TestHost.Create();

            Assert.Equal("recovered", await mediator.Send(new Observed(new TimeoutException())));
            Assert.Empty(journal.Entries);
        }

        [Fact]
        public async Task Runs_actions_for_handled_exceptions_when_asked()
        {
            var (mediator, journal) = TestHost.Create(cfg =>
                cfg.RequestExceptionActionProcessorStrategy = RequestExceptionActionProcessorStrategy.ApplyForAllExceptions);

            Assert.Equal("recovered", await mediator.Send(new Observed(new TimeoutException())));
            Assert.Equal(["action any"], journal.Entries);
        }

        [Fact]
        public async Task Runs_open_generic_exception_handlers()
        {
            var (mediator, journal) = TestHost.Create();

            await Assert.ThrowsAsync<ArgumentException>(() => mediator.Send(new Guarded(new ArgumentException())));

            Assert.Equal(["guard ArgumentException", "guard SystemException", "guard Exception"], journal.Entries);
        }

        [Fact]
        public async Task Skips_a_handler_overridden_by_a_derived_one()
        {
            var (mediator, journal) = TestHost.Create();

            await Assert.ThrowsAsync<TimeoutException>(() => mediator.Send(new Overridden(new TimeoutException())));

            Assert.Equal(["derived"], journal.Entries);
        }

        [Fact]
        public async Task Prefers_handlers_whose_namespace_is_closest_to_the_request()
        {
            var (mediator, journal) = TestHost.Create();

            await Assert.ThrowsAsync<TimeoutException>(() => mediator.Send(new Nearby(new TimeoutException())));

            Assert.Equal(["same namespace", "child namespace", "parent namespace", "sibling namespace", "other namespace"], journal.Entries);
        }

        public abstract class NearbyHandler(Journal journal, string name) : IRequestExceptionHandler<Nearby, string, Exception>
        {
            public Task Handle(Nearby request, Exception exception, RequestExceptionHandlerState<string> state, CancellationToken cancellationToken)
            {
                journal.Add(name);
                return Task.CompletedTask;
            }
        }
    }
}

namespace Another.Place
{
    public class OtherNamespace(Pipewright.Tests.Journal journal) : Pipewright.Tests.ExceptionTests.NearbyHandler(journal, "other namespace");
}

namespace Pipewright.Sibling
{
    public class SiblingNamespace(Tests.Journal journal) : Tests.ExceptionTests.NearbyHandler(journal, "sibling namespace");
}

namespace Pipewright
{
    public class ParentNamespace(Tests.Journal journal) : Tests.ExceptionTests.NearbyHandler(journal, "parent namespace");
}

namespace Pipewright.Tests.Child
{
    public class ChildNamespace(Journal journal) : ExceptionTests.NearbyHandler(journal, "child namespace");
}

namespace Pipewright.Tests
{
    public class SameNamespace(Journal journal) : ExceptionTests.NearbyHandler(journal, "same namespace");
}
