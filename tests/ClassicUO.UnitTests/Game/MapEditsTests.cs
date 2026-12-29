#nullable enable
using System;
using System.Buffers.Binary;
using System.Linq;
using System.Runtime.InteropServices;
using ClassicUO.Assets;
using ClassicUO.Game.Managers;
using ClassicUO.IO;
using FluentAssertions;
using Xunit;

namespace ClassicUO.UnitTests.Game;

/// <summary>Pieces of the map that the server's world editor changes</summary>
public class MapEditsTests
{
    private const int MAP = 1;
    private const int BLOCK = 3;

    private readonly MapBlockOverrides _overrides = new();
    private readonly MemoryFileReader _file = new(new byte[4096]);

    [Fact]
    public void Set_ReplacesTheBlockForEveryReader()
    {
        IndexMap[] index = Index();

        _overrides.Set(index, MAP, BLOCK, Land(0x1234, -5), Static(0x0E77, 2, 7, -10, 33)).Should().BeTrue();

        ref IndexMap block = ref index[BLOCK];
        block.MapAddress.Should().NotBe(0, "some readers take 0 for an empty block");
        block.StaticAddress.Should().NotBe(0);
        MapCells cell = block.MapFile.ReadAt<MapBlock>((long)block.MapAddress).Cells[63];
        cell.TileID.Should().Be(0x1234);
        cell.Z.Should().Be(-5);
        block.StaticCount.Should().Be(1);
        StaticsBlock item = block.StaticFile.ReadAt<StaticsBlock>((long)block.StaticAddress);
        (item.Color, item.X, item.Y, item.Z, item.Hue).Should().Be((0x0E77, 2, 7, -10, 33));
        index[BLOCK + 1].MapFile.Should().BeSameAs(_file);
    }

    [Fact]
    public void Set_BeforeTheMapIsLoaded_ShowsWhenItLoads()
    {
        _overrides.Set(null, MAP, BLOCK, Land(1, 0), Static(5, 0, 0, 0, 0)).Should().BeTrue();
        IndexMap[] other = Index(), index = Index();

        _overrides.OnIndexLoaded(other, MAP + 1);
        _overrides.OnIndexLoaded(index, MAP);

        other[BLOCK].MapFile.Should().BeSameAs(_file);
        index[BLOCK].StaticCount.Should().Be(1);
    }

    [Fact]
    public void Clear_GoesBackToTheFiles()
    {
        IndexMap[] index = Index();
        _overrides.Set(index, MAP, BLOCK, Land(1, 0), Static(5, 0, 0, 0, 0));
        _overrides.Set(index, MAP, BLOCK, Land(2, 0), []);

        _overrides.Clear([null!, index]);

        index[BLOCK].Should().Be(Index()[BLOCK]);
        _overrides.Any(MAP).Should().BeFalse();
    }

    [Fact]
    public void Set_RefusesWhatMakesNoSense()
    {
        IndexMap[] index = Index();

        _overrides.Set(index, MAP, index.Length, Land(1, 0), []).Should().BeFalse();
        _overrides.Set(index, MAP, -1, Land(1, 0), []).Should().BeFalse();
        _overrides.Set(index, MAP, BLOCK, new byte[191], []).Should().BeFalse();
        _overrides.Set(index, MAP, BLOCK, Land(1, 0), new byte[8]).Should().BeFalse();
        _overrides.Set(index, MAP, BLOCK, Land(1, 0), new byte[1025 * 7]).Should().BeFalse();
        _overrides.Any(MAP).Should().BeFalse();
        _overrides.Changes.Should().Be(0);

        _overrides.Set(index, MAP, BLOCK, Land(1, 0), []);
        _overrides.Changes.Should().Be(1);
    }

    [Fact]
    public void MemoryFileReader_PastTheEnd_GivesZeros()
    {
        var reader = new MemoryFileReader([1, 2, 3, 4, 5]);

        reader.ReadAt<int>(3).Should().Be(0x0504);
        reader.ReadAt<int>(100).Should().Be(0);
        reader.ReadAt<int>(-1).Should().Be(0);
    }

    [Fact]
    public void TryParse_ReadsAPacketAndRefusesAShortOne()
    {
        byte[] statics = Static(0x0E77, 1, 1, 0, 0).Concat(Static(0x0E78, 1, 1, 5, 0)).ToArray();
        byte[] packet = new byte[1 + 4 + 192 + 2 + statics.Length];
        packet[0] = MAP;
        BinaryPrimitives.WriteInt32BigEndian(packet.AsSpan(1), 70000);
        Land(9, 9).CopyTo(packet.AsSpan(5));
        BinaryPrimitives.WriteUInt16BigEndian(packet.AsSpan(197), 2);
        statics.CopyTo(packet.AsSpan(199));

        var p = new StackDataReader(packet);
        MapEdits.TryParse(ref p, out int map, out int block, out ReadOnlySpan<byte> land, out ReadOnlySpan<byte> read).Should().BeTrue();
        (map, block).Should().Be((MAP, 70000));
        land.ToArray().Should().Equal(Land(9, 9));
        read.ToArray().Should().Equal(statics);

        p = new StackDataReader(packet.AsSpan(0, packet.Length - 1));
        MapEdits.TryParse(ref p, out _, out _, out _, out _).Should().BeFalse();
    }

    private IndexMap[] Index() => Enumerable.Range(0, 8).Select(i => new IndexMap
    {
        MapFile = _file, StaticFile = _file, MapAddress = (ulong)i * 196, OriginalMapAddress = (ulong)i * 196,
        StaticAddress = 50, OriginalStaticAddress = 50, StaticCount = 2, OriginalStaticCount = 2
    }).ToArray();

    private static byte[] Land(ushort id, sbyte z) => Enumerable.Range(0, 64).SelectMany(_ => new[] { (byte)id, (byte)(id >> 8), (byte)z }).ToArray();

    private static byte[] Static(ushort id, byte x, byte y, sbyte z, ushort hue)
    {
        var item = new StaticsBlock { Color = id, X = x, Y = y, Z = z, Hue = hue };

        return MemoryMarshal.AsBytes(new ReadOnlySpan<StaticsBlock>(in item)).ToArray();
    }
}
