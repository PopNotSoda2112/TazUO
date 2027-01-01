using System.Linq;
using ClassicUO.Assets;
using ClassicUO.Game.UI.Controls;
using FluentAssertions;
using Microsoft.Xna.Framework;
using Xunit;

namespace ClassicUO.UnitTests.Game.UI;

public class HousePictureTests
{
    private const uint RED = 0xFF0000FF;
    private const uint BLUE = 0xFFFF0000;

    [Fact]
    public void Create_ReadsThePlaceAndTheHouse()
    {
        HousePicture picture = HousePicture.Create([.. "housepicture 492 56 366 236 126".Split(' ')]);

        picture.Should().NotBeNull();
        new Rectangle(picture.X, picture.Y, picture.Width, picture.Height).Should().Be(new Rectangle(492, 56, 366, 236));
        picture.Multi.Should().Be(126);
    }

    [Theory]
    [InlineData("housepicture 1 2 44 40")]
    [InlineData("housepicture 1 2 0 40 126")]
    [InlineData("housepicture 1 2 44 -1 126")]
    [InlineData("housepicture 1 2 44 40 8704")]
    [InlineData("housepicture 1 2 44 40 x")]
    public void Create_RefusesAWrongCommand(string layout) =>
        HousePicture.Create([.. layout.Split(' ')]).Should().BeNull();

    [Fact]
    public void Compose_PutsPiecesWhereTheyStand()
    {
        HousePicture.Picture picture = HousePicture.Compose(
            [new MultiInfo { ID = 1 }, new MultiInfo { ID = 2, X = 1, Z = 2 }],
            id => Block(id == 1 ? RED : BLUE, 44, 44),
            500,
            500
        );

        (picture.Width, picture.Height).Should().Be((66, 58));
        picture.Pixels[0].Should().Be(RED);
        picture.Pixels[14 * 66 + 22].Should().Be(BLUE, "the later piece goes over the earlier one");
        picture.Pixels[13 * 66 + 22].Should().Be(RED);
        picture.Pixels[65].Should().Be(0u);
    }

    [Fact]
    public void Compose_ShrinksToTheBoxAndKeepsTheShape()
    {
        HousePicture.Picture picture = HousePicture.Compose([new MultiInfo { ID = 1 }], _ => Block(RED, 100, 50), 20, 40);

        (picture.Width, picture.Height).Should().Be((20, 10));
        picture.Pixels.Should().OnlyContain(pixel => pixel == RED);
    }

    [Fact]
    public void Compose_LeavesOutEmptySpaceAndMissingArt()
    {
        HousePicture.Picture art = Block(0, 10, 10);
        art.Pixels[34] = RED;

        HousePicture.Picture picture = HousePicture.Compose(
            [new MultiInfo { ID = 1 }, new MultiInfo { ID = 2, X = 9 }],
            id => id == 1 ? art : default,
            50,
            50
        );

        (picture.Width, picture.Height).Should().Be((1, 1));
        HousePicture.Compose([], _ => art, 50, 50).Width.Should().Be(0);
    }

    private static HousePicture.Picture Block(uint colour, int width, int height) =>
        new([.. Enumerable.Repeat(colour, width * height)], width, height);
}
