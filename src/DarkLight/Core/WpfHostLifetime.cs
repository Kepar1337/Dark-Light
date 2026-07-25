using Microsoft.Extensions.Hosting;

namespace DarkLight.Core;

/// <summary>
/// Replaces the default <c>ConsoleLifetime</c>: a WPF application owns its own message loop and has no
/// console, so Ctrl+C hooks and "press Ctrl+C to shut down" log lines are noise. Shutdown is driven by
/// <see cref="System.Windows.Application.Shutdown()"/> instead.
/// </summary>
internal sealed class WpfHostLifetime : IHostLifetime
{
    public Task WaitForStartAsync(CancellationToken cancellationToken) => Task.CompletedTask;

    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;
}
