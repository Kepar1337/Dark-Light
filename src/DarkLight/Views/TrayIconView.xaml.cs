using DarkLight.ViewModels;
using H.NotifyIcon;

namespace DarkLight.Views;

public partial class TrayIconView : TaskbarIcon
{
    public TrayIconView(TrayViewModel viewModel)
    {
        InitializeComponent();
        DataContext = viewModel;
    }
}
