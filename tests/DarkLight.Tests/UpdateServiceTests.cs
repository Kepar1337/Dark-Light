using System.IO;
using System.Net;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text;
using DarkLight.Core;
using DarkLight.Services;
using Microsoft.Extensions.Logging.Abstractions;

namespace DarkLight.Tests;

public sealed class UpdateServiceTests : IDisposable
{
    private const string FeedUrl = "https://api.github.com/repos/Kepar1337/Dark-Light/releases?per_page=20";
    private const string PageUrl = "https://github.com/Kepar1337/Dark-Light/releases";

    private readonly FakeHttpHandler _handler = new();
    private readonly string _directory;
    private readonly string _exe;

    public UpdateServiceTests()
    {
        _directory = Path.Combine(Path.GetTempPath(), "DarkLight.Tests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_directory);
        _exe = Path.Combine(_directory, "DarkLight.exe");
        File.WriteAllText(_exe, "old");
    }

    [Fact]
    public async Task Check_ReturnsAvailable_WithNewerReleases()
    {
        _handler.Respond(FeedUrl, HttpStatusCode.OK, ReleaseJson.Feed(ReleaseJson.Release("v1.0.2"), ReleaseJson.Release("v1.0.1")));

        UpdateCheckResult result = await CreateService().CheckAsync();

        var available = Assert.IsType<UpdateCheckResult.Available>(result);
        Assert.Equal(new Version(1, 0, 2), Assert.Single(available.Releases).Version);
    }

    [Fact]
    public async Task Check_ReturnsUpToDate_WhenNothingNewer()
    {
        _handler.Respond(FeedUrl, HttpStatusCode.OK, ReleaseJson.Feed(ReleaseJson.Release("v1.0.1")));

        UpdateCheckResult result = await CreateService().CheckAsync();

        Assert.Equal(new UpdateCheckResult.UpToDate(new Version(1, 0, 1)), result);
    }

    [Theory]
    [InlineData(HttpStatusCode.Forbidden, UpdateError.RateLimited)]
    [InlineData(HttpStatusCode.TooManyRequests, UpdateError.RateLimited)]
    [InlineData(HttpStatusCode.InternalServerError, UpdateError.Unexpected)]
    public async Task Check_MapsHttpErrors(HttpStatusCode status, UpdateError expected)
    {
        _handler.Respond(FeedUrl, status, "{}");

        UpdateCheckResult result = await CreateService().CheckAsync();

        Assert.Equal(new UpdateCheckResult.Failed(expected), result);
    }

    [Fact]
    public async Task Check_InvalidJson_IsUnexpected()
    {
        _handler.Respond(FeedUrl, HttpStatusCode.OK, """{ "message": "Not Found" }""");

        Assert.Equal(new UpdateCheckResult.Failed(UpdateError.Unexpected), await CreateService().CheckAsync());
    }

    [Fact]
    public async Task Check_ConnectionFailure_IsNetwork()
    {
        _handler.Throw(FeedUrl, new HttpRequestException("No such host is known."));

        Assert.Equal(new UpdateCheckResult.Failed(UpdateError.Network), await CreateService().CheckAsync());
    }

    [Fact]
    public async Task Check_SendsGitHubAcceptHeader()
    {
        _handler.Respond(FeedUrl, HttpStatusCode.OK, "[]");

        await CreateService().CheckAsync();

        Assert.Contains("application/vnd.github+json", Assert.Single(_handler.Requests).Headers.Accept.ToString());
    }

    [Fact]
    public void CreateHttpClient_SendsUserAgent()
    {
        using HttpClient client = UpdateService.CreateHttpClient(new Version(1, 0, 2, 0));

        Assert.Equal("DarkLight/1.0.2", client.DefaultRequestHeaders.UserAgent.ToString());
    }

    [Fact]
    public async Task Install_ReplacesExe_WhenHashMatches()
    {
        byte[] payload = Encoding.UTF8.GetBytes("new build");
        ReleaseInfo release = ServeRelease(payload, Hash(payload));
        var progress = new RecordingProgress();

        await CreateService().InstallAsync(release, progress);

        Assert.Equal(payload, File.ReadAllBytes(_exe));
        Assert.False(File.Exists(ExeReplacer.NewPath(_exe)));
        Assert.True(File.Exists(ExeReplacer.OldPath(_exe)));
        Assert.Equal(1.0, progress.Values[^1]);
    }

    [Fact]
    public async Task Install_HashMismatch_KeepsExeAndDeletesDownload()
    {
        byte[] payload = Encoding.UTF8.GetBytes("tampered");
        ReleaseInfo release = ServeRelease(payload, new string('0', 64));

        var error = await Assert.ThrowsAsync<UpdateException>(() => CreateService().InstallAsync(release, null));

        Assert.Equal(UpdateError.HashMismatch, error.Error);
        Assert.Equal("old", File.ReadAllText(_exe));
        Assert.False(File.Exists(ExeReplacer.NewPath(_exe)));
    }

    [Fact]
    public async Task Install_FolderNotWritable_WhenDownloadCannotBeCreated()
    {
        byte[] payload = Encoding.UTF8.GetBytes("new build");
        ReleaseInfo release = ServeRelease(payload, Hash(payload));
        string missingFolderExe = Path.Combine(_directory, "missing", "DarkLight.exe");

        var error = await Assert.ThrowsAsync<UpdateException>(
            () => CreateService(missingFolderExe).InstallAsync(release, null));

        Assert.Equal(UpdateError.FolderNotWritable, error.Error);
    }

    [Fact]
    public async Task Install_DownloadFailure_IsNetwork_AndDeletesDownload()
    {
        ReleaseInfo release = ServeRelease(Encoding.UTF8.GetBytes("x"), Hash(Encoding.UTF8.GetBytes("x")));
        _handler.Throw(release.ExeUrl.ToString(), new HttpRequestException("Connection reset."));

        var error = await Assert.ThrowsAsync<UpdateException>(() => CreateService().InstallAsync(release, null));

        Assert.Equal(UpdateError.Network, error.Error);
        Assert.False(File.Exists(ExeReplacer.NewPath(_exe)));
    }

    [Fact]
    public async Task Restart_WhenNewExeCannotStart_RollsBackAndThrows()
    {
        // The "executable" is a text file, so starting it fails with a Win32Exception.
        byte[] payload = Encoding.UTF8.GetBytes("new build");
        UpdateService service = CreateService();
        await service.InstallAsync(ServeRelease(payload, Hash(payload)), null);

        var error = Assert.Throws<UpdateException>(service.RestartIntoNewVersion);

        Assert.Equal(UpdateError.ReplaceFailed, error.Error);
        Assert.Equal("old", File.ReadAllText(_exe));
    }

    public void Dispose() => Directory.Delete(_directory, recursive: true);

    private UpdateService CreateService(string? exe = null) =>
        new(
            new HttpClient(_handler),
            new UpdateOptions(new Uri(FeedUrl), new Uri(PageUrl), exe ?? _exe, new Version(1, 0, 1, 0)),
            NullLogger<UpdateService>.Instance);

    private ReleaseInfo ServeRelease(byte[] payload, string hash)
    {
        const string Tag = "v1.0.2";
        _handler.Respond(ReleaseJson.ExeUrl(Tag), payload);
        _handler.Respond(ReleaseJson.Sha256Url(Tag), HttpStatusCode.OK, $"SHA256: {hash}\r\n");

        return new ReleaseInfo(
            new Version(1, 0, 2),
            Tag,
            string.Empty,
            new Uri(ReleaseJson.ExeUrl(Tag)),
            new Uri(ReleaseJson.Sha256Url(Tag)),
            new Uri($"{ReleaseJson.Repo}/releases/tag/{Tag}"));
    }

    private static string Hash(byte[] payload) => Convert.ToHexString(SHA256.HashData(payload));

    /// <summary>Synchronous, unlike <see cref="Progress{T}"/>, so the last value is there when the call returns.</summary>
    private sealed class RecordingProgress : IProgress<double>
    {
        public List<double> Values { get; } = [];

        public void Report(double value) => Values.Add(value);
    }
}
