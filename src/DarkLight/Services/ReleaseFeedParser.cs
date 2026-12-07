using System.Diagnostics.CodeAnalysis;
using System.Text.Json;
using DarkLight.Core;

namespace DarkLight.Services;

/// <summary>
/// Turns the GitHub "list releases" response into the releases newer than the running build (FR-61).
/// Pure, so every filtering rule is reachable from tests.
/// </summary>
public static class ReleaseFeedParser
{
    public const string ExeAssetName = "DarkLight.exe";
    public const string Sha256AssetName = "DarkLight.exe.sha256";

    /// <exception cref="JsonException">The response is not a JSON array of releases.</exception>
    public static IReadOnlyList<ReleaseInfo> GetNewerReleases(string json, Version current)
    {
        using JsonDocument document = JsonDocument.Parse(json);
        if (document.RootElement.ValueKind != JsonValueKind.Array)
        {
            throw new JsonException("Expected an array of releases.");
        }

        Version baseline = Normalize(current);
        var releases = new List<ReleaseInfo>();

        foreach (JsonElement element in document.RootElement.EnumerateArray())
        {
            if (TryRead(element, out ReleaseInfo? release) && release.Version > baseline)
            {
                releases.Add(release);
            }
        }

        releases.Sort((a, b) => b.Version.CompareTo(a.Version));
        return releases;
    }

    /// <summary>Major.Minor.Build only: the assembly reports 1.0.1.0 while the tag says v1.0.1.</summary>
    public static Version Normalize(Version version) =>
        new(version.Major, version.Minor, Math.Max(version.Build, 0));

    public static bool TryParseTag(string? tag, [NotNullWhen(true)] out Version? version)
    {
        version = null;
        string text = (tag ?? string.Empty).Trim().TrimStart('v', 'V');

        if (!Version.TryParse(text, out Version? parsed))
        {
            return false;
        }

        version = Normalize(parsed);
        return true;
    }

    private static bool TryRead(JsonElement element, [NotNullWhen(true)] out ReleaseInfo? release)
    {
        release = null;

        if (element.ValueKind != JsonValueKind.Object)
        {
            return false;
        }

        if (IsTrue(element, "draft") || IsTrue(element, "prerelease"))
        {
            return false;
        }

        string? tag = GetString(element, "tag_name");
        if (!TryParseTag(tag, out Version? version) || !TryGetUri(GetString(element, "html_url"), out Uri? page))
        {
            return false;
        }

        Uri? exe = null;
        Uri? sha256 = null;

        if (element.TryGetProperty("assets", out JsonElement assets) && assets.ValueKind == JsonValueKind.Array)
        {
            foreach (JsonElement asset in assets.EnumerateArray())
            {
                if (asset.ValueKind != JsonValueKind.Object
                    || !TryGetUri(GetString(asset, "browser_download_url"), out Uri? url))
                {
                    continue;
                }

                string? name = GetString(asset, "name");
                if (name == ExeAssetName)
                {
                    exe = url;
                }
                else if (name == Sha256AssetName)
                {
                    sha256 = url;
                }
            }
        }

        if (exe is null || sha256 is null)
        {
            return false;
        }

        release = new ReleaseInfo(version, tag!.Trim(), GetString(element, "body") ?? string.Empty, exe, sha256, page);
        return true;
    }

    private static string? GetString(JsonElement element, string property) =>
        element.TryGetProperty(property, out JsonElement value) && value.ValueKind == JsonValueKind.String
            ? value.GetString()
            : null;

    private static bool IsTrue(JsonElement element, string property) =>
        element.TryGetProperty(property, out JsonElement value) && value.ValueKind == JsonValueKind.True;

    private static bool TryGetUri(string? text, [NotNullWhen(true)] out Uri? uri) =>
        Uri.TryCreate(text, UriKind.Absolute, out uri) && uri.Scheme == Uri.UriSchemeHttps;
}
