using Microsoft.Extensions.DependencyInjection;
using Pipewright;

namespace Pipewright.Tests;

/// <summary>Records what ran, in order.</summary>
public sealed class Journal
{
    public List<string> Entries { get; } = [];

    public void Add(string entry) => Entries.Add(entry);
}

internal static class TestHost
{
    public static (IMediator Mediator, Journal Journal) Create(Action<PipewrightServiceConfiguration>? configure = null)
    {
        var provider = new ServiceCollection()
            .AddSingleton<Journal>()
            .AddPipewright(cfg =>
            {
                cfg.RegisterServicesFromAssemblyContaining<Journal>();
                configure?.Invoke(cfg);
            })
            .BuildServiceProvider();

        return (provider.GetRequiredService<IMediator>(), provider.GetRequiredService<Journal>());
    }
}
