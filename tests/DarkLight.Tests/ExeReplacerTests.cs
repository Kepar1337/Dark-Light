using System.IO;
using DarkLight.Services;
using Microsoft.Extensions.Logging.Abstractions;

namespace DarkLight.Tests;

public sealed class ExeReplacerTests : IDisposable
{
    private readonly string _directory;
    private readonly string _exe;

    public ExeReplacerTests()
    {
        _directory = Path.Combine(Path.GetTempPath(), "DarkLight.Tests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_directory);
        _exe = Path.Combine(_directory, "DarkLight.exe");
        File.WriteAllText(_exe, "old");
    }

    [Fact]
    public void Replace_PutsNewFileInPlace_AndKeepsOldAside()
    {
        File.WriteAllText(ExeReplacer.NewPath(_exe), "new");

        ExeReplacer.Replace(_exe, ExeReplacer.NewPath(_exe));

        Assert.Equal("new", File.ReadAllText(_exe));
        Assert.Equal("old", File.ReadAllText(ExeReplacer.OldPath(_exe)));
        Assert.False(File.Exists(ExeReplacer.NewPath(_exe)));
    }

    [Fact]
    public void Replace_OverwritesLeftoverOldFile()
    {
        File.WriteAllText(ExeReplacer.OldPath(_exe), "older");
        File.WriteAllText(ExeReplacer.NewPath(_exe), "new");

        ExeReplacer.Replace(_exe, ExeReplacer.NewPath(_exe));

        Assert.Equal("old", File.ReadAllText(ExeReplacer.OldPath(_exe)));
    }

    [Fact]
    public void Replace_RollsBack_WhenNewFileCannotBeMoved()
    {
        Assert.Throws<FileNotFoundException>(() => ExeReplacer.Replace(_exe, ExeReplacer.NewPath(_exe)));

        Assert.Equal("old", File.ReadAllText(_exe));
        Assert.False(File.Exists(ExeReplacer.OldPath(_exe)));
    }

    [Fact]
    public void CleanUp_RemovesLeftovers()
    {
        File.WriteAllText(ExeReplacer.OldPath(_exe), "old");
        File.WriteAllText(ExeReplacer.NewPath(_exe), "partial");

        ExeReplacer.CleanUp(_exe, NullLogger.Instance);

        Assert.False(File.Exists(ExeReplacer.OldPath(_exe)));
        Assert.False(File.Exists(ExeReplacer.NewPath(_exe)));
        Assert.True(File.Exists(_exe));
    }

    [Fact]
    public void CleanUp_DoesNotThrow_WhenFileIsLocked()
    {
        File.WriteAllText(ExeReplacer.OldPath(_exe), "old");

        using (new FileStream(ExeReplacer.OldPath(_exe), FileMode.Open, FileAccess.Read, FileShare.None))
        {
            ExeReplacer.CleanUp(_exe, NullLogger.Instance);
        }

        Assert.True(File.Exists(ExeReplacer.OldPath(_exe)));
    }

    public void Dispose() => Directory.Delete(_directory, recursive: true);
}
