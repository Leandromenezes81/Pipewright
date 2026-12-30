![Pipewright logo](https://raw.githubusercontent.com/Leandromenezes81/Pipewright/master/assets/icon.png)

# Pipewright

Free and open source request pipelines for .NET, based on the mediator pattern: your endpoints send a request, and Pipewright
takes it through the pipeline to its handler.

- Requests with one handler, with or without a response
- Notifications with any number of handlers
- Streams with `IAsyncEnumerable<T>`
- Pipeline behaviors for logging, validation, transactions and other cross-cutting concerns
- Pre- and post-processors, exception handlers and exception actions
- MIT licensed

Requires .NET 8 or later.

## Install

```shell
dotnet add package Pipewright --prerelease
```

## Quick start

```csharp
using Pipewright;

var builder = WebApplication.CreateBuilder(args);
builder.Services.AddPipewright(cfg => cfg.RegisterServicesFromAssemblyContaining<Program>());

var app = builder.Build();
app.MapPost("/orders", (CreateOrder command, ISender sender, CancellationToken cancellationToken) =>
    sender.Send(command, cancellationToken));
app.Run();

public record CreateOrder(string Product) : IRequest<OrderCreated>;

public record OrderCreated(Guid Id, string Product);

public class CreateOrderHandler : IRequestHandler<CreateOrder, OrderCreated>
{
    public Task<OrderCreated> Handle(CreateOrder request, CancellationToken cancellationToken) =>
        Task.FromResult(new OrderCreated(Guid.NewGuid(), request.Product));
}
```

## Pipeline behaviors

Behaviors run in registration order, the first one outermost.

```csharp
public class LoggingBehavior<TRequest, TResponse>(ILogger<LoggingBehavior<TRequest, TResponse>> logger)
    : IPipelineBehavior<TRequest, TResponse>
    where TRequest : notnull
{
    public async Task<TResponse> Handle(
        TRequest request, RequestHandlerDelegate<TResponse> next, CancellationToken cancellationToken)
    {
        logger.LogInformation("Handling {Request}", typeof(TRequest).Name);
        return await next(cancellationToken);
    }
}
```

```csharp
builder.Services.AddPipewright(cfg => cfg
    .RegisterServicesFromAssemblyContaining<Program>()
    .AddOpenBehavior(typeof(LoggingBehavior<,>)));
```

## Notifications

```csharp
public record OrderPlaced(Guid Id) : INotification;

public class SendConfirmation : INotificationHandler<OrderPlaced>
{
    public Task Handle(OrderPlaced notification, CancellationToken cancellationToken) => Task.CompletedTask;
}

await publisher.Publish(new OrderPlaced(id), cancellationToken);
```

Handlers run one at a time by default, and the first exception stops the rest. To start them all and await them together,
set `cfg.NotificationPublisher = new TaskWhenAllPublisher()`.

## Streams

```csharp
public record ListOrders : IStreamRequest<OrderCreated>;

public class ListOrdersHandler : IStreamRequestHandler<ListOrders, OrderCreated>
{
    public async IAsyncEnumerable<OrderCreated> Handle(
        ListOrders request, [EnumeratorCancellation] CancellationToken cancellationToken)
    {
        await Task.Yield();
        yield return new OrderCreated(Guid.NewGuid(), "book");
    }
}

app.MapGet("/orders", (ISender sender, CancellationToken cancellationToken) =>
    sender.CreateStream(new ListOrders(), cancellationToken));
```

Add stream behaviors with `AddStreamBehavior` and `AddOpenStreamBehavior`.

## Processors and exceptions

These types are in the `Pipewright.Pipeline` namespace.

| Type | Runs | Registration |
|---|---|---|
| `IRequestPreProcessor<TRequest>` | Before the behaviors and the handler | `AddRequestPreProcessor`, `AddOpenRequestPreProcessor` |
| `IRequestPostProcessor<TRequest, TResponse>` | After the handler succeeds | `AddRequestPostProcessor`, `AddOpenRequestPostProcessor` |
| `IRequestExceptionHandler<TRequest, TResponse, TException>` | On an exception, and can recover from it | Assembly scanning |
| `IRequestExceptionAction<TRequest, TException>` | On an unhandled exception, which is then rethrown | Assembly scanning |

```csharp
public class OutOfStockHandler : IRequestExceptionHandler<CreateOrder, OrderCreated, OutOfStockException>
{
    public Task Handle(
        CreateOrder request,
        OutOfStockException exception,
        RequestExceptionHandlerState<OrderCreated> state,
        CancellationToken cancellationToken)
    {
        state.SetHandled(new OrderCreated(Guid.Empty, request.Product));
        return Task.CompletedTask;
    }
}
```

To register the processors found in the scanned assemblies, set `cfg.AutoRegisterRequestProcessors = true`.

## Generic request handlers

Handlers such as `GetByIdHandler<T> : IRequestHandler<GetById<T>, T>` are used when `cfg.RegisterGenericHandlers = true`.
Send their requests through `ISender`: these handlers cannot be resolved directly from the container.

## Checking for missing handlers

By default, a request without a handler only fails when it is sent. Set `ValidateHandlers` to find out when the application
starts instead:

```csharp
builder.Services.AddPipewright(cfg =>
{
    cfg.RegisterServicesFromAssemblyContaining<Program>();
    cfg.ValidateHandlers = true;
});
```

The application does not start, and the exception lists every request without a handler:

```text
Pipewright.PipewrightValidationException: 1 request has no handler:
  - CancelOrder (expected IRequestHandler<CancelOrder, Boolean>)
Add the missing handlers, or mark the requests handled elsewhere with [AllowMissingHandler].
```

Some requests have no handler on purpose, such as contracts shared with the application that handles them. Mark them with
`[AllowMissingHandler]`:

```csharp
[AllowMissingHandler]
public record GenerateInvoice(Guid OrderId) : IRequest;
```

The attribute only affects this check: sending the request without a handler still fails. It applies to every application that
uses the request, including the one that should handle it. To skip a request in a single application, use `cfg.TypeEvaluator`.

The check covers the requests in the scanned assemblies, except open generic ones, such as `GetById<T>`. It runs when a .NET
host starts, as in ASP.NET Core applications and worker services.

## License

[MIT](https://opensource.org/license/mit)
