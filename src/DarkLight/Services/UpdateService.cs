using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Windows;
using DarkLight.Core;
using Microsoft.Extensions.Logging;

namespace DarkLight.Services;

/// <summary>Checks GitHub Releases and installs a newer build in place (FR-60…FR-65).</summary>
internal sealed partial class UpdateService : IUpdateService
{
    private static readonly TimeSpan CheckTimeout = TimeSpan.FromSeconds(15);
    private static readonly TimeSpan DownloadTimeout = TimeSpan.FromMinutes(2);

    private readonly HttpClient _http;
    private readonly UpdateOptions _options;
    private readonly ILogger<UpdateService> _logger;

    public UpdateService(HttpClient http, UpdateOptions options, ILogger<UpdateService> logger)
    {
        _http = http;
        _options = options;
        _logger = logger;
    }

    public Version CurrentVersion => ReleaseFeedParser.Normalize(_options.CurrentVersion);

    public Uri ReleasesPageUrl => _options.ReleasesPageUrl;

    /// <summary>GitHub rejects API calls without a User-Agent. Timeouts are applied per call instead.</summary>
    public static HttpClient CreateHttpClient(Version version)
    {
        var client = new HttpClient { Timeout = Timeout.InfiniteTimeSpan };
        client.DefaultRequestHeaders.UserAgent.Add(
            new ProductInfoHeaderValue("DarkLight", ReleaseFeedParser.Normalize(version).ToString(3)));
        return client;
    }

    public async Task<UpdateCheckResult> CheckAsync(CancellationToken cancellationToken = default)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(CheckTimeout);

