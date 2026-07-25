using System.Windows;

namespace DarkLight.Views;

public partial class AboutWindow : Window
{
    public AboutWindow()
    {
        InitializeComponent();
        DataContext = this;
    }

    public string Version => typeof(AboutWindow).Assembly.GetName().Version?.ToString(3) ?? "1.0.0";

    private void OnCloseClick(object sender, RoutedEventArgs e) => Close();
}
