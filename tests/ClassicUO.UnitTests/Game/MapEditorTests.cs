#nullable enable
using System.IO;
using ClassicUO.Game.Managers.MapEditing;
using ClassicUO.Game.UI.MyraWindows.Widgets.WorldEditor;
using ClassicUO.IO;
using FluentAssertions;
using Microsoft.Xna.Framework;
using Xunit;

namespace ClassicUO.UnitTests.Game;

/// <summary>The client's side of the server's world editor</summary>
public class MapEditorTests
{
    private const int ANCHOR_X = 1500;
    private const int ANCHOR_Y = 1600;

    private static readonly Point _anchorMiddle = new(640, 360);

    [Theory]
    [InlineData(0, 0, 0)]
    [InlineData(5, -3, 0)]
    [InlineData(-7, 4, 20)]
    [InlineData(2, 9, -45)]
    [InlineData(-6, -6, 127)]
    public void TileAt_FindsTheTileDrawnThereAtThatHeight(int acrossX, int acrossY, int z)
    {
        var middle = new Point(_anchorMiddle.X + (acrossX - acrossY) * 22, _anchorMiddle.Y + (acrossX + acrossY) * 22 - z * 4);
        var expected = new Point(ANCHOR_X + acrossX, ANCHOR_Y + acrossY);

        foreach (Point nudge in new[] { Point.Zero, new Point(20, 0), new Point(-20, 0), new Point(0, 20), new Point(0, -20), new Point(10, 10) })
            IsometricPlane.TileAt(middle + nudge, ANCHOR_X, ANCHOR_Y, _anchorMiddle, z).Should().Be(expected, "of a nudge of {0}", nudge);
    }

    [Theory]
    [InlineData("", true)]
    [InlineData("chair", true)]
    [InlineData("CHAIR wood", true)]
    [InlineData("chair stone", false)]
    [InlineData("2903", true)]
    [InlineData("0xB57", true)]
    [InlineData("0x0b57", true)]
    [InlineData("290", false)]
    [InlineData("0x", false)]
    [InlineData("0xchair", false)]
    public void Matches_FindsByNameOrNumber(string search, bool found) =>
        TilePicker.Matches(0x0B57, "wooden chair", search).Should().Be(found);

    [Fact]
    public void Matches_ATileWithoutAName_OnlyByNumber()
    {
        TilePicker.Matches(5, null, "chair").Should().BeFalse();
        TilePicker.Matches(5, null, "5").Should().BeTrue();
    }

    [Fact]
    public void Write_IsWhatTheServerReads()
    {
        var writer = new StackDataWriter(MapStatic.PACKET_LENGTH);
        new MapStatic(0x1234, 0x0567, -10, 0x0E77, 0x0121).Write(ref writer);

        writer.BufferWritten.ToArray().Should().Equal(0x12, 0x34, 0x05, 0x67, 0xF6, 0x0E, 0x77, 0x01, 0x21);
        writer.Dispose();
    }

    [Fact]
    public void Sets_AreKept_WithTheirNames()
    {
        string path = Path.Combine(Path.GetTempPath(), Path.GetRandomFileName());

        try
        {
            var first = new TileFavourites(path);
            TileList tiles = first.Objects;
            TileSet set = tiles.AddSet("grün & Dan's <mix>/2")!;
            tiles.AddSet("GRÜN & dan's <mix>/2").Should().BeNull("only the capitals differ");
            tiles.ToggleInSet(set, 7);
            tiles.ToggleInSet(set, 8);
            tiles.ToggleInSet(set, 7);
            TileSet other = tiles.AddSet("other")!;
            tiles.RenameSet(other, set.Name).Should().BeFalse();
            tiles.RenameSet(other, "Other").Should().BeTrue();

            TileFavourites again = new(path);
            again.Ground.Sets.Should().BeEmpty();
            again.Objects.Sets.Should().HaveCount(2);
            again.Objects.Sets[0].Name.Should().Be(set.Name);
            again.Objects.Sets[0].Tiles.Should().Equal(8);
            again.Objects.Sets[1].Name.Should().Be("Other");

            // Another client adds one tile and one set, and deletes the second
            again.Objects.ToggleInSet(again.Objects.Sets[0], 9);
            again.Objects.RemoveSet(again.Objects.Sets[1]);
            again.Objects.AddSet("third");
            first.Reload();
            tiles.Sets.Should().HaveCount(2);
            tiles.Sets[0].Should().BeSameAs(set, "a tool may hold it");
            set.Tiles.Should().Equal(8, 9);
            tiles.HasSet(other).Should().BeFalse();

            var choice = new TileChoice(0, set);
            tiles.RemoveSet(set);
            choice.IsEmpty.Should().BeTrue("a tool that still holds a deleted set must not go on using it");
            new TileFavourites(path).Objects.Sets.Should().ContainSingle();
        }
        finally
        {
            foreach (string file in Directory.GetFiles(Path.GetTempPath(), Path.GetFileName(path) + "*"))
                File.Delete(file);
        }
    }

    [Theory]
    [InlineData("Forest floor 2", true)]
    [InlineData("été", true)]
    [InlineData("", false)]
    [InlineData("say \"grass\"", false)]
    [InlineData("a\\b", false)]
    [InlineData("tab\there", false)]
    [InlineData("tree 🌲", false)]
    [InlineData("a name that is longer than thirty", false)]
    public void IsValidName_KeepsToWhatTheFileCanHold(string name, bool valid) => TileSet.IsValidName(name).Should().Be(valid);

    [Fact]
    public void Favourites_AreKept_AndTheLastUsedComeFirst()
    {
        string path = Path.Combine(Path.GetTempPath(), Path.GetRandomFileName());

        try
        {
            var favourites = new TileFavourites(path).Objects;
            favourites.Toggle(7).Should().BeTrue();
            favourites.Toggle(8).Should().BeTrue();
            favourites.Toggle(7).Should().BeFalse();

            for (ushort graphic = 1; graphic <= TileList.MAX_RECENT + 5; graphic++)
                favourites.Use(graphic);

            favourites.Use(30);

            TileList again = new TileFavourites(path).Objects;
            new TileFavourites(path).Ground.Recent.Should().BeEmpty();
            again.Favourites.Should().Equal(8);
            again.Recent.Should().HaveCount(TileList.MAX_RECENT).And.OnlyHaveUniqueItems();
            again.Recent[0].Should().Be(30);
        }
        finally
        {
            foreach (string file in Directory.GetFiles(Path.GetTempPath(), Path.GetFileName(path) + "*"))
                File.Delete(file);
        }
    }
}
