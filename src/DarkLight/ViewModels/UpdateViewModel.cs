using System.Diagnostics;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using DarkLight.Core;
using DarkLight.Services;

namespace DarkLight.ViewModels;

public enum UpdateState
{
    Checking,
    UpToDate,
    Available,
    Downloading,
    Failed,
}

/// <summary>One release in the "what's new" list.</summary>
public sealed record ReleaseNotesItem(string Title, IReadOnlyList<ReleaseNotesBlock> Blocks);

public static class UpdateErrorMessages
{
    public static string Describe(UpdateError error) => error switch
    {
        UpdateError.Network => "Не вдалося з'єднатися з GitHub. Перевірте підключення до інтернету.",
        UpdateError.RateLimited => "Забагато перевірок. Спробуйте за годину.",
        UpdateError.HashMismatch => "Файл пошкоджено під час завантаження. Спробуйте ще раз.",
        UpdateError.FolderNotWritable => "Немає доступу до папки програми. Завантажте нову версію зі сторінки релізу.",
        UpdateError.ReplaceFailed => "Не вдалося замінити файл програми. Поточна версія не змінилась.",
        _ => "GitHub повернув неочікувану відповідь.",
    };
}

/// <summary>Drives the update window (FR-60…FR-65).</summary>
public sealed partial class UpdateViewModel : ObservableObject
{
    private readonly IUpdateService _updateService;
    private readonly CancellationTokenSource _cancellation = new();

    private IReadOnlyList<ReleaseInfo> _available = [];

    [ObservableProperty]
    [NotifyPropertyChangedFor(
        nameof(IsChecking),
        nameof(IsAvailable),
        nameof(IsDownloading),
        nameof(IsFailed),
        nameof(CloseButtonText))]
    private UpdateState _state = UpdateState.Checking;

    [ObservableProperty]
    private string _headline = "Перевірка оновлень…";

    [ObservableProperty]
    private string _errorText = string.Empty;

    [ObservableProperty]
    private double _progress;

    [ObservableProperty]
    private IReadOnlyList<ReleaseNotesItem> _releases = [];

    public UpdateViewModel(IUpdateService updateService) => _updateService = updateService;

    public event EventHandler? CloseRequested;

    public string CurrentVersionText => $"Встановлена версія: {_updateService.CurrentVersion.ToString(3)}";

    public bool IsChecking => State == UpdateState.Checking;

    public bool IsAvailable => State == UpdateState.Available;

    public bool IsDownloading => State == UpdateState.Downloading;

    public bool IsFailed => State == UpdateState.Failed;

    public string CloseButtonText => State == UpdateState.Available ? "Пізніше" : "Закрити";

    /// <summary>Called when the window closes, so a running download stops and its file is deleted.</summary>
    public void CancelPending() => _cancellation.Cancel();

    [RelayCommand]
    private async Task CheckAsync()
    {
        State = UpdateState.Checking;
        Headline = "Перевірка оновлень…";

        UpdateCheckResult result;
        try
        {
            result = await _updateService.CheckAsync(_cancellation.Token);
        }
        catch (OperationCanceledException)
        {
            // The window was closed while the check was still running.
            return;
        }
        catch (Exception)
        {
            // The service logs its own failures; never leave the window stuck on "Checking".
            Fail(UpdateError.Unexpected);
            return;
        }

        switch (result)
        {
            case UpdateCheckResult.UpToDate upToDate:
                Headline = $"У вас остання версія ({upToDate.Current.ToString(3)}).";
                State = UpdateState.UpToDate;
                break;

            case UpdateCheckResult.Available available:
                _available = available.Releases;
                Releases = available.Releases.Select(ToItem).ToList();
                Headline = $"Доступна версія {available.Releases[0].Version.ToString(3)}";
                State = UpdateState.Available;
                break;

            case UpdateCheckResult.Failed failed:
                Fail(failed.Error);
                break;
        }
    }

    [RelayCommand]
    private async Task InstallAsync()
    {
        if (_available.Count == 0)
        {
            return;
        }

        ReleaseInfo newest = _available[0];
        Headline = $"Завантаження версії {newest.Version.ToString(3)}…";
        Progress = 0;
        State = UpdateState.Downloading;

        try
        {
            await _updateService.InstallAsync(newest, new Progress<double>(value => Progress = value), _cancellation.Token);
            _updateService.RestartIntoNewVersion();
        }
        catch (UpdateException ex)
        {
            Fail(ex.Error);
        }
        catch (OperationCanceledException)
        {
            // The window was closed while downloading.
        }
        catch (Exception)
        {
            Fail(UpdateError.Unexpected);
        }
    }

    [RelayCommand]
    private void OpenReleasePage()
    {
        Uri page = _available.Count > 0 ? _available[0].PageUrl : _updateService.ReleasesPageUrl;
        Process.Start(new ProcessStartInfo(page.AbsoluteUri) { UseShellExecute = true });
    }

    [RelayCommand]
    private void Close() => CloseRequested?.Invoke(this, EventArgs.Empty);

    private void Fail(UpdateError error)
    {
        Headline = "Оновлення не вдалося";
        ErrorText = UpdateErrorMessages.Describe(error);
        State = UpdateState.Failed;
    }

    private static ReleaseNotesItem ToItem(ReleaseInfo release)
    {
        IReadOnlyList<ReleaseNotesBlock> blocks = ReleaseNotesParser.Parse(release.Body);

        return new ReleaseNotesItem(
            $"Версія {release.Version.ToString(3)}",
            blocks.Count > 0
                ? blocks
                : [new ReleaseNotesBlock(ReleaseNotesBlockKind.Paragraph, "Опис змін недоступний.")]);
    }
}
