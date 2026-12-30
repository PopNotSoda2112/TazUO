#nullable enable
using System.Linq;
using ClassicUO.Game.Managers;
using ClassicUO.Game.UI.Gumps;
using ClassicUO.IO;
using FluentAssertions;
using Xunit;

namespace ClassicUO.UnitTests.Game;

/// <summary>What the server marks on the world map</summary>
public class MapMarksTests
{
    private static readonly MapMark _chest = new(MapMarkKind.Treasure, 0x40001234, true, 1, 2222, 1111, "Treasure (level 3)", "One\nTwo", "Sosaria", "");
    private static readonly MapMark _quest = new(MapMarkKind.Quest, int.MinValue + 5, false, 0, 7000, 4000, "Letter from Zoë", "", "", "");
    private static readonly MapMark _shown = new(MapMarkKind.Party, 5, false, 1, 10, 20, "Camp", "", "Sosaria", "Wander");

    private readonly MapMarks _marks = new();

    [Fact]
    public void Read_ReplacesEverything()
    {
        Send([_chest, _quest, _shown], (1, 1234, 567));
        _marks.IsSupported.Should().BeTrue();
        _marks.Marks.Should().Equal(_chest, _quest, _shown);
        _marks.IsSpotShown(1, 1234, 567).Should().BeTrue();
        _marks.IsSpotShown(0, 1234, 567).Should().BeFalse();

        int version = _marks.Version;
        Send([]);
        _marks.Version.Should().BeGreaterThan(version);
        _marks.Marks.Should().BeEmpty();
        _marks.IsSpotShown(1, 1234, 567).Should().BeFalse();
    }

    [Fact]
    public void Find_FollowsAMarkThatMoved_AndNotAnothersOfTheSameNumber()
    {
        MapMark moved = _shown with { X = 99 };
        Send([_shown with { From = "Friend" }, moved]);
        _marks.Find(_shown).Should().Be(moved);
        _marks.Find(_chest).Should().BeNull();
    }

    [Fact]
    public void EveryKind_HasAFilterThatIsPartOfAll_AndIsCounted()
    {
        MapMark[] all = System.Enum.GetValues<MapMarkKind>().Select(kind => _chest with { Kind = kind }).ToArray();
        Send(all);

        foreach (MapMark mark in all)
        {
            (mark.Filter & MapFilters.All).Should().NotBe(MapFilters.None);
            _marks.Count(mark.Filter).Should().BePositive();
        }

        _marks.Count(MapFilters.Homes).Should().Be(2, "a house and a boat share a filter");
        _marks.Count(MapFilters.Towns).Should().Be(0);
    }

    [Fact]
    public void Target_KeepsWhatTheMarkSays()
    {
        MapTarget target = MapTarget.Of(_chest);
        (target.Name, target.Map, target.X, target.Y, target.Land).Should().Be(("Treasure (level 3)", 1, 2222, 1111, "Sosaria"));
        target.Mark.Should().BeSameAs(_chest);
        target.DescribeKind().Should().EndWith(", Sosaria");
    }

    [Fact]
    public void Clear_ForgetsTheServerToo()
    {
        Send([_chest], (1, 2, 3));
        _marks.Clear();
        _marks.IsSupported.Should().BeFalse();
        _marks.Marks.Should().BeEmpty();
        _marks.IsSpotShown(1, 2, 3).Should().BeFalse();
    }

    private void Send(MapMark[] marks, params (byte Map, ushort X, ushort Y)[] spots)
    {
        var writer = new StackDataWriter(256);
        writer.WriteUInt16BE((ushort)marks.Length);

        foreach (MapMark mark in marks)
        {
            writer.WriteUInt8((byte)mark.Kind);
            writer.WriteInt32BE(mark.Id);
            writer.WriteBool(mark.IsShown);
            writer.WriteUInt8((byte)mark.Map);
            writer.WriteUInt16BE((ushort)mark.X);
            writer.WriteUInt16BE((ushort)mark.Y);

            foreach (string text in new[] { mark.Name, mark.Note, mark.Land, mark.From })
                writer.WriteUnicodeBE(text);
        }

        writer.WriteUInt8((byte)spots.Length);

        foreach ((byte map, ushort x, ushort y) in spots)
        {
            writer.WriteUInt8(map);
            writer.WriteUInt16BE(x);
            writer.WriteUInt16BE(y);
        }

        var reader = new StackDataReader(writer.BufferWritten);
        _marks.Read(ref reader);
        reader.Remaining.Should().Be(0);
        writer.Dispose();
    }
}
