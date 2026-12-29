namespace Pipewright;

/// <summary>Common marker for every request, with or without a response.</summary>
public interface IBaseRequest;

/// <summary>A request that does not return a value.</summary>
public interface IRequest : IBaseRequest;

/// <summary>A request that returns a <typeparamref name="TResponse"/>.</summary>
/// <typeparam name="TResponse">The response type.</typeparam>
public interface IRequest<out TResponse> : IBaseRequest;
