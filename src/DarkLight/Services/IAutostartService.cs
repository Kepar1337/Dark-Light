namespace DarkLight.Services;

public interface IAutostartService
{
    /// <summary>Whether the <c>Run</c> key currently points at this executable.</summary>
    bool IsEnabled();

    /// <summary>Writes or removes the <c>Run</c> entry. Returns false on failure, so the UI can revert.</summary>
    bool SetEnabled(bool enabled);
}
