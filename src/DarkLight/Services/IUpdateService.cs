using DarkLight.Core;

namespace DarkLight.Services;

/// <summary>
/// The only component allowed to touch the network, and only when the user asks for it (FR-60).
/// </summary>
public interface IUpdateService
{
    /// <summary>The running version as Major.Minor.Build.</summary>
    Version CurrentVersion { get; }

    Uri ReleasesPageUrl { get; }

    /// <summary>Never throws for network or server problems; they come back as <see cref="UpdateCheckResult.Failed"/>.</summary>
    Task<UpdateCheckResult> CheckAsync(CancellationToken cancellationToken = default);

    /// <summary>Downloads, verifies and swaps the executable (FR-63).</summary>
    /// <exception cref="UpdateException">Any failure; the installed version is left untouched.</exception>
    /// <exception cref="OperationCanceledException">Cancelled by the caller; the download is deleted.</exception>
    Task InstallAsync(ReleaseInfo release, IProgress<double>? progress, CancellationToken cancellationToken = default);

    /// <summary>Starts the freshly installed executable and shuts this instance down.</summary>
    /// <exception cref="UpdateException">The new executable could not be started; the installed version is restored.</exception>
    void RestartIntoNewVersion();
}
