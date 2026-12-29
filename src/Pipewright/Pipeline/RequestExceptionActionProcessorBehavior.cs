using System.Collections.Concurrent;
using Microsoft.Extensions.DependencyInjection;
using Pipewright.Internal;

namespace Pipewright.Pipeline;

/// <summary>Runs every <see cref="IRequestExceptionAction{TRequest, TException}"/> for an exception, then rethrows it.</summary>
/// <typeparam name="TRequest">The request type.</typeparam>
/// <typeparam name="TResponse">The response type.</typeparam>
/// <param name="serviceProvider">Resolves the exception actions.</param>
public class RequestExceptionActionProcessorBehavior<TRequest, TResponse>(IServiceProvider serviceProvider)
    : IPipelineBehavior<TRequest, TResponse>
    where TRequest : notnull
{
    private static readonly ConcurrentDictionary<Type, ActionSource> Sources = new();

    /// <inheritdoc />
    public async Task<TResponse> Handle(TRequest request, RequestHandlerDelegate<TResponse> next, CancellationToken cancellationToken)
    {
        try
        {
            return await next(cancellationToken).ConfigureAwait(false);
        }
        catch (Exception exception)
        {
            var steps = ExceptionSteps.For(
                exception,
                typeof(TRequest),
                type => Sources.GetOrAdd(type, CreateSource).GetSteps(serviceProvider));

            foreach (var step in steps)
            {
                await step(request, exception, cancellationToken).ConfigureAwait(false);
            }

            throw;
        }
    }

    private static ActionSource CreateSource(Type exceptionType) =>
        (ActionSource)Activator.CreateInstance(
            typeof(ActionSource<>).MakeGenericType(typeof(TRequest), typeof(TResponse), exceptionType))!;

    private delegate Task Step(TRequest request, Exception exception, CancellationToken cancellationToken);

    private abstract class ActionSource
    {
        public abstract IEnumerable<(object Handler, Step Step)> GetSteps(IServiceProvider services);
    }

    private sealed class ActionSource<TException> : ActionSource
        where TException : Exception
    {
        public override IEnumerable<(object Handler, Step Step)> GetSteps(IServiceProvider services) =>
            services.GetServices<IRequestExceptionAction<TRequest, TException>>()
                .Select(action => ((object)action, (Step)((request, exception, token) =>
                    action.Execute(request, (TException)exception, token))));
    }
}
