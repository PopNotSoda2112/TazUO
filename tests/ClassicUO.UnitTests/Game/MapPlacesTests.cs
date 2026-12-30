#nullable enable
using System.Collections.Generic;
using System.Linq;
using ClassicUO.Game.Managers;
using ClassicUO.Game.UI.Gumps;
using ClassicUO.IO;
using FluentAssertions;
using Microsoft.Xna.Framework;
using Xunit;

namespace ClassicUO.UnitTests.Game;

/// <summary>The world map's discovered places, as the server sends them</summary>
public class MapPlacesTests
{
    private const byte UNKNOWN = 255;
    private const sbyte NO_DIFFICULTY = -100;

    private readonly MapPlaces _places = new();

    [Fact]
    public void Everything_ReplacesWhatWasKnown_WithoutAnnouncingIt()
    {
        Send(true, new Sent(7, MapPlaceKind.Town, "City of Britain", IsNews: true)).Should().BeEmpty();
        _places.IsSupported.Should().BeTrue();

        Send(true, new Sent(9, MapPlaceKind.Cave, "Britain Mines", IsNews: true)).Should().BeEmpty();
        _places.Places.Select(place => place.Name).Should().Equal("Britain Mines");
    }

    [Fact]
    public void News_AddsToWhatWasKnown_AndAnnouncesOnlyWhatTheServerSays()
    {
        Send(true, new Sent(7, MapPlaceKind.Town, "City of Britain"));
        List<MapPlace> news = Send(false,
            new Sent(20, MapPlaceKind.Town, "City of Lodoria", IsNews: true),
            new Sent(21, MapPlaceKind.Bank, "Locked Vault Bank"));

        news.Select(place => place.Name).Should().Equal("City of Lodoria");
        _places.Places.Should().HaveCount(3);
        _places.Places[^1].Kind.Should().Be(MapPlaceKind.Town, "towns are drawn on top");
        _places.CountKnown(MapFilters.Towns).Should().Be(2);
        _places.CountKnown(MapFilters.Services).Should().Be(1);
        _places.CountAll(MapFilters.Services).Should().Be(5 + 6 + 7, "banks, healers and stables share a filter");
    }

    [Fact]
    public void AHint_BecomesThePlaceOnceItIsFound()
    {
        Send(false, new Sent(3, (MapPlaceKind)UNKNOWN, ""));
        MapPlace hint = _places.Places.Single();
        hint.Filter.Should().Be(MapFilters.Unexplored);
        hint.Name.Should().BeEmpty();
        hint.Label.Should().NotBeEmpty();
        _places.CountAll(MapFilters.Unexplored).Should().Be(0, "how many there are is the server's secret");

        Send(false, new Sent(3, MapPlaceKind.Dungeon, "Dungeon Doom", 0, true));
        _places.Places.Single().Label.Should().StartWith("Dungeon Doom (");
        _places.CountKnown(MapFilters.Unexplored).Should().Be(0);
    }

    [Fact]
    public void Spots_KeepTheirMapsAndCoordinates()
    {
        Send(false, new Sent(3, MapPlaceKind.Dungeon, "Dungeon Doom"));
        _places.Places.Single().Spots.Should().Equal(new MapPlaceSpot(1, 1623, 2562, "Sosaria"), new MapPlaceSpot(0, 40, 60000, "Luna"));
    }

    [Fact]
    public void Clear_ForgetsTheServerToo()
    {
        Send(true, new Sent(7, MapPlaceKind.Town, "City of Britain"));
        _places.Clear();

        _places.IsSupported.Should().BeFalse();
        _places.Places.Should().BeEmpty();
        _places.CountAll(MapFilters.Towns).Should().Be(0);
    }

    [Fact]
    public void EveryKind_HasAFilterThatIsPartOfAll()
    {
        foreach (MapPlaceKind kind in System.Enum.GetValues<MapPlaceKind>())
            (MapPlace.FilterOf(kind) & MapFilters.All).Should().NotBe(MapFilters.None);
    }

    [Theory]
    [InlineData(-5, 0f)]
    [InlineData(150, 0.5f)]
    [InlineData(1500, 1f)]
    [InlineData(3500, 1f)]
    [InlineData(3950, 0.5f)]
    [InlineData(9000, 0f)]
    public void Banner_FadesInAndOut(long elapsed, float visibility) =>
        MapDiscoveryBanner.Visibility(elapsed).Should().BeApproximately(visibility, 0.01f);

    [Fact]
    public void Names_AreLeftOutWhereTheyWouldCoverAnother()
    {
        List<Rectangle> taken = [];
        MapLabels.TryTake(taken, new Rectangle(0, 0, 100, 16)).Should().BeTrue();
        MapLabels.TryTake(taken, new Rectangle(90, 10, 100, 16)).Should().BeFalse();
        MapLabels.TryTake(taken, new Rectangle(0, 16, 100, 16)).Should().BeTrue("they only touch");
        taken.Should().HaveCount(2);
    }

    [Fact]
    public void ANamesSlashes_AreNotCommands() => MapLabels.Escape("/cd ore/ingots").Should().Be("//cd ore//ingots");

    [Theory]
    [InlineData(0, -1, 5, 4)]
    [InlineData(4, 1, 5, 0)]
    [InlineData(-1, -1, 5, 0)]
    public void Fonts_GoRound(int index, int step, int count, int next) =>
        MapLabels.NextIndex(index, step, count).Should().Be(next, "a font that is gone starts at the first");

    private List<MapPlace> Send(bool isEverything, params Sent[] places)
    {
        var writer = new StackDataWriter(256);
        writer.WriteBool(isEverything);

        for (ushort total = 1; total <= 9; total++)
            writer.WriteUInt16BE(total);

        writer.WriteUInt16BE((ushort)places.Length);

        foreach (Sent place in places)
        {
            writer.WriteUInt16BE(place.Index);
            writer.WriteUInt8((byte)place.Kind);
            writer.WriteInt8(place.Difficulty);
            writer.WriteBool(place.IsNews);
            writer.WriteUInt8((byte)place.Name.Length);

            if (place.Name.Length > 0)
                writer.WriteASCII(place.Name, place.Name.Length);

            writer.WriteUInt8(2);
            writer.WriteUInt8(1);
            writer.WriteUInt16BE(1623);
            writer.WriteUInt16BE(2562);
            writer.WriteUInt8(7);
            writer.WriteASCII("Sosaria", 7);
            writer.WriteUInt8(0);
            writer.WriteUInt16BE(40);
            writer.WriteUInt16BE(60000);
            writer.WriteUInt8(4);
            writer.WriteASCII("Luna", 4);
        }

        var reader = new StackDataReader(writer.BufferWritten);
        List<MapPlace> news = _places.Read(ref reader);
        reader.Remaining.Should().Be(0);
        writer.Dispose();

        return news;
    }

    private readonly record struct Sent(
        ushort Index,
        MapPlaceKind Kind,
        string Name,
        sbyte Difficulty = NO_DIFFICULTY,
        bool IsNews = false
    );
}
