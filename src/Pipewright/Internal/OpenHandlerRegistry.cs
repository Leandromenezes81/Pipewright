using System.Collections.Concurrent;

namespace Pipewright.Internal;

/// <summary>An open generic request handler, such as <c>GetByIdHandler&lt;T&gt;</c>.</summary>
internal sealed record OpenHandler(Type Type);

/// <summary>
/// Closes open generic request handlers on demand. The container cannot do it, because the handler's type arguments
/// are nested in the request type: <c>GetByIdHandler&lt;T&gt; : IRequestHandler&lt;GetById&lt;T&gt;, T&gt;</c>.
/// </summary>
internal sealed class OpenHandlerRegistry(IEnumerable<OpenHandler> openHandlers)
{
    private readonly OpenHandler[] _openHandlers = openHandlers.ToArray();
    private readonly ConcurrentDictionary<Type, Type?> _closedTypes = new();

    public Type? FindClosedType(Type handlerInterface) =>
        _closedTypes.GetOrAdd(handlerInterface, Close);

    private Type? Close(Type handlerInterface) =>
        _openHandlers
            .SelectMany(
                handler => handler.Type.GetInterfaces(),
                (handler, openInterface) => TryClose(handler.Type, openInterface, handlerInterface))
            .FirstOrDefault(closedType => closedType is not null);

    private static Type? TryClose(Type openHandler, Type openInterface, Type handlerInterface)
    {
        var arguments = new Dictionary<Type, Type>();
        var parameters = openHandler.GetGenericArguments();

        if (!Matches(openInterface, handlerInterface, arguments) || arguments.Count != parameters.Length)
        {
            return null;
        }

        try
        {
            return openHandler.MakeGenericType(Array.ConvertAll(parameters, parameter => arguments[parameter]));
        }
        catch (ArgumentException)
        {
            // The type arguments do not satisfy the handler's constraints.
            return null;
        }
    }

    /// <summary>Compares two types, collecting the type arguments that make <paramref name="pattern"/> equal to <paramref name="actual"/>.</summary>
    private static bool Matches(Type pattern, Type actual, Dictionary<Type, Type> arguments)
    {
        if (pattern.IsGenericParameter)
        {
            return arguments.TryGetValue(pattern, out var bound)
                ? bound == actual
                : arguments.TryAdd(pattern, actual);
        }

        if (!pattern.ContainsGenericParameters)
        {
            return pattern == actual;
        }

        if (pattern.IsArray)
        {
            return actual.IsArray
                && pattern.GetArrayRank() == actual.GetArrayRank()
                && Matches(pattern.GetElementType()!, actual.GetElementType()!, arguments);
        }

        return actual.IsGenericType
            && pattern.GetGenericTypeDefinition() == actual.GetGenericTypeDefinition()
            && pattern.GetGenericArguments()
                .Zip(actual.GetGenericArguments())
                .All(pair => Matches(pair.First, pair.Second, arguments));
    }
}
