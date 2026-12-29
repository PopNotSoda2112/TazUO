#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using ClassicUO.Game.Managers.MapEditing;
using ClassicUO.IO;
using FluentAssertions;
using Microsoft.Xna.Framework;
using Xunit;

namespace ClassicUO.UnitTests.Game;

/// <summary>The world editor's tools for the ground, on a small map in memory</summary>
public class GroundEditorTests
{
    private const int SIZE = 60;

    private static readonly GroundBorders _borders = GroundBorders.Default;
    private static readonly Point[] _corners = [new(0, 0), new(1, 0), new(1, 1), new(0, 1)];
    private static readonly Point _middle = new(30, 30);

    private readonly Dictionary<Point, LandCell> _map = [];
    private readonly List<List<MapLandChange>> _sent = [];
    private readonly GroundEditor _editor;

    // Whether what is sent is on the map at once, as when the server answers quickly
    private bool _answers = true;

    public GroundEditorTests()
    {
        Fill("grass");
        _editor = new GroundEditor(tile => _map.TryGetValue(tile, out LandCell cell) ? cell : null, Send, new Random(5));
    }

    public static TheoryData<string, string> Pairs()
    {
        var pairs = new TheoryData<string, string>();

        foreach (GroundEntry first in GroundBorders.Default.Grounds)
        {
            foreach (GroundEntry second in GroundBorders.Default.Grounds)
            {
                if (first != second && HasEveryShape(Number(first.Key), Number(second.Key)))
                    pairs.Add(first.Key, second.Key);
            }
        }

        return pairs;
    }

    [Theory]
    [MemberData(nameof(Pairs))]
    public void Paint_BlendsEveryPairWithoutASeam(string there, string painted)
    {
        Fill(there);
        _editor.Ground = Number(painted);
        _editor.Brush.Set(7, true);
        Drag(MapEditorTool.Ground, _middle, new Point(38, 33), new Point(34, 40));

        ShouldFitTogether();
        CornersAt(_middle).Should().AllBeEquivalentTo(Number(painted));
        CornersAt(new Point(5, 5)).Should().AllBeEquivalentTo(Number(there));
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(5)]
    [InlineData(12)]
    public void Paint_AcrossABorder_LeavesOneOddTileWhereThreeGroundsMeet(int size)
    {
        foreach (Point tile in _map.Keys.Where(tile => tile.X < 30).ToArray())
            _map[tile] = new LandCell(0xC4, 0);

        // Makes the border between forest and grass itself
        Drag(Number("forest"), 1, Enumerable.Range(0, SIZE).Select(y => new Point(29, y)).ToArray());
        ShouldFitTogether();

        Drag(Number("dirt"), size, new Point(20, 30), new Point(42, 34), new Point(44, 12));

        Seams().Should().HaveCountLessThanOrEqualTo(2, "the path crosses the border once, and has two sides");
        CornersAt(new Point(42, 34)).Should().AllBeEquivalentTo(Number("dirt"));
    }

    [Fact]
    public void OneTile_WithASet_MixesIt_AndSettlesEachTileOnceInADrag()
    {
        _editor.Tile = new TileChoice(0, new TileSet { Tiles = [0x71, 0x72, 0x73] });
        _editor.Brush.Set(9, false);
        Drag(MapEditorTool.GroundTile, _middle, new Point(36, 30), new Point(28, 32));

        _sent.SelectMany(changes => changes).Select(change => (change.X, change.Y)).Should().OnlyHaveUniqueItems();
        _sent.SelectMany(changes => changes).Select(change => change.Cell.Graphic).Distinct().Should().HaveCount(3);
    }

    [Fact]
    public void Paint_BesideWater_LeavesTheWaterAlone()
    {
        foreach (Point tile in _map.Keys.Where(tile => tile.X >= 32).ToArray())
            _map[tile] = new LandCell(0xA8, -5);

        Drag(Number("sand"), 5, _middle, new Point(30, 36));

        _map.Where(tile => tile.Key.X >= 34).Should().OnlyContain(tile => tile.Value.Graphic == 0xA8);
        _map.Values.Should().OnlyContain(cell => cell.Z == 0 || cell.Z == -5);
    }

    [Theory]
    [InlineData("cave", "black")]
    [InlineData("black", "cave")]
    [InlineData("black", "snow")]
    [InlineData("jungle", "snow")]
    [InlineData("grass", "lava")]
    public void Paint_WithoutEveryBorderTile_StaysNearTheBrush(string there, string painted)
    {
        Fill(there);
        Drag(Number(painted), 7, _middle);

        CornersAt(_middle).Should().AllBeEquivalentTo(Number(painted));
        _sent.SelectMany(changes => changes).Should().OnlyContain(change => Math.Abs(change.X - 30) <= 6 && Math.Abs(change.Y - 30) <= 6);
    }

