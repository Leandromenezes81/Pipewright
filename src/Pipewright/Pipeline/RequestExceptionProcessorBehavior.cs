using System.Collections.Concurrent;
using Microsoft.Extensions.DependencyInjection;
using Pipewright.Internal;

namespace Pipewright.Pipeline;

/// <summary>Gives every <see cref="IRequestExceptionHandler{TRequest, TResponse, TException}"/> a chance to recover from an exception.</summary>
/// <typeparam name="TRequest">The request type.</typeparam>
/// <typeparam name="TResponse">The response type.</typeparam>
/// <param name="serviceProvider">Resolves the exception handlers.</param>
public class RequestExceptionProcessorBehavior<TRequest, TResponse>(IServiceProvider serviceProvider)
    : IPipelineBehavior<TRequest, TResponse>
    where TRequest : notnull
{
    private static readonly ConcurrentDictionary<Type, HandlerSource> Sources = new();

    /// <inheritdoc />
    public async Task<TResponse> Handle(TRequest request, RequestHandlerDelegate<TResponse> next, CancellationToken cancellationToken)
    {
        try
        {
            return await next(cancellationToken).ConfigureAwait(false);
        }
        catch (Exception exception)
        {
            var state = new RequestExceptionHandlerState<TResponse>();
            var steps = ExceptionSteps.For(
                exception,
                typeof(TRequest),
                type => Sources.GetOrAdd(type, CreateSource).GetSteps(serviceProvider));

            foreach (var step in steps)
            {
                await step(request, exception, state, cancellationToken).ConfigureAwait(false);

                if (state.Handled)
                {
                    return state.Response!;
                }
            }

            throw;
        }
    }

    private static HandlerSource CreateSource(Type exceptionType) =>
        (HandlerSource)Activator.CreateInstance(
            typeof(HandlerSource<>).MakeGenericType(typeof(TRequest), typeof(TResponse), exceptionType))!;

    private delegate Task Step(
        TRequest request,
        Exception exception,
        RequestExceptionHandlerState<TResponse> state,
        CancellationToken cancellationToken);

    private abstract class HandlerSource
    {
        public abstract IEnumerable<(object Handler, Step Step)> GetSteps(IServiceProvider services);
    }

    private sealed class HandlerSource<TException> : HandlerSource
        where TException : Exception
    {
        public override IEnumerable<(object Handler, Step Step)> GetSteps(IServiceProvider services) =>
            services.GetServices<IRequestExceptionHandler<TRequest, TResponse, TException>>()
                .Select(handler => ((object)handler, (Step)((request, exception, state, token) =>
                    handler.Handle(request, (TException)exception, state, token))));
    }
}
