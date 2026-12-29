using Microsoft.Extensions.DependencyInjection;

namespace Pipewright.Entities;

/// <summary>An open generic behavior and its lifetime.</summary>
/// <param name="openBehaviorType">The behavior, such as <c>typeof(LoggingBehavior&lt;,&gt;)</c>.</param>
/// <param name="serviceLifetime">The behavior's lifetime.</param>
public class OpenBehavior(Type openBehaviorType, ServiceLifetime serviceLifetime = ServiceLifetime.Transient)
{
    /// <summary>The behavior type.</summary>
    public Type OpenBehaviorType { get; } = openBehaviorType;

    /// <summary>The behavior's lifetime.</summary>
    public ServiceLifetime ServiceLifetime { get; } = serviceLifetime;
}
