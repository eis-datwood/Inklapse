namespace Inklapse.Core.Tests;

public class ReleaseVersionTests
{
    private static ReleaseVersion V(string text)
    {
        Assert.True(ReleaseVersion.TryParse(text, out var version), text);
        return version;
    }

    [Theory]
    [InlineData("0.1.0", 0, 1, 0, null, 0)]
    [InlineData("v0.1.0-preview.6", 0, 1, 0, "preview", 6)]
    [InlineData("1.2.3-rc.1+abc123", 1, 2, 3, "rc", 1)]
    [InlineData("2.0.0-beta", 2, 0, 0, "beta", 0)]
    public void ParsesVersions(string text, int major, int minor, int patch, string? label, int number) =>
        Assert.Equal(new ReleaseVersion(major, minor, patch, label, number), V(text));

    [Theory]
    [InlineData("")]
    [InlineData("1.2")]
    [InlineData("a.b.c")]
    [InlineData("1.2.3-")]
    [InlineData(null)]
    public void RejectsMalformedVersions(string? text) => Assert.False(ReleaseVersion.TryParse(text, out _));

    [Theory]
    [InlineData("0.1.0-preview.7", "0.1.0-preview.6")]
    [InlineData("0.1.0-preview.10", "0.1.0-preview.9")]
    [InlineData("0.1.0", "0.1.0-preview.99")]
    [InlineData("0.2.0-preview.1", "0.1.9")]
    [InlineData("1.0.0", "0.9.9")]
    public void FirstIsNewer(string newer, string older)
    {
        Assert.True(V(newer) > V(older));
        Assert.True(V(older) < V(newer));
    }

    [Fact]
    public void EqualVersionsCompareEqual() => Assert.Equal(0, V("v0.1.0-preview.6").CompareTo(V("0.1.0-preview.6+build")));

    [Fact]
    public void FormatsLikeATag() => Assert.Equal("0.1.0-preview.6", V("v0.1.0-preview.6").ToString());
}

public class UpdateFinderTests
{
    private const string Repo = "eis-datwood/Inklapse";
    private const string Digest = "sha256:c274b43a245cf698ffb579b32fb3bac3107a92d775eb36e2a20ead9b1066a898";

    private static string Release(string tag, string? assetName = null, string? url = null, bool draft = false, string digest = Digest)
    {
        assetName ??= $"Inklapse-{tag.TrimStart('v')}-win-x64.msi";
        url ??= $"https://github.com/{Repo}/releases/download/{tag}/{assetName}";
        return $$"""
        {"tag_name":"{{tag}}","draft":{{draft.ToString().ToLowerInvariant()}},"body":"notes for {{tag}}","html_url":"https://github.com/{{Repo}}/releases/tag/{{tag}}",
         "assets":[{"name":"readme.md","browser_download_url":"https://github.com/{{Repo}}/releases/download/{{tag}}/readme.md","size":5},
                   {"name":"{{assetName}}","browser_download_url":"{{url}}","size":1234,"digest":"{{digest}}"}]}
        """;
    }

    private static string Json(params string[] releases) => "[" + string.Join(",", releases) + "]";
    private static ReleaseVersion Current(string text) { ReleaseVersion.TryParse(text, out var v); return v; }

    [Fact]
    public void FindsTheNewestRelease()
    {
        var update = UpdateFinder.FindNewer(Current("0.1.0-preview.6"), Json(Release("v0.1.0-preview.7"), Release("v0.1.0-preview.9"), Release("v0.1.0-preview.8")), Repo);
        Assert.NotNull(update);
        Assert.Equal("v0.1.0-preview.9", update!.Tag);
        Assert.Equal("Inklapse-0.1.0-preview.9-win-x64.msi", update.AssetName);
        Assert.Equal(1234, update.Size);
        Assert.Equal("c274b43a245cf698ffb579b32fb3bac3107a92d775eb36e2a20ead9b1066a898", update.Sha256);
        Assert.Equal("notes for v0.1.0-preview.9", update.Notes);
    }

    [Fact]
    public void ReturnsNullWhenUpToDateOrNewer() =>
        Assert.Null(UpdateFinder.FindNewer(Current("0.1.0-preview.6"), Json(Release("v0.1.0-preview.6"), Release("v0.1.0-preview.5")), Repo));

    [Fact]
    public void IgnoresDrafts() =>
        Assert.Null(UpdateFinder.FindNewer(Current("0.1.0-preview.6"), Json(Release("v0.1.0-preview.7", draft: true)), Repo));

    [Fact]
    public void IgnoresReleasesWithoutAnInstaller() =>
        Assert.Null(UpdateFinder.FindNewer(Current("0.1.0-preview.6"), Json(Release("v0.1.0-preview.7", assetName: "notes.zip")), Repo));

    [Fact]
    public void RejectsDownloadsFromOtherLocations() =>
        Assert.Null(UpdateFinder.FindNewer(Current("0.1.0-preview.6"),
            Json(Release("v0.1.0-preview.7", url: "https://evil.example.com/Inklapse-0.1.0-preview.7-win-x64.msi")), Repo));

    [Fact]
    public void AFinalReleaseBeatsPreviews() =>
        Assert.Equal("v0.1.0", UpdateFinder.FindNewer(Current("0.1.0-preview.6"), Json(Release("v0.1.0-preview.7"), Release("v0.1.0")), Repo)!.Tag);

    [Fact]
    public void SkipsTagsThatAreNotVersions() =>
        Assert.Null(UpdateFinder.FindNewer(Current("0.1.0-preview.6"), Json(Release("nightly")), Repo));

    [Fact]
    public void ToleratesAMissingDigest()
    {
        var update = UpdateFinder.FindNewer(Current("0.1.0-preview.6"), Json(Release("v0.1.0-preview.7", digest: "")), Repo);
        Assert.NotNull(update);
        Assert.Null(update!.Sha256);
    }

    [Theory]
    [InlineData("sha256:ABCDEF0123456789ABCDEF0123456789ABCDEF0123456789ABCDEF0123456789", "abcdef0123456789abcdef0123456789abcdef0123456789abcdef0123456789")]
    [InlineData("sha1:abc", null)]
    [InlineData("sha256:xyz", null)]
    [InlineData(null, null)]
    public void ParsesDigests(string? digest, string? expected) => Assert.Equal(expected, UpdateFinder.ParseDigest(digest));

    [Fact]
    public void NonArrayJsonFindsNothing() => Assert.Null(UpdateFinder.FindNewer(Current("0.1.0"), "{}", Repo));
}
