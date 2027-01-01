using ClassicUO.Game.UI.Controls;
using FluentAssertions;
using Microsoft.Xna.Framework;
using Xunit;

namespace ClassicUO.UnitTests.Game.UI;

public class ItemPictureTests
{
    [Fact]
    public void Fit_CentresASmallPicture_WithoutEnlargingIt() =>
        ItemPicture.Fit(20, 10, 44, 40, 1.0).Should().Be(new Rectangle(12, 15, 20, 10));

    [Fact]
    public void Fit_ShrinksATallPicture_AndKeepsItsShape() =>
        ItemPicture.Fit(44, 160, 44, 40, 1.0).Should().Be(new Rectangle(16, 0, 11, 40));

    [Fact]
    public void Fit_NeverDisappears() =>
        ItemPicture.Fit(500, 1, 44, 40, 1.0).Height.Should().Be(1);

    [Theory]
    [InlineData("itempicture 1 2 44 40 3568")]
    [InlineData("itempicture 1 2 0 40 3568 0")]
    [InlineData("itempicture 1 2 44 40 99999 0")]
    [InlineData("itempicture 1 x 44 40 3568 0")]
    public void Create_RefusesAWrongCommand(string layout) => ItemPicture.Create([.. layout.Split(' ')]).Should().BeNull();
}
