using DarkLight.Core;
using DarkLight.Services;
using DarkLight.ViewModels;

namespace DarkLight.Tests;

public class UpdateViewModelTests
{
    private readonly FakeUpdateService _service = new();

    [Fact]
    public async Task Check_UpToDate()
    {
        _service.CheckResult = new UpdateCheckResult.UpToDate(new Version(1, 0, 2));
        var viewModel = new UpdateViewModel(_service);

        await viewModel.CheckCommand.ExecuteAsync(null);

        Assert.Equal(UpdateState.UpToDate, viewModel.State);
        Assert.Equal("У вас остання версія (1.0.2).", viewModel.Headline);
    }

    [Fact]
    public async Task Check_Available_ShowsNotesNewestFirst_WithFallbackForOldReleases()
    {
        _service.CheckResult = new UpdateCheckResult.Available(
        [
            Release("1.0.3", $"### Додано\n- Нове\n{ReleaseNotesParser.EndMarker}"),
            Release("1.0.2", "## Встановлення"),
        ]);
        var viewModel = new UpdateViewModel(_service);

        await viewModel.CheckCommand.ExecuteAsync(null);

        Assert.Equal(UpdateState.Available, viewModel.State);
        Assert.Equal("Доступна версія 1.0.3", viewModel.Headline);
        Assert.Equal(new[] { "Версія 1.0.3", "Версія 1.0.2" }, viewModel.Releases.Select(r => r.Title));
        Assert.Equal(2, viewModel.Releases[0].Blocks.Count);
        Assert.Equal("Опис змін недоступний.", Assert.Single(viewModel.Releases[1].Blocks).Text);
    }

    [Fact]
    public async Task Check_Failed_ShowsErrorText()
    {
        _service.CheckResult = new UpdateCheckResult.Failed(UpdateError.RateLimited);
        var viewModel = new UpdateViewModel(_service);

        await viewModel.CheckCommand.ExecuteAsync(null);

        Assert.Equal(UpdateState.Failed, viewModel.State);
        Assert.Equal(UpdateErrorMessages.Describe(UpdateError.RateLimited), viewModel.ErrorText);
    }

    [Fact]
    public async Task Install_Success_InstallsNewestAndRestarts()
    {
        _service.CheckResult = new UpdateCheckResult.Available([Release("1.0.3", ""), Release("1.0.2", "")]);
        var viewModel = new UpdateViewModel(_service);
        await viewModel.CheckCommand.ExecuteAsync(null);

        await viewModel.InstallCommand.ExecuteAsync(null);

        Assert.Equal(new Version(1, 0, 3), _service.Installed?.Version);
        Assert.True(_service.Restarted);
    }

    [Fact]
    public async Task Install_Failure_ShowsError_AndDoesNotRestart()
    {
        _service.CheckResult = new UpdateCheckResult.Available([Release("1.0.3", "")]);
        _service.InstallError = new UpdateException(UpdateError.HashMismatch, "mismatch");
        var viewModel = new UpdateViewModel(_service);
        await viewModel.CheckCommand.ExecuteAsync(null);

        await viewModel.InstallCommand.ExecuteAsync(null);

        Assert.Equal(UpdateState.Failed, viewModel.State);
        Assert.Equal(UpdateErrorMessages.Describe(UpdateError.HashMismatch), viewModel.ErrorText);
        Assert.False(_service.Restarted);
    }

    [Fact]
    public async Task Install_RestartFailure_ShowsError()
    {
        _service.CheckResult = new UpdateCheckResult.Available([Release("1.0.3", "")]);
        _service.RestartError = new UpdateException(UpdateError.ReplaceFailed, "cannot start");
        var viewModel = new UpdateViewModel(_service);
        await viewModel.CheckCommand.ExecuteAsync(null);

        await viewModel.InstallCommand.ExecuteAsync(null);

        Assert.Equal(UpdateState.Failed, viewModel.State);
        Assert.Equal(UpdateErrorMessages.Describe(UpdateError.ReplaceFailed), viewModel.ErrorText);
    }

    [Fact]
    public async Task Check_UnexpectedException_ShowsError()
    {
        _service.CheckException = new InvalidOperationException("boom");
        var viewModel = new UpdateViewModel(_service);

        await viewModel.CheckCommand.ExecuteAsync(null);

        Assert.Equal(UpdateState.Failed, viewModel.State);
        Assert.Equal(UpdateErrorMessages.Describe(UpdateError.Unexpected), viewModel.ErrorText);
    }

    [Fact]
    public async Task Install_UnexpectedException_ShowsError()
    {
        _service.CheckResult = new UpdateCheckResult.Available([Release("1.0.3", "")]);
        _service.InstallException = new InvalidOperationException("boom");
        var viewModel = new UpdateViewModel(_service);
        await viewModel.CheckCommand.ExecuteAsync(null);

        await viewModel.InstallCommand.ExecuteAsync(null);

        Assert.Equal(UpdateState.Failed, viewModel.State);
        Assert.Equal(UpdateErrorMessages.Describe(UpdateError.Unexpected), viewModel.ErrorText);
    }

    private static ReleaseInfo Release(string version, string body)
    {
        string tag = "v" + version;
        return new ReleaseInfo(
            Version.Parse(version),
            tag,
            body,
            new Uri(ReleaseJson.ExeUrl(tag)),
            new Uri(ReleaseJson.Sha256Url(tag)),
            new Uri($"{ReleaseJson.Repo}/releases/tag/{tag}"));
    }

    private sealed class FakeUpdateService : IUpdateService
    {
        public UpdateCheckResult CheckResult { get; set; } = new UpdateCheckResult.UpToDate(new Version(1, 0, 2));

        public UpdateException? InstallError { get; set; }

        public UpdateException? RestartError { get; set; }

        public Exception? CheckException { get; set; }

        public Exception? InstallException { get; set; }

        public ReleaseInfo? Installed { get; private set; }

        public bool Restarted { get; private set; }

        public Version CurrentVersion { get; } = new(1, 0, 2);

        public Uri ReleasesPageUrl { get; } = new($"{ReleaseJson.Repo}/releases");

        public Task<UpdateCheckResult> CheckAsync(CancellationToken cancellationToken = default) =>
            CheckException is not null ? throw CheckException : Task.FromResult(CheckResult);

        public Task InstallAsync(ReleaseInfo release, IProgress<double>? progress, CancellationToken cancellationToken = default)
        {
            if (InstallError is not null)
            {
                throw InstallError;
            }

            if (InstallException is not null)
            {
                throw InstallException;
            }

            Installed = release;
            return Task.CompletedTask;
        }

        public void RestartIntoNewVersion()
        {
            if (RestartError is not null)
            {
                throw RestartError;
            }

            Restarted = true;
        }
    }
}