    [Fact]
    public void Paint_LeavesTilesItDoesNotKnowAtTheEdge()
    {
        foreach (Point tile in _map.Keys.ToArray())
            _map[tile] = new LandCell(0x406, 0);

        Drag(Number("grass"), 1, _middle);

        _sent.Single().Should().ContainSingle().Which.Should().Match<MapLandChange>(change => change.X == 30 && change.Y == 30);
    }

    [Fact]
    public void Paint_WhatIsThereAlready_ChangesNothing()
    {
        Drag(Number("grass"), 9, _middle, new Point(35, 30));

        _sent.Should().BeEmpty();
    }

    [Fact]
    public void Paint_WithoutBlending_PaintsOnlyTheBrush()
    {
        _editor.Blends = false;
        Drag(Number("snow"), 3, _middle);

        _map.Where(tile => _borders.CornersOf(tile.Value.Graphic)![0] == Number("snow")).Should().HaveCount(_editor.Brush.Cells.Count);
        _sent.Single().Should().HaveCount(_editor.Brush.Cells.Count);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Raise_LiftsEachTileOnceInADrag(bool answers)
    {
        _answers = answers;
        _editor.Brush.Set(5, false);
        _editor.Rounded = false;
        _editor.Amount = 7;
        Drag(MapEditorTool.Raise, _middle, new Point(34, 30), _middle);

        Heights().Where(z => z != 0).Should().HaveCount(9 * 5).And.OnlyContain(z => z == 7);
    }

    [Fact]
    public void Raise_ARoundedHill_IsHighestInTheMiddle_AndLowerDigsTheSame()
    {
        _editor.Brush.Set(11, true);
        _editor.Amount = 20;
        Drag(MapEditorTool.Raise, _middle);

        _map[_middle].Z.Should().Be(20);
        int[] slope = Enumerable.Range(0, 7).Select(x => (int)_map[_middle + new Point(x, 0)].Z).ToArray();
        slope.Should().BeInDescendingOrder().And.OnlyHaveUniqueItems();
        slope[^1].Should().Be(0);

        Drag(MapEditorTool.Lower, _middle);
        Heights().Should().OnlyContain(z => z == 0);
    }

    [Fact]
    public void Raise_StopsAtTheTopOfTheMap()
    {
        _editor.Rounded = false;
        _editor.Amount = 100;
        Drag(MapEditorTool.Raise, _middle);
        Drag(MapEditorTool.Raise, _middle);

        _map[_middle].Z.Should().Be(sbyte.MaxValue);
    }

    [Fact]
    public void Level_TakesTheHeightWhereItBegins_OrASetOne()
    {
        _map[_middle] = new LandCell(3, 12);
        _editor.Brush.Set(3, false);
        Drag(MapEditorTool.Level, _middle, new Point(36, 30));
        Heights().Count(z => z == 12).Should().Be(9 * 3);

        _editor.Level = -4;
        Drag(MapEditorTool.Level, _middle);
        Heights().Count(z => z == -4).Should().Be(9);
    }

    [Fact]
    public void Level_Uneven_StaysWithinTheLimit()
    {
        _editor.Level = 50;
        _editor.Uneven = 3;
        _editor.Brush.Set(9, false);
        Drag(MapEditorTool.Level, _middle);

        Heights().Where(z => z != 0).Should().HaveCount(81).And.OnlyContain(z => z >= 47 && z <= 53).And.Contain(z => z != 50);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Smooth_FlattensASpike(bool answers)
    {
        _answers = answers;
        _map[_middle] = new LandCell(3, 90);
        _editor.Brush.Set(9, true);

        for (int i = 0; i < 8; i++)
            Drag(MapEditorTool.Smooth, _middle);

        Heights().Max().Should().BeLessThan(6);
        _map.Values.Should().OnlyContain(cell => cell.Graphic >= 3 && cell.Graphic <= 6);
    }

    [Fact]
    public void AFastWideDrag_ReadsEachTileOnce()
    {
        var reads = new List<Point>();
        var editor = new GroundEditor(tile => { reads.Add(tile); return new LandCell(3, 0); }, _ => { }, new Random(5));
        editor.Brush.Set(GroundBrush.MAX_SIZE, false);
        editor.Begin(MapEditorTool.Smooth, _middle);
        reads.Clear();
        editor.Continue(_middle + new Point(20, 0));

        reads.Should().OnlyHaveUniqueItems();
    }

    [Fact]
    public void Smooth_LeavesWaterLevel()
    {
        foreach (Point tile in _map.Keys.Where(tile => tile.X >= 32).ToArray())
            _map[tile] = new LandCell(0xA8, -15);

        _editor.Brush.Set(9, true);
        Drag(MapEditorTool.Smooth, _middle);

        _map.Values.Where(cell => cell.Graphic == 0xA8).Should().OnlyContain(cell => cell.Z == -15);
        _map[new Point(31, 30)].Z.Should().BeNegative();
    }

    [Fact]
    public void GroundTile_FillsInAFastDrag_AndStopsAtTheEdgeOfTheMap()
    {
        _editor.Tile = 0x3EE;
        Drag(MapEditorTool.GroundTile, new Point(2, 2), new Point(-20, 2));

        _map.Where(tile => tile.Value.Graphic == 0x3EE).Select(tile => tile.Key).Should().BeEquivalentTo([new Point(0, 2), new Point(1, 2), new Point(2, 2)]);
    }

    [Theory]
    [InlineData(1, true, 1)]
    [InlineData(2, false, 4)]
    [InlineData(3, true, 9)]
    [InlineData(5, true, 21)]
    [InlineData(31, false, 961)]
    public void Brush_CoversItsSize(int size, bool round, int tiles)
    {
        var brush = new GroundBrush();
        brush.Set(size, round);

        brush.Cells.Should().HaveCount(tiles).And.OnlyHaveUniqueItems();
        brush.Cells.Max(cell => cell.X).Should().Be(brush.Cells.Max(cell => cell.Y));
        (brush.Cells.Max(cell => cell.X) - brush.Cells.Min(cell => cell.X) + 1).Should().Be(size);
    }

    [Fact]
    public void Write_IsWhatTheServerReads()
    {
        var writer = new StackDataWriter(MapLandChange.PACKET_LENGTH);
        new MapLandChange(0x1234, 0x0567, new LandCell(0x03E9, -10)).Write(ref writer);

        writer.BufferWritten.ToArray().Should().Equal(0x12, 0x34, 0x05, 0x67, 0xF6, 0x03, 0xE9);
        writer.Dispose();
    }

    private static int Number(string key) => _borders.NumberOf(key);

    private static bool HasEveryShape(int first, int second)
    {
        for (int shape = 1; shape < 15; shape++)
        {
            int[] at = Enumerable.Range(0, 4).Select(corner => (shape >> corner & 1) == 0 ? first : second).ToArray();

            // No ground has pictures for two corners across from each other
            if (shape is not (5 or 10) && _borders.TilesFor(at).Count == 0)
                return false;
        }

        return true;
    }

    private void Fill(string ground)
    {
        for (int x = 0; x < SIZE; x++)
        {
            for (int y = 0; y < SIZE; y++)
                _map[new Point(x, y)] = new LandCell(_borders.Grounds[Number(ground)].Tiles[0], 0);
        }
    }

    private void Send(List<MapLandChange> changes)
    {
        _sent.Add(changes);

        if (_answers)
            Show(changes);
    }

    private void Show(List<MapLandChange> changes)
    {
        foreach (MapLandChange change in changes)
            _map[new Point(change.X, change.Y)] = change.Cell;
    }

    private void Drag(int ground, int size, params Point[] along)
    {
        _editor.Ground = ground;
        _editor.Brush.Set(size, true);
        Drag(MapEditorTool.Ground, along);
    }

    private void Drag(MapEditorTool tool, params Point[] along)
    {
        _editor.Begin(tool, along[0]);

        foreach (Point point in along.Skip(1))
            _editor.Continue(point);

        if (!_answers)
            _sent.ForEach(Show);

        _editor.OnAllAnswered();
    }

    private IEnumerable<int> Heights() => _map.Values.Select(cell => (int)cell.Z);

    private int[] CornersAt(Point tile) => _borders.CornersOf(_map[tile].Graphic)!;

    // Where tiles meet, all four must show the same ground
    private void ShouldFitTogether() => Seams().Should().BeEmpty();

    private List<Point> Seams()
    {
        var seams = new List<Point>();

        for (int x = 1; x < SIZE; x++)
        {
            for (int y = 1; y < SIZE; y++)
            {
                var vertex = new Point(x, y);

                if (Enumerable.Range(0, 4).Select(corner => CornersAt(vertex - _corners[corner])[corner]).Distinct().Count() > 1)
                    seams.Add(vertex);
            }
        }

        return seams;
    }
}
