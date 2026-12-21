using DPIPilot.Core.Updates;
using Xunit;

namespace DPIPilot.Tests;

public class UpdateTests
{
    [Theory]
    [InlineData("0.2.3", "0.2.3rc3")]
    [InlineData("0.2.4rc1", "0.2.3")]
    [InlineData("0.2.3rc4", "0.2.3rc3")]
    [InlineData("v1.1.0", "1.0.9")]
    [InlineData("1.0.10", "1.0.9")]
    public void Newer_tags_are_detected(string newer, string older)
    {
        Assert.True(VersionTag.IsNewer(newer, older));
        Assert.False(VersionTag.IsNewer(older, newer));
    }

    [Fact]
    public void Same_version_is_not_newer() => Assert.False(VersionTag.IsNewer("0.2.3rc3", "0.2.3rc3"));
}
