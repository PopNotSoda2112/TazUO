using System.Linq;
using ClassicUO.Game.Data;
using ClassicUO.Game.Managers;
using ClassicUO.Game.UI.Controls;
using FluentAssertions;
using Xunit;

namespace ClassicUO.UnitTests.Game;

public class HouseStylesTests
{
    // Without a language file, a text is its own key
    private const string FULL = "house_designer_full_walls", WINDOWS = "house_designer_windows";

    private static CustomHouseWallCategory Walls(params (string Name, ushort First, ushort Window)[] walls)
    {
        var category = new CustomHouseWallCategory();

        foreach ((string name, ushort first, ushort window) in walls)
        {
            var wall = new CustomHouseWall { Name = name };
            wall.Graphics[0] = wall.WindowGraphics[0] = first;
            wall.Graphics[1] = first;
            wall.WindowGraphics[1] = window == 0 ? first : window;
            category.Items.Add(wall);
        }

        return category;
    }

    [Fact]
    public void Walls_AreNamedAfterTheirMaterial_WithWindowsUnderTheWallsTheyGoWith()
    {
        HouseStyle style = HouseStyles.OfWalls([Walls(("Dark Wood Standard Walls", 10, 14), ("Dark Wood Half Walls", 18, 0))]).Single();

        style.Name.Should().Be("Dark wood");
        style.Rows.Select(row => row.Label).Should().Equal(FULL, WINDOWS, "Half walls");
        style.Rows[1].Pieces.Should().Equal(new HousePiece(14));
        style.Rows[2].Pieces.Should().HaveCount(2);
    }

    [Theory]
    [InlineData("Fieldstone Standard Walls", "Fieldstone")]
    [InlineData("Laquered Panel Standard Walls", "Lacquered panel")]
    [InlineData("light Plaster Elf Wall 1", "Light plaster elf wall")]
    [InlineData("Crystal Walls 1", "Crystal")]
    [InlineData("White Marble Plain Roof Edging\\", "White marble plain roof edging")]
    [InlineData("Walls", "Walls")]
    [InlineData("", "")]
    public void Walls_HaveTidyNames(string name, string expected) =>
        HouseStyles.OfWalls([Walls((name, 1, 0))]).Single().Name.Should().Be(expected);

    [Fact]
    public void Walls_WithNothingInCommon_TakeTheFirstName()
    {
        HouseStyle style = HouseStyles.OfWalls([Walls(("Hide Standard Walls", 1, 0), ("Woven Short Walls", 2, 0))]).Single();

        style.Name.Should().Be("Hide");
        style.Rows.Select(row => row.Label).Should().Equal(FULL, "Woven short walls");
    }

    [Theory]
    [InlineData("Plaster Standard Walls - Dark", FULL + " - dark")]
    [InlineData("Plaster Walls 2", FULL)]
    [InlineData("Plaster Standard Quarter Walls", "Quarter walls")]
    [InlineData("Plaster and Mortar Ruins", "Plaster and mortar ruins")]
    public void Walls_HaveClearRowLabels(string name, string expected) =>
        HouseStyles.OfWalls([Walls(("Plaster Half Walls", 1, 0), (name, 2, 0))]).Single().Rows[1].Label.Should().Be(expected);

    [Fact]
    public void StylesWithTheSameName_AreNumbered() =>
        HouseStyles.OfFloors([new CustomHouseFloor { Name = "Wood Floor 1" }, new CustomHouseFloor { Name = "Pond" }, new CustomHouseFloor { Name = "Wood Floor 2" }])
            .Select(style => style.Name).Should().Equal("Wood floor 1", "Pond", "Wood floor 2");

    [Fact]
    public void Styles_KeepTheirPlace_EvenWithoutPieces() =>
        HouseStyles.OfFloors([new CustomHouseFloor { Name = "Empty" }, new CustomHouseFloor { Name = "Pond" }]).Should().HaveCount(2);

    [Fact]
    public void Doors_AreSplitByTheWayTheWallRuns()
    {
        var door = new CustomHouseDoor { Name = "Elvan Moon Door", Graphics = [1, 0, 3, 4, 5, 6, 7, 8] };

        HouseStyle style = HouseStyles.OfDoors([door]).Single();

        style.Name.Should().Be("Elven moon door");
        style.Rows[0].Pieces.Select(piece => (int)piece.Graphic).Should().Equal(1, 3, 4);
        style.Rows[1].Pieces.Should().HaveCount(4);
    }

    [Fact]
    public void Stairs_OfferWholeStaircases_AndSingleSteps()
    {
        var stair = new CustomHouseStair { Name = "Dark Wood", Graphics = [1, 2, 3, 4, 5, 6, 7, 8, 9] };

        HouseStyle style = HouseStyles.OfStairs([stair]).Single();

        style.Rows[0].Pieces.Should().OnlyContain(piece => piece.Count == 10);
        style.Rows[1].Pieces.Should().OnlyContain(piece => piece.Count == 1);
        style.Rows[0].Pieces.Should().Equal(new HousePiece(6, true), new HousePiece(7, true), new HousePiece(8, true), new HousePiece(9, true));
        style.Rows[1].Pieces.Should().Equal(new HousePiece(1), new HousePiece(2), new HousePiece(3), new HousePiece(4), new HousePiece(5), new HousePiece(6));
    }

    private static HousePieceRow Row(string label, int pieces) => new(label, [.. Enumerable.Range(1, pieces).Select(i => new HousePiece((ushort)i))]);

    [Theory]
    [InlineData(432, 5, 1, 8)]
    [InlineData(700, 5, 1, 13)]
    [InlineData(868, 5, 2, 8)]
    [InlineData(1400, 2, 2, 8)]
    [InlineData(1400, 1, 1, 26)]
    [InlineData(432, 0, 1, 8)]
    public void Pieces_GoSideBySide_WhenThereIsRoom(int width, int rows, int columns, int perLine) =>
        HousePieceLayout.For(rows, width).Should().Be(new HousePieceLayout(columns, perLine));

    [Fact]
    public void Pieces_NeverOverlap_OrLeaveTheWindow()
    {
        HousePieceRow[] rows = [Row("Full walls", 8), Row("Windows", 2), Row("", 16), Row("Half walls", 11), Row("", 3)];

        for (int width = 432; width < 2000; width += 37)
        {
            var boxes = HousePieceLayout.For(rows.Length, width).Place(rows, 84).SelectMany(place => place.Pieces).ToList();

            boxes.Should().HaveCount(40);
            boxes.Should().OnlyContain(box => box.Left >= 0 && box.Right <= width);
            boxes.SelectMany((box, i) => boxes.Skip(i + 1).Where(other => other.Intersects(box))).Should().BeEmpty();
        }
    }

    [Theory]
    [InlineData(0, 0, 25, 0)]
    [InlineData(0, 300, 325, 125)]
    [InlineData(400, 300, 325, 300)]
    [InlineData(200, 300, 325, 200)]
    [InlineData(0, 300, 900, 300)]
    public void Lists_ScrollJustFarEnough(int scroll, int top, int bottom, int expected) =>
        SmoothScrollArea.ScrollToShow(scroll, 200, top, bottom).Should().Be(expected);
}
