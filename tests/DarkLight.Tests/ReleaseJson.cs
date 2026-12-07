using System.Text.Json;

namespace DarkLight.Tests;

/// <summary>Builds GitHub "list releases" JSON with only the fields the app reads.</summary>
internal static class ReleaseJson
{
    public const string Repo = "https://github.com/Kepar1337/Dark-Light";

    public static string ExeUrl(string tag) => $"{Repo}/releases/download/{tag}/DarkLight.exe";

    public static string Sha256Url(string tag) => $"{Repo}/releases/download/{tag}/DarkLight.exe.sha256";

    public static string Release(
        string tag,
        string body = "",
        bool draft = false,
        bool prerelease = false,
        bool withAssets = true)
    {
        string assets = withAssets
            ? $$"""
              [
                { "name": "DarkLight.exe", "browser_download_url": "{{ExeUrl(tag)}}" },
                { "name": "DarkLight.exe.sha256", "browser_download_url": "{{Sha256Url(tag)}}" }
              ]
              """
            : "[]";

        return $$"""
            {
              "tag_name": "{{tag}}",
              "html_url": "{{Repo}}/releases/tag/{{tag}}",
              "draft": {{(draft ? "true" : "false")}},
              "prerelease": {{(prerelease ? "true" : "false")}},
              "body": {{JsonSerializer.Serialize(body)}},
              "assets": {{assets}}
            }
            """;
    }

    public static string Feed(params string[] releases) => "[" + string.Join(",", releases) + "]";
}
