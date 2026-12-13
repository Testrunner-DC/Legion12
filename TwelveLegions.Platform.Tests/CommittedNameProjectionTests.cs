using TwelveLegions.Server;
using Xunit;

namespace TwelveLegions.Platform.Tests;

public sealed class CommittedNameProjectionTests
{
    [Theory]
    [InlineData("Ａ-dＭin玩家", "*-****玩家")]
    [InlineData("小將😀", "小將😀")]
    [InlineData("𠀀官·方a", "𠀀*·*a")]
    [InlineData("👩‍💻客服", "👩‍💻**")]
    [InlineData("á系统", "á**")]
    [InlineData("gmGM", "****")]
    public void MaskUsesOriginalTextElementPositions(string raw, string expected)
    {
        Assert.Equal(expected, L12UsernamePolicy.PublicName(raw));
        Assert.Equal(raw != expected, L12UsernamePolicy.RequiresChange(raw));
    }
}
