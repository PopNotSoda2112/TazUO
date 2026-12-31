#nullable enable
using ClassicUO.Game.UI.Gumps;
using Xunit;

namespace ClassicUO.UnitTests.Game
{
    public class BuffTimeTests
    {
        [Theory]
        [InlineData(0, "0")]
        [InlineData(59, "59")]
        [InlineData(60, "1:00")]
        [InlineData(1805, "30:05")]
        [InlineData(3599, "59:59")]
        [InlineData(3600, "1:00:00")]
        [InlineData(4008, "1:06:48")]
        public void FormatRemaining_UsesTheShortestForm(int seconds, string expected) =>
            Assert.Equal(expected, CoolDownBar.FormatRemaining(seconds));
    }
}
