namespace DarkLight.Views;

public interface IWindowManager
{
    /// <summary>Shows the settings window, activating the existing one instead of opening a second (FR-50).</summary>
    void ShowSettings();

    void ShowAbout();

    /// <summary>Closes any dialog still open, on application shutdown.</summary>
    void CloseAll();
}
