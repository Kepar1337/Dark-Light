namespace DarkLight.Core;

/// <summary>A published release newer than the running build (FR-61).</summary>
/// <param name="Body">The release text as Markdown; <c>ReleaseNotesParser</c> extracts the notes.</param>
public sealed record ReleaseInfo(
    Version Version,
    string Tag,
    string Body,
    Uri ExeUrl,
    Uri Sha256Url,
    Uri PageUrl);
