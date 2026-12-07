namespace DarkLight.Services;

public enum ReleaseNotesBlockKind
{
    Heading,
    Bullet,
    Paragraph,
}

public sealed record ReleaseNotesBlock(ReleaseNotesBlockKind Kind, string Text);

/// <summary>
/// Extracts the change notes from a release body (FR-62). The release workflow puts the CHANGELOG
/// section first and the install instructions after <see cref="EndMarker"/>; only the part before the
/// marker is shown. Only the Markdown the changelog uses is understood: headings, bullets, paragraphs.
/// </summary>
public static class ReleaseNotesParser
{
    public const string EndMarker = "<!-- notes-end -->";

    /// <returns>No blocks when the marker is missing: releases before 1.0.2 carry no notes.</returns>
    public static IReadOnlyList<ReleaseNotesBlock> Parse(string? body)
    {
        if (string.IsNullOrEmpty(body))
        {
            return [];
        }

        int end = body.IndexOf(EndMarker, StringComparison.Ordinal);
        if (end < 0)
        {
            return [];
        }

        var blocks = new List<ReleaseNotesBlock>();
        var paragraph = new List<string>();

        foreach (string rawLine in body[..end].Split('\n'))
        {
            string line = rawLine.Trim();

            if (line.Length == 0)
            {
                FlushParagraph();
            }
            else if (line.StartsWith('#'))
            {
                FlushParagraph();
                Add(ReleaseNotesBlockKind.Heading, line.TrimStart('#'));
            }
            else if (line.StartsWith("- ", StringComparison.Ordinal) || line.StartsWith("* ", StringComparison.Ordinal))
            {
                FlushParagraph();
                Add(ReleaseNotesBlockKind.Bullet, line[2..]);
            }
            else
            {
                paragraph.Add(line);
            }
        }

        FlushParagraph();
        return blocks;

        void FlushParagraph()
        {
            if (paragraph.Count > 0)
            {
                Add(ReleaseNotesBlockKind.Paragraph, string.Join(' ', paragraph));
                paragraph.Clear();
            }
        }

        void Add(ReleaseNotesBlockKind kind, string text)
        {
            string clean = text
                .Replace("**", string.Empty, StringComparison.Ordinal)
                .Replace("`", string.Empty, StringComparison.Ordinal)
                .Trim();

            if (clean.Length > 0)
            {
                blocks.Add(new ReleaseNotesBlock(kind, clean));
            }
        }
    }
}
