using DarkLight.Services;

namespace DarkLight.Tests;

public class ReleaseNotesParserTests
{
    private const string Marker = ReleaseNotesParser.EndMarker;

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("## Встановлення\n- Завантажте файл")]
    public void Parse_WithoutMarker_ReturnsNothing(string? body)
    {
        Assert.Empty(ReleaseNotesParser.Parse(body));
    }

    [Fact]
    public void Parse_IgnoresEverythingAfterMarker()
    {
        IReadOnlyList<ReleaseNotesBlock> blocks =
            ReleaseNotesParser.Parse($"- Нове\n{Marker}\n## Встановлення\n- Завантажте");

        Assert.Equal(new[] { new ReleaseNotesBlock(ReleaseNotesBlockKind.Bullet, "Нове") }, blocks);
    }

    [Fact]
    public void Parse_ReadsHeadingsBulletsAndParagraphs()
    {
        string body = """
            ### Додано
            - Перевірка оновлень.
            * Нотатки змін.

            Перший рядок абзацу
            другий рядок абзацу.
            """ + "\n" + Marker;

        IReadOnlyList<ReleaseNotesBlock> blocks = ReleaseNotesParser.Parse(body);

        Assert.Equal(
            new[]
            {
                new ReleaseNotesBlock(ReleaseNotesBlockKind.Heading, "Додано"),
                new ReleaseNotesBlock(ReleaseNotesBlockKind.Bullet, "Перевірка оновлень."),
                new ReleaseNotesBlock(ReleaseNotesBlockKind.Bullet, "Нотатки змін."),
                new ReleaseNotesBlock(ReleaseNotesBlockKind.Paragraph, "Перший рядок абзацу другий рядок абзацу."),
            },
            blocks);
    }

    [Fact]
    public void Parse_StripsBoldAndCodeMarkers()
    {
        IReadOnlyList<ReleaseNotesBlock> blocks =
            ReleaseNotesParser.Parse($"- **Важливо:** ключ `--updated`\n{Marker}");

        Assert.Equal("Важливо: ключ --updated", Assert.Single(blocks).Text);
    }

    [Fact]
    public void Parse_HandlesWindowsLineEndings()
    {
        IReadOnlyList<ReleaseNotesBlock> blocks = ReleaseNotesParser.Parse($"### Виправлено\r\n- Тема\r\n{Marker}");

        Assert.Equal(
            new[]
            {
                new ReleaseNotesBlock(ReleaseNotesBlockKind.Heading, "Виправлено"),
                new ReleaseNotesBlock(ReleaseNotesBlockKind.Bullet, "Тема"),
            },
            blocks);
    }
}
