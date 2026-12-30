#nullable enable
using System.Collections.Generic;
using System.Linq;
using ClassicUO.Game.Managers;
using ClassicUO.Game.UI.Gumps;
using FluentAssertions;
using Microsoft.Xna.Framework;
using Xunit;
using static ClassicUO.Game.UI.Gumps.WorldMapGump;

namespace ClassicUO.UnitTests.Game;

/// <summary>The world map's own markers, its search, and the way to a target</summary>
public class MapMarkerTests
{
    private const string NOTE = "Ore, 50%\nask Mara / \"Vault\"";

    [Fact]
    public void AMarker_ComesBackFromItsFile_WithItsNoteAndIcon()
    {
        WMapMarker marker = Marker("Good ore");
        marker.Note = NOTE;
        marker.MarkerIconName = "pin-pick";

        string line = MapMarkerLine.Write(marker);
        line.Should().NotContain("\n");
        WMapMarker read = MapMarkerLine.Parse(line.Split(','));

        read.Note.Should().Be(NOTE);
        read.Name.Should().Be("Good ore");
        read.MarkerIconName.Should().Be("pin-pick");
        read.Color.Should().Be(Color.Red);
        read.ZoomIndex.Should().Be(3);
        (read.X, read.Y, read.MapId).Should().Be((1500, 1600, 1));
    }

    [Fact]
    public void AMarkerWithoutANote_IsWrittenAsBefore() =>
        MapMarkerLine.Write(Marker("Home")).Should().Be("1500,1600,1,Home,,red,3");

    [Fact]
    public void AnOldLine_HasNoNote()
    {
        WMapMarker read = MapMarkerLine.Parse("10,20,0,Home,,blue,5".Split(','));
        read.Note.Should().BeEmpty();
        read.ZoomIndex.Should().Be(5);
    }

    [Fact]
    public void AnOldNameWithAComma_StillLoads()
    {
        WMapMarker read = MapMarkerLine.Parse("10,20,0,Bank, west,,blue,3".Split(','));
        read.Name.Should().Be("Bank");
        read.Note.Should().BeEmpty();
    }

    [Fact]
    public void Saving_LeavesOtherLinesAlone()
    {
        WMapMarker home = Marker("Home"), ore = Marker("Ore"), shop = Marker("Shop"), better = Marker("Better ore");
        string other = "5,6,0,From another client,,blue,3";
        List<string> lines = ["not a marker, at all", MapMarkerLine.Write(home), MapMarkerLine.Write(ore), other];

        MapMarkerLine.Merge(lines, [home, ore], [home, better]);
        lines.Should().Equal("not a marker, at all", MapMarkerLine.Write(home), MapMarkerLine.Write(better), other);

        MapMarkerLine.Merge(lines, [home, better], [better, shop]);
        lines.Should().Contain([MapMarkerLine.Write(better), MapMarkerLine.Write(shop), other]);
        lines.Should().HaveCount(4).And.NotContain(MapMarkerLine.Write(home));

        MapMarkerLine.Merge(lines, [better, shop], [better]);
        lines.Should().HaveCount(3).And.NotContain(MapMarkerLine.Write(shop));
    }

    [Fact]
    public void Names_LoseWhatAMarkerFileCannotHold()
    {
        MapMarkerLine.CleanName(" Ore, iron\nand gold ").Should().Be("Ore iron and gold");
        MapMarkerLine.CleanName(new string('x', 90)).Should().HaveLength(MapMarkerLine.MAX_NAME);
        MapMarkerLine.CleanName(" , ").Should().BeEmpty();
    }

    [Fact]
    public void Search_PutsNamesThatStartWithTheTextFirst()
    {
        MapTarget[] targets = [Target("Fort of Dawnbrit"), Target("City of Britain"), Target("Britain Mines"), Target("Yew")];

        MapSearch.Find(" brit ", targets, 10).Select(target => target.Name)
            .Should().Equal("Britain Mines", "City of Britain", "Fort of Dawnbrit");
        MapSearch.Find("brit", targets, 1).Should().ContainSingle();
        MapSearch.Find("doom", targets, 10).Should().BeEmpty();
        MapSearch.Find("", targets, 10).Should().HaveCount(4);
    }

    [Theory]
    [InlineData(10, 0, 0)]
    [InlineData(10, 9, 1)]
    [InlineData(0, 10, 2)]
    [InlineData(-10, 1, 4)]
    [InlineData(0, -10, 6)]
    [InlineData(10, -10, 7)]
    public void Directions_GoClockwiseFromEast(int offsetX, int offsetY, int direction) =>
        MapTarget.DirectionOf(offsetX, offsetY).Should().Be(direction);

    [Theory]
    [InlineData(5, -5, true)]
    [InlineData(6, 0, false)]
    [InlineData(0, -40, false)]
    public void Arriving_TakesAFewTiles(int offsetX, int offsetY, bool hasArrived) =>
        MapWaypoint.HasArrived(offsetX, offsetY).Should().Be(hasArrived);

    [Theory]
    [InlineData(null, true)]
    [InlineData("", true)]
    [InlineData("pin-star", true)]
    [InlineData("exit", false)]
    public void OwnSymbols_AreToldFromIconFiles(string? name, bool isPin) => MapPlaceIcons.IsPin(name).Should().Be(isPin);

    [Fact]
    public void EverySymbol_HasItsPicture()
    {
        string[] pictures = typeof(ClassicUO.Assets.TrueTypeLoader).Assembly.GetManifestResourceNames();

        foreach (string pin in MapPlaceIcons.Pins.Where(pin => pin.Length > 0))
            pictures.Should().Contain(name => name.EndsWith($"mapplace-{pin}.png"));
    }

    private static MapTarget Target(string name) => new(name, 0, 1, 1);

    private static WMapMarker Marker(string name) => new()
    {
        Name = name,
        X = 1500,
        Y = 1600,
        MapId = 1,
        ColorName = "red",
        Color = Color.Red,
        MarkerIconName = string.Empty,
        ZoomIndex = 3
    };
}
