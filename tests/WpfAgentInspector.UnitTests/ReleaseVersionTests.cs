using WpfAgentInspector.Server.Updates;

namespace WpfAgentInspector.UnitTests;

public sealed class ReleaseVersionTests
{
    [Theory]
    [InlineData("1.2.3", 1, 2, 3, "")]
    [InlineData("v0.10.0-rc.1", 0, 10, 0, "rc.1")]
    [InlineData("2.0.0-alpha.0.5+abcdef", 2, 0, 0, "alpha.0.5")]
    public void TryParse_ReadsTheParts(string text, int major, int minor, int patch, string prerelease)
    {
        Assert.True(ReleaseVersion.TryParse(text, out var version));
        Assert.Equal(new ReleaseVersion(major, minor, patch, prerelease), version);
    }

    [Theory]
    [InlineData("")]
    [InlineData("1.2")]
    [InlineData("1.2.3.4")]
    [InlineData("a.b.c")]
    public void TryParse_RejectsWhatIsNotSemver(string text) => Assert.False(ReleaseVersion.TryParse(text, out _));

    [Theory]
    [InlineData("1.0.1", "1.0.0")]
    [InlineData("1.1.0", "1.0.9")]
    [InlineData("2.0.0", "1.9.9")]
    [InlineData("1.0.0", "1.0.0-rc.1")]
    [InlineData("1.0.0-rc.2", "1.0.0-rc.1")]
    [InlineData("1.0.0-rc.10", "1.0.0-rc.9")]
    [InlineData("1.0.0-beta", "1.0.0-alpha")]
    public void IsNewerThan_OrdersBySemver(string newer, string older)
    {
        Assert.True(ReleaseVersion.TryParse(newer, out var left));
        Assert.True(ReleaseVersion.TryParse(older, out var right));
        Assert.True(left.IsNewerThan(right));
        Assert.False(right.IsNewerThan(left));
    }

    [Fact]
    public void ToString_RendersThePrerelease()
    {
        Assert.Equal("1.2.3-rc.1", new ReleaseVersion(1, 2, 3, "rc.1").ToString());
        Assert.Equal("1.2.3", new ReleaseVersion(1, 2, 3, string.Empty).ToString());
    }
}
