using System.IO;
using Microsoft.Extensions.Logging;

namespace DarkLight.Services;

/// <summary>
/// Swaps a freshly downloaded executable into place (FR-63). Windows lets a running executable be
/// renamed but not overwritten, so the current file moves aside to <c>.old</c> first.
/// </summary>
public static class ExeReplacer
{
    public static string NewPath(string exe) => exe + ".new";

    public static string OldPath(string exe) => exe + ".old";

    /// <summary>Moves <paramref name="exe"/> to <c>.old</c> and <paramref name="newExe"/> into its place.</summary>
    /// <remarks>If the second move fails the original file is put back and the exception propagates.</remarks>
    public static void Replace(string exe, string newExe)
    {
        string old = OldPath(exe);
        File.Move(exe, old, overwrite: true);

        try
        {
            File.Move(newExe, exe);
        }
        catch
        {
            File.Move(old, exe);
            throw;
        }
    }

    /// <summary>
    /// Deletes what a previous update left behind. Best effort: right after a restart the old process
    /// may still hold <c>.old</c>, in which case the next start removes it.
    /// </summary>
    public static void CleanUp(string exe, ILogger logger)
    {
        TryDelete(OldPath(exe), logger);
        TryDelete(NewPath(exe), logger);
    }

    private static void TryDelete(string path, ILogger logger)
    {
        try
        {
            if (File.Exists(path))
            {
                File.Delete(path);
                logger.LogInformation("Removed update leftover {Path}.", path);
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            logger.LogWarning(ex, "Could not remove update leftover {Path}.", path);
        }
    }
}
