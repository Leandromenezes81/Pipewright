namespace Pipewright;

/// <summary>Stands in for <see langword="void"/> where a response type is required.</summary>
public readonly record struct Unit : IComparable<Unit>, IComparable
{
    /// <summary>The only value of this type.</summary>
    public static Unit Value => default;

    /// <summary>A completed task holding <see cref="Value"/>.</summary>
    public static Task<Unit> Task { get; } = System.Threading.Tasks.Task.FromResult(Value);

    /// <inheritdoc />
    public int CompareTo(Unit other) => 0;

    int IComparable.CompareTo(object? obj) => 0;

    /// <inheritdoc />
    public override string ToString() => "()";
}
