namespace Pipewright.Internal;

/// <summary>Orders the exception handlers or actions that apply to an exception.</summary>
internal static class ExceptionSteps
{
    /// <summary>
    /// Walks from the exception's own type up to <see cref="Exception"/>. Each handler type runs once.
    /// For the same exception type, handlers located closest to the request come first.
    /// </summary>
    public static IEnumerable<TStep> For<TStep>(
        Exception exception,
        Type requestType,
        Func<Type, IEnumerable<(object Handler, TStep Step)>> getSteps)
    {
        var seen = new HashSet<Type>();

        for (var type = exception.GetType(); type != typeof(object); type = type.BaseType!)
        {
            var candidates = getSteps(type).ToArray();
            var steps = candidates
                .Where(candidate => !IsOverridden(candidate.Handler.GetType(), candidates))
                .OrderByDescending(candidate => candidate.Handler.GetType().Assembly == requestType.Assembly)
                .ThenByDescending(candidate => SharedDepth(candidate.Handler.GetType(), requestType))
                .ThenBy(candidate => Segments(candidate.Handler.GetType()).Length);

            foreach (var (handler, step) in steps)
            {
                if (seen.Add(handler.GetType()))
                {
                    yield return step;
                }
            }
        }
    }

    // Deriving from a handler replaces it.
    private static bool IsOverridden<TStep>(Type handlerType, (object Handler, TStep Step)[] candidates) =>
        Array.Exists(candidates, candidate => candidate.Handler.GetType().IsSubclassOf(handlerType));

    private static int SharedDepth(Type left, Type right) =>
        Segments(left).Zip(Segments(right)).TakeWhile(pair => pair.First == pair.Second).Count();

    private static string[] Segments(Type type) =>
        type.Namespace?.Split('.') ?? [];
}
