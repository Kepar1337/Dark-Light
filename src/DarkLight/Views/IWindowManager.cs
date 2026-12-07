namespace DarkLight.Views;

public interface IWindowManager
{
    /// <summary>Shows the settings window, activating the existing one instead of opening a second (FR-50).</summary>
    void ShowSettings();

    void ShowAbout();

    /// <summary>Opens the update window, which immediately checks GitHub (FR-60).</summary>
    void ShowUpdate();

    /// <summary>Closes any dialog still open, on application shutdown.</summary>
    void CloseAll();
}