        try
        {
            using var request = new HttpRequestMessage(HttpMethod.Get, _options.FeedUrl);
            request.Headers.Accept.ParseAdd("application/vnd.github+json");

            using HttpResponseMessage response = await _http.SendAsync(request, timeout.Token).ConfigureAwait(false);

            if (response.StatusCode is HttpStatusCode.Forbidden or HttpStatusCode.TooManyRequests)
            {
                _logger.LogWarning("Update check was rate limited ({Status}).", (int)response.StatusCode);
                return new UpdateCheckResult.Failed(UpdateError.RateLimited);
            }

            if (!response.IsSuccessStatusCode)
            {
                _logger.LogWarning("Update check returned HTTP {Status}.", (int)response.StatusCode);
                return new UpdateCheckResult.Failed(UpdateError.Unexpected);
            }

            string json = await response.Content.ReadAsStringAsync(timeout.Token).ConfigureAwait(false);
            IReadOnlyList<ReleaseInfo> newer = ReleaseFeedParser.GetNewerReleases(json, _options.CurrentVersion);

            _logger.LogInformation(
                "Update check: running {Current}, {Count} newer release(s).",
                CurrentVersion,
                newer.Count);

            return newer.Count == 0
                ? new UpdateCheckResult.UpToDate(CurrentVersion)
                : new UpdateCheckResult.Available(newer);
        }
        catch (OperationCanceledException ex) when (!cancellationToken.IsCancellationRequested)
        {
            _logger.LogWarning(ex, "Update check timed out.");
            return new UpdateCheckResult.Failed(UpdateError.Network);
        }
        catch (HttpRequestException ex)
        {
            _logger.LogWarning(ex, "Update check could not reach GitHub.");
            return new UpdateCheckResult.Failed(UpdateError.Network);
        }
        catch (JsonException ex)
        {
            _logger.LogWarning(ex, "Update check received an unexpected response.");
            return new UpdateCheckResult.Failed(UpdateError.Unexpected);
        }
    }

    public async Task InstallAsync(
        ReleaseInfo release,
        IProgress<double>? progress,
        CancellationToken cancellationToken = default)
    {
        string exe = _options.ExecutablePath;
        string download = ExeReplacer.NewPath(exe);

        FileStream target;
        try
        {
            target = new FileStream(download, FileMode.Create, FileAccess.Write, FileShare.None);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            _logger.LogWarning(ex, "Cannot write next to {Exe}.", exe);
            throw new UpdateException(UpdateError.FolderNotWritable, $"Cannot create {download}.", ex);
        }

        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(DownloadTimeout);

        string expected;
        string actual;
        try
        {
            await using (target.ConfigureAwait(false))
            {
                expected = await DownloadExpectedHashAsync(release.Sha256Url, timeout.Token).ConfigureAwait(false);
                actual = await DownloadAsync(release.ExeUrl, target, progress, timeout.Token).ConfigureAwait(false);
            }
        }
        catch (UpdateException)
        {
            DeleteQuietly(download);
            throw;
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            DeleteQuietly(download);
            throw;
        }
        catch (Exception ex) when (ex is HttpRequestException or OperationCanceledException or IOException)
        {
            DeleteQuietly(download);
            _logger.LogWarning(ex, "Downloading {Tag} failed.", release.Tag);
            throw new UpdateException(UpdateError.Network, $"Downloading {release.Tag} failed.", ex);
        }

        if (!string.Equals(expected, actual, StringComparison.OrdinalIgnoreCase))
        {
            DeleteQuietly(download);
            _logger.LogWarning("SHA-256 mismatch for {Tag}: expected {Expected}, got {Actual}.", release.Tag, expected, actual);
            throw new UpdateException(UpdateError.HashMismatch, $"SHA-256 mismatch for {release.Tag}.");
        }

        try
        {
            ExeReplacer.Replace(exe, download);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            DeleteQuietly(download);
            _logger.LogError(ex, "Replacing {Exe} failed.", exe);
            throw new UpdateException(UpdateError.ReplaceFailed, $"Replacing {exe} failed.", ex);
        }

        _logger.LogInformation("Installed {Tag} over {Current}.", release.Tag, CurrentVersion);
    }

    public void RestartIntoNewVersion()
    {
        _logger.LogInformation("Restarting into the updated executable.");

        string exe = _options.ExecutablePath;

        try
        {
            // The new process waits for this one's mutex, so it is safe to start it before shutting down.
            using Process? started = Process.Start(new ProcessStartInfo(
                exe,
                $"{StartupOptions.MinimizedSwitch} {StartupOptions.UpdatedSwitch}"));
        }
        catch (Exception ex) when (ex is Win32Exception or InvalidOperationException or IOException)
        {
            // E.g. antivirus blocking the fresh unsigned exe: put the previous build back (renaming the
            // running image is allowed) so the installed version keeps working.
            _logger.LogError(ex, "Starting the updated executable failed; rolling back.");
            RollBack(exe);
            throw new UpdateException(UpdateError.ReplaceFailed, "The updated executable could not be started.", ex);
        }

        Application.Current?.Shutdown();
    }

    private void RollBack(string exe)
    {
        try
        {
            File.Move(ExeReplacer.OldPath(exe), exe, overwrite: true);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            _logger.LogError(ex, "Rolling back {Exe} failed.", exe);
        }
    }

    private async Task<string> DownloadExpectedHashAsync(Uri url, CancellationToken cancellationToken)
    {
        using HttpResponseMessage response = await _http.GetAsync(url, cancellationToken).ConfigureAwait(false);
        if (!response.IsSuccessStatusCode)
        {
            throw new UpdateException(UpdateError.Unexpected, $"Hash download returned HTTP {(int)response.StatusCode}.");
        }

        string text = await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);
        Match match = Sha256Pattern().Match(text);

        return match.Success
            ? match.Value
            : throw new UpdateException(UpdateError.Unexpected, "The hash file has no SHA-256 value.");
    }

    private async Task<string> DownloadAsync(
        Uri url,
        Stream target,
        IProgress<double>? progress,
        CancellationToken cancellationToken)
    {
        using HttpResponseMessage response = await _http
            .GetAsync(url, HttpCompletionOption.ResponseHeadersRead, cancellationToken)
            .ConfigureAwait(false);

        if (!response.IsSuccessStatusCode)
        {
            throw new UpdateException(UpdateError.Unexpected, $"Download returned HTTP {(int)response.StatusCode}.");
        }

        long? total = response.Content.Headers.ContentLength;
        using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        Stream source = await response.Content.ReadAsStreamAsync(cancellationToken).ConfigureAwait(false);

        await using (source.ConfigureAwait(false))
        {
            byte[] buffer = new byte[81920];
            long received = 0;
            int read;

            while ((read = await source.ReadAsync(buffer, cancellationToken).ConfigureAwait(false)) > 0)
            {
                await target.WriteAsync(buffer.AsMemory(0, read), cancellationToken).ConfigureAwait(false);
                hash.AppendData(buffer, 0, read);
                received += read;

                if (total > 0)
                {
                    progress?.Report((double)received / total.Value);
                }
            }
        }

        return Convert.ToHexString(hash.GetHashAndReset());
    }

    private void DeleteQuietly(string path)
    {
        try
        {
            File.Delete(path);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            _logger.LogWarning(ex, "Could not delete {Path}.", path);
        }
    }

    [GeneratedRegex("[0-9A-Fa-f]{64}")]
    private static partial Regex Sha256Pattern();
}
