using System.Collections.Concurrent;
using Microsoft.Extensions.DependencyInjection;

namespace Pipewright.Internal;

/// <summary>
/// Bridges a request known only by its run-time type to its strongly typed handler and behaviors.
/// Invokers are stateless and cached, so reflection runs once per request type.
/// </summary>
internal abstract class RequestInvoker
{
    private static readonly ConcurrentDictionary<(Type Request, Type Response), RequestInvoker> WithResponse = new();
    private static readonly ConcurrentDictionary<Type, RequestInvoker> WithoutResponse = new();
    private static readonly ConcurrentDictionary<Type, RequestInvoker> Untyped = new();

    public abstract Task<object?> InvokeUntyped(object request, IServiceProvider services, CancellationToken cancellationToken);

    public static RequestInvoker<TResponse> For<TResponse>(Type requestType) =>
        (RequestInvoker<TResponse>)ForResponse(requestType, typeof(TResponse));

    public static RequestInvoker<Unit> ForVoid(Type requestType) =>
        (RequestInvoker<Unit>)WithoutResponse.GetOrAdd(
            requestType,
            static type => Create(typeof(VoidRequestInvoker<>).MakeGenericType(type)));

    public static RequestInvoker ForUntyped(Type requestType) =>
        Untyped.GetOrAdd(requestType, static type =>
        {
            var requestInterface = Array.Find(
                type.GetInterfaces(),
                i => i.IsGenericType && i.GetGenericTypeDefinition() == typeof(IRequest<>));

            if (requestInterface is not null)
            {
                return ForResponse(type, requestInterface.GetGenericArguments()[0]);
            }

            return typeof(IRequest).IsAssignableFrom(type)
                ? ForVoid(type)
                : throw new ArgumentException($"{type} does not implement {nameof(IRequest)} or {nameof(IRequest)}<TResponse>.", "request");
        });

    protected static async Task<TResponse> RunPipeline<TRequest, TResponse>(
        TRequest request,
        RequestHandlerDelegate<TResponse> handler,
        IServiceProvider services,
        CancellationToken cancellationToken)
        where TRequest : notnull
    {
        var next = handler;

        foreach (var behavior in services.GetServices<IPipelineBehavior<TRequest, TResponse>>().Reverse())
        {
            var inner = next;
            next = token => behavior.Handle(request, inner, token == default ? cancellationToken : token);
        }

        return await next(cancellationToken).ConfigureAwait(false);
    }

    private static RequestInvoker ForResponse(Type requestType, Type responseType) =>
        WithResponse.GetOrAdd(
            (requestType, responseType),
            static key => Create(typeof(RequestInvoker<,>).MakeGenericType(key.Request, key.Response)));

    private static RequestInvoker Create(Type invokerType) => (RequestInvoker)Activator.CreateInstance(invokerType)!;
}

internal abstract class RequestInvoker<TResponse> : RequestInvoker
{
    public abstract Task<TResponse> Invoke(object request, IServiceProvider services, CancellationToken cancellationToken);

    public sealed override async Task<object?> InvokeUntyped(object request, IServiceProvider services, CancellationToken cancellationToken) =>
        await Invoke(request, services, cancellationToken).ConfigureAwait(false);
}

internal sealed class RequestInvoker<TRequest, TResponse> : RequestInvoker<TResponse>
    where TRequest : IRequest<TResponse>
{
    public override Task<TResponse> Invoke(object request, IServiceProvider services, CancellationToken cancellationToken)
    {
        var typedRequest = (TRequest)request;

        // The handler is resolved last, so a behavior that short-circuits never creates it.
        return RunPipeline<TRequest, TResponse>(
            typedRequest,
            token => HandlerResolver.Resolve<IRequestHandler<TRequest, TResponse>>(services)
                .Handle(typedRequest, token == default ? cancellationToken : token),
            services,
            cancellationToken);
    }
}

internal sealed class VoidRequestInvoker<TRequest> : RequestInvoker<Unit>
    where TRequest : IRequest
{
    public override Task<Unit> Invoke(object request, IServiceProvider services, CancellationToken cancellationToken)
    {
        var typedRequest = (TRequest)request;

        return RunPipeline<TRequest, Unit>(
            typedRequest,
            async token =>
            {
                await HandlerResolver.Resolve<IRequestHandler<TRequest>>(services)
                    .Handle(typedRequest, token == default ? cancellationToken : token)
                    .ConfigureAwait(false);
                return Unit.Value;
            },
            services,
            cancellationToken);
    }
}
