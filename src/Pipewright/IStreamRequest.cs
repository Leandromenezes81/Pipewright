namespace Pipewright;

/// <summary>A request answered with a stream of <typeparamref name="TResponse"/>.</summary>
/// <typeparam name="TResponse">The type of the streamed items.</typeparam>
public interface IStreamRequest<out TResponse>;
