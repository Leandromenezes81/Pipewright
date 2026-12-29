using System.Collections.Concurrent;
using System.Runtime.CompilerServices;
using Microsoft.Extensions.DependencyInjection;

namespace Pipewright.Internal;

/// <summary>Bridges a stream request known only by its run-time type to its strongly typed handler and behaviors.</summary>
internal abstract class StreamInvoker
{
    private static readonly ConcurrentDictionary<(Type Request, Type Response), StreamInvoker> Typed = new();
    private static readonly ConcurrentDictionary<Type, StreamInvoker> Untyped = new();

    public abstract IAsyncEnumerable<object?> InvokeUntyped(object request, IServiceProvider services, CancellationToken cancellationToken);

    public static StreamInvoker<TResponse> For<TResponse>(Type requestType) =>
        (StreamInvoker<TResponse>)ForResponse(requestType, typeof(TResponse));

    public static StreamInvoker ForUntyped(Type requestType) =>
        Untyped.GetOrAdd(requestType, static type =>
        {
            var requestInterface = Array.Find(
                type.GetInterfaces(),
                i => i.IsGenericType && i.GetGenericTypeDefinition() == typeof(IStreamRequest<>))
                ?? throw new ArgumentException($"{type} does not implement {nameof(IStreamRequest<object>)}<TResponse>.", "request");

            return ForResponse(type, requestInterface.GetGenericArguments()[0]);
        });

    private static StreamInvoker ForResponse(Type requestType, Type responseType) =>
        Typed.GetOrAdd(
            (requestType, responseType),
            static key => (StreamInvoker)Activator.CreateInstance(
                typeof(StreamInvoker<,>).MakeGenericType(key.Request, key.Response))!);
}

internal abstract class StreamInvoker<TResponse> : StreamInvoker
{
    public abstract IAsyncEnumerable<TResponse> Invoke(object request, IServiceProvider services, CancellationToken cancellationToken);

    public sealed override async IAsyncEnumerable<object?> InvokeUntyped(
        object request,
        IServiceProvider services,
        [EnumeratorCancellation] CancellationToken cancellationToken)
    {
        await foreach (var item in Invoke(request, services, cancellationToken).ConfigureAwait(false))
        {
            yield return item;
        }
    }
}

internal sealed class StreamInvoker<TRequest, TResponse> : StreamInvoker<TResponse>
    where TRequest : IStreamRequest<TResponse>
{
    // An iterator, so nothing is resolved or invoked until the stream is enumerated.
    public override async IAsyncEnumerable<TResponse> Invoke(
        object request,
        IServiceProvider services,
        [EnumeratorCancellation] CancellationToken cancellationToken)
    {
        var typedRequest = (TRequest)request;
        StreamHandlerDelegate<TResponse> next = () =>
            HandlerResolver.Resolve<IStreamRequestHandler<TRequest, TResponse>>(services).Handle(typedRequest, cancellationToken);

        foreach (var behavior in services.GetServices<IStreamPipelineBehavior<TRequest, TResponse>>().Reverse())
        {
            var inner = next;
            next = () => behavior.Handle(typedRequest, inner, cancellationToken);
        }

        await foreach (var item in next().WithCancellation(cancellationToken).ConfigureAwait(false))
        {
            yield return item;
        }
    }
}
