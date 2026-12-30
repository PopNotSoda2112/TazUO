#nullable enable
using ClassicUO.Configuration;
using ClassicUO.Game.UI;
using Microsoft.Xna.Framework;
using Xunit;

namespace ClassicUO.UnitTests.Game.UI;

public class SecondScreenTests
{
    [Theory]
    [InlineData(-400, false)]
    [InlineData(0, false)]
    [InlineData(7680 * 100 / 15, false)]
    [InlineData(SecondScreen.LEFT, true)]
    [InlineData(SecondScreen.LEFT - 300, true)]
    [InlineData(SecondScreen.LEFT + 3840, true)]
    public void TellsTheTwoWindowsApart(int x, bool isSecond) => Assert.Equal(isSecond, SecondScreen.Contains(x));

    [Fact]
    public void BoundsAreThoseOfTheSecondWindow()
    {
        SecondScreen.Size = new Point(900, 700);

        Assert.Equal(new Rectangle(SecondScreen.LEFT, 0, 900, 700), SecondScreen.BoundsAt(SecondScreen.LEFT + 50));
    }

    [Fact]
    public void AWindowThatWasNeverOpenedHasNoBounds()
    {
        var settings = new MapWindowSettings();
        Assert.Null(settings.GetBounds());

        settings.SetBounds(new Rectangle(-1440, 20, 800, 600));
        Assert.Equal(new Rectangle(-1440, 20, 800, 600), settings.GetBounds());
    }
}
