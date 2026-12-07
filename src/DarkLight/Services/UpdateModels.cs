using System.IO;
using DarkLight.Core;

namespace DarkLight.Services;

/// <summary>Why an update check or install did not succeed (FR-65).</summary>
public enum UpdateError
{
    Network,
    RateLimited,
    Unexpected,
    HashMismatch,
    FolderNotWritable,
    ReplaceFailed,
}

public sealed class UpdateException(UpdateError error, string message, Exception? inner = null)
    : Exception(message, inner)
{
    public UpdateError Error { get; } = error;
}

public abstract record UpdateCheckResult
{
    public sealed record UpToDate(Version Current) : UpdateCheckResult;

    /// <param name="Releases">Newer releases, newest first; never empty.</param>
    public sealed record Available(IReadOnlyList<ReleaseInfo> Releases) : UpdateCheckResult;

    public sealed record Failed(UpdateError Error) : UpdateCheckResult;
}

/// <summary>Where updates come from and what is being updated. Injected so tests can point elsewhere.</summary>
public sealed record UpdateOptions(Uri FeedUrl, Uri ReleasesPageUrl, string ExecutablePath, Version CurrentVersion)
{
    public static UpdateOptions Default { get; } = new(
        new Uri("https://api.github.com/repos/Kepar1337/Dark-Light/releases?per_page=20"),
        new Uri("https://github.com/Kepar1337/Dark-Light/releases"),
        Environment.ProcessPath ?? Path.Combine(AppContext.BaseDirectory, "DarkLight.exe"),
        typeof(UpdateOptions).Assembly.GetName().Version ?? new Version(0, 0, 0));
}
