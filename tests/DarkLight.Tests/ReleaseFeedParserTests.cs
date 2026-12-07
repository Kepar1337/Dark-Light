using System.Text.Json;
using DarkLight.Core;
using DarkLight.Services;

namespace DarkLight.Tests;

public class ReleaseFeedParserTests
{
    private static readonly Version Current = new(1, 0, 1, 0);

    [Fact]
    public void GetNewerReleases_ReturnsOnlyNewer_NewestFirst()
    {
        string json = ReleaseJson.Feed(
            ReleaseJson.Release("v1.0.0"),
            ReleaseJson.Release("v1.0.2"),
            ReleaseJson.Release("v1.0.1"),
            ReleaseJson.Release("v1.1.0"));

        IReadOnlyList<ReleaseInfo> releases = ReleaseFeedParser.GetNewerReleases(json, Current);

        Assert.Equal(new[] { new Version(1, 1, 0), new Version(1, 0, 2) }, releases.Select(r => r.Version));
    }

    [Fact]
    public void GetNewerReleases_SkipsDraftsAndPrereleases()
    {
        string json = ReleaseJson.Feed(
            ReleaseJson.Release("v1.0.3", draft: true),
            ReleaseJson.Release("v1.0.4", prerelease: true),
            ReleaseJson.Release("v1.0.2"));

        IReadOnlyList<ReleaseInfo> releases = ReleaseFeedParser.GetNewerReleases(json, Current);

        Assert.Equal(new[] { new Version(1, 0, 2) }, releases.Select(r => r.Version));
    }

    [Fact]
    public void GetNewerReleases_SkipsReleasesWithoutBothAssets()
    {
        string json = ReleaseJson.Feed(ReleaseJson.Release("v1.0.2", withAssets: false));

        Assert.Empty(ReleaseFeedParser.GetNewerReleases(json, Current));
    }

    [Fact]
    public void GetNewerReleases_SkipsEntriesThatAreNotObjects()
    {
        string json = "[1, null, \"text\", " + ReleaseJson.Release("v1.0.2") + "]";

        Assert.Equal(new[] { new Version(1, 0, 2) }, ReleaseFeedParser.GetNewerReleases(json, Current).Select(r => r.Version));
    }

    [Fact]
    public void GetNewerReleases_SkipsReleaseWithOnlyTheExeAsset()
    {
        string json = ReleaseJson.Feed(ReleaseJson.Release("v1.0.2").Replace("DarkLight.exe.sha256", "other.txt"));

        Assert.Empty(ReleaseFeedParser.GetNewerReleases(json, Current));
    }

    [Fact]
    public void GetNewerReleases_SkipsReleaseWithNonHttpsAssetUrl()
    {
        string json = ReleaseJson.Feed(ReleaseJson.Release("v1.0.2").Replace("https://github.com/Kepar1337/Dark-Light/releases/download", "http://github.com/Kepar1337/Dark-Light/releases/download"));

        Assert.Empty(ReleaseFeedParser.GetNewerReleases(json, Current));
    }

    [Fact]
    public void GetNewerReleases_BadDuplicateAssetDoesNotReplaceGoodOne()
    {
        // A malformed asset entry and a later duplicate with an unusable URL follow the good assets.
        string release = ReleaseJson.Release("v1.0.2");
        int assetsEnd = release.LastIndexOf(']');
        string withDuplicate = release.Insert(
            assetsEnd,
            ", 7, { \"name\": \"DarkLight.exe\", \"browser_download_url\": \"ftp://x/y\" }");

        Assert.Equal(
            new Uri(ReleaseJson.ExeUrl("v1.0.2")),
            Assert.Single(ReleaseFeedParser.GetNewerReleases(ReleaseJson.Feed(withDuplicate), Current)).ExeUrl);
    }

    [Fact]
    public void GetNewerReleases_SkipsTagsThatAreNotVersions()
    {
        string json = ReleaseJson.Feed(ReleaseJson.Release("nightly"), ReleaseJson.Release("v1.0.2"));

        Assert.Single(ReleaseFeedParser.GetNewerReleases(json, Current));
    }

    [Fact]
    public void GetNewerReleases_TreatsFourthComponentAsEqual()
    {
        string json = ReleaseJson.Feed(ReleaseJson.Release("v1.0.2"));

        Assert.Empty(ReleaseFeedParser.GetNewerReleases(json, new Version(1, 0, 2, 0)));
    }

    [Fact]
    public void GetNewerReleases_CarriesUrlsAndBody()
    {
        string json = ReleaseJson.Feed(ReleaseJson.Release("v1.0.2", body: "### Додано\n- X"));

        ReleaseInfo release = Assert.Single(ReleaseFeedParser.GetNewerReleases(json, Current));

        Assert.Equal("v1.0.2", release.Tag);
        Assert.Equal("### Додано\n- X", release.Body);
        Assert.Equal(new Uri(ReleaseJson.ExeUrl("v1.0.2")), release.ExeUrl);
        Assert.Equal(new Uri(ReleaseJson.Sha256Url("v1.0.2")), release.Sha256Url);
        Assert.Equal(new Uri($"{ReleaseJson.Repo}/releases/tag/v1.0.2"), release.PageUrl);
    }

    [Fact]
    public void GetNewerReleases_ThrowsWhenNotAnArray()
    {
        Assert.Throws<JsonException>(() => ReleaseFeedParser.GetNewerReleases("""{ "message": "x" }""", Current));
    }

    [Theory]
    [InlineData("v1.0.2", "1.0.2")]
    [InlineData("1.2.3", "1.2.3")]
    [InlineData("V2.0", "2.0.0")]
    [InlineData(" v1.0.2 ", "1.0.2")]
    public void TryParseTag_AcceptsVersions(string tag, string expected)
    {
        Assert.True(ReleaseFeedParser.TryParseTag(tag, out Version? version));
        Assert.Equal(Version.Parse(expected), version);
    }

    [Theory]
    [InlineData("nightly")]
    [InlineData("v")]
    [InlineData("")]
    [InlineData(null)]
    public void TryParseTag_RejectsNonVersions(string? tag)
    {
        Assert.False(ReleaseFeedParser.TryParseTag(tag, out _));
    }
}
