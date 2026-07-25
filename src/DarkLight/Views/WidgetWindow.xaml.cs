using System.Windows;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using DarkLight.Core;
using DarkLight.Services;
using DarkLight.ViewModels;
using Microsoft.Extensions.Logging;

namespace DarkLight.Views;

/// <summary>Floating desktop widget (FR-30…FR-39).</summary>
public partial class WidgetWindow : Window
{
    /// <summary>Gap between the widget and the edges of the work area when its position is reset.</summary>
    private const double EdgeMargin = 24;

    private readonly WidgetViewModel _viewModel;
    private readonly ISettingsService _settingsService;
    private readonly ILogger<WidgetWindow> _logger;

    private bool _closingForShutdown;
    private bool _restoringPosition;
    private bool _positionRestored;

    public WidgetWindow(WidgetViewModel viewModel, ISettingsService settingsService, ILogger<WidgetWindow> logger)
    {
        _viewModel = viewModel;
        _settingsService = settingsService;
        _logger = logger;

        InitializeComponent();
        DataContext = viewModel;

        _settingsService.Changed += OnSettingsChanged;
    }

    /// <summary>Closes the window for real instead of hiding it (FR-35), on application shutdown.</summary>
    public void CloseForShutdown()
    {
        _closingForShutdown = true;
        _settingsService.Changed -= OnSettingsChanged;
        Close();
    }

    /// <summary>Shows the widget and brings it forward — used by the second-instance signal (FR-45).</summary>
    public void ShowAndActivate()
    {
        Show();
        Activate();
        Topmost = true;
        Topmost = _settingsService.Settings.Widget.Topmost;
    }

    protected override void OnContentRendered(EventArgs e)
    {
        base.OnContentRendered(e);

        // Only now are ActualWidth/ActualHeight known, and the position check needs them.
        if (!_positionRestored)
        {
            _positionRestored = true;
            RestorePosition();
        }
    }

    protected override void OnLocationChanged(EventArgs e)
    {
        base.OnLocationChanged(e);

        if (_restoringPosition || !IsLoaded)
        {
            return;
        }

        WidgetSettings widget = _settingsService.Settings.Widget;
        widget.Left = Left;
        widget.Top = Top;

        // Debounced by the settings service, so dragging does not hammer the disk (FR-32).
        _settingsService.Save();
    }

    protected override void OnClosing(System.ComponentModel.CancelEventArgs e)
    {
        if (!_closingForShutdown)
        {
            // Alt+F4 hides the widget; the tray icon owns the application lifetime (FR-35).
            e.Cancel = true;
            Hide();

            _settingsService.Settings.Widget.Visible = false;
            _settingsService.SaveNow();
            return;
        }

        base.OnClosing(e);
    }

    private void OnSettingsChanged(object? sender, EventArgs e) =>
        Dispatcher.BeginInvoke(ApplyPreferences);

    private void ApplyPreferences()
    {
        WidgetSettings widget = _settingsService.Settings.Widget;

        Topmost = widget.Topmost;
        Opacity = Math.Clamp(widget.Opacity, 0.4, 1.0);

        if (widget.Visible && !IsVisible)
        {
            Show();
        }
        else if (!widget.Visible && IsVisible)
        {
            Hide();
        }
    }

    private void RestorePosition()
    {
        _restoringPosition = true;
        try
        {
            WidgetSettings widget = _settingsService.Settings.Widget;

            if (widget.Left is double left && widget.Top is double top && IsOnScreen(left, top))
            {
                Left = left;
                Top = top;
                return;
            }

            if (widget.Left is not null)
            {
                _logger.LogInformation(
                    "The stored widget position ({Left}, {Top}) is off-screen; resetting it.",
                    widget.Left,
                    widget.Top);
            }

            MoveToBottomRight();
        }
        finally
        {
            _restoringPosition = false;
        }
    }

    private bool IsOnScreen(double left, double top)
    {
        // The whole window need not fit, but its top-left corner must land inside the virtual desktop
        // so the widget stays grabbable after a monitor is unplugged (FR-33).
        double minX = SystemParameters.VirtualScreenLeft;
        double minY = SystemParameters.VirtualScreenTop;
        double maxX = minX + SystemParameters.VirtualScreenWidth;
        double maxY = minY + SystemParameters.VirtualScreenHeight;

        return left >= minX && top >= minY && left + ActualWidth <= maxX && top + ActualHeight <= maxY;
    }

    private void MoveToBottomRight()
    {
        Rect work = SystemParameters.WorkArea;

        Left = work.Right - ActualWidth - EdgeMargin;
        Top = work.Bottom - ActualHeight - EdgeMargin;

        WidgetSettings widget = _settingsService.Settings.Widget;
        widget.Left = Left;
        widget.Top = Top;
        _settingsService.Save();
    }

    private void OnBackgroundMouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        // Dragging by the background, but never by the switch (FR-31).
        if (e.OriginalSource is DependencyObject source && FindToggle(source) is not null)
        {
            return;
        }

        // The double click is handled here rather than through MouseDoubleClick: DragMove() captures
        // the mouse, and the captured second click never reaches that event.
        if (e.ClickCount == 2)
        {
            _viewModel.RequestSettings();
            return;
        }

        DragMove();
    }

    private static ToggleButton? FindToggle(DependencyObject source)
    {
        DependencyObject? current = source;

        while (current is not null and not Window)
        {
            if (current is ToggleButton toggle)
            {
                return toggle;
            }

            current = System.Windows.Media.VisualTreeHelper.GetParent(current)
                      ?? System.Windows.LogicalTreeHelper.GetParent(current);
        }

        return null;
    }
}
