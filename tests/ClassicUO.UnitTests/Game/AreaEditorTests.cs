#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using ClassicUO.Game.Managers.MapEditing;
using ClassicUO.IO;
using FluentAssertions;
using Microsoft.Xna.Framework;
using Xunit;

namespace ClassicUO.UnitTests.Game;

/// <summary>The world editor's tools for areas, on a small map in memory that does what the server would</summary>
public class AreaEditorTests : IAreaMap
{
    private const int SIZE = 80;
    private const ushort GRASS = 3;
    private const ushort WATER = 0xA8;
    private const ushort WALL = 100;
    private const ushort TREE = 200;

    private readonly Dictionary<Point, LandCell> _land = [];
    private readonly AreaEditor _area;

    private List<MapStatic> _objects = [];
    private int _sent;

    public AreaEditorTests()
    {
        for (int x = 0; x < SIZE; x++)
        {
            for (int y = 0; y < SIZE; y++)
                _land[new Point(x, y)] = new LandCell(GRASS, 0);
        }

        _area = new AreaEditor(this, new Random(7));
    }

    [Fact]
    public void Select_TakesTheCornersInAnyOrder_AndStopsAtTheLimit()
    {
        _area.Select(new Point(9, 3), new Point(5, 8));
        _area.Selection.Should().Be(new Rectangle(5, 3, 5, 6));

        _area.Select(new Point(1000, 10), new Point(10, 11));
        _area.Selection.Should().Be(new Rectangle(1000 - AreaEditor.MAX_SIZE + 1, 10, AreaEditor.MAX_SIZE, 2));
    }

    [Fact]
    public void WithoutAnArea_NothingIsDone()
    {
        foreach (Func<AreaProblem> tool in new[] { _area.Copy, _area.Move, _area.Delete, _area.Fill, _area.Swap, _area.Scatter })
            tool().Should().Be(AreaProblem.NoArea);

        _area.Put(new Point(5, 5), 0).Should().Be(AreaProblem.NothingCopied);
        _sent.Should().Be(0);
    }

    [Fact]
    public void Copy_PutsTheObjectsDownElsewhere_AsHighAboveTheGround()
    {
        Raise(new Rectangle(40, 40, 20, 20), 12);
        Add(10, 10, 0, WALL, 5);
        Add(12, 11, 20, TREE, 0);
        Choose(10, 10, 12, 12);

        _area.Copy().Should().Be(AreaProblem.None);
        _area.Put(new Point(50, 50), 3).Should().Be(AreaProblem.None);

        _objects.Should().Equal(
            new MapStatic(10, 10, 0, WALL, 5),
            new MapStatic(12, 11, 20, TREE, 0),
            new MapStatic(49, 49, 15, WALL, 5),
            new MapStatic(51, 50, 35, TREE, 0)
        );
        _land[new Point(50, 50)].Should().Be(new LandCell(GRASS, 12));
    }

    [Fact]
    public void Put_FollowsASlope_OrKeepsTheHeightsItHad()
    {
        for (int x = 40; x < SIZE; x++)
        {
            for (int y = 0; y < SIZE; y++)
                _land[new Point(x, y)] = new LandCell(GRASS, (sbyte)((x - 40) * 2));
        }

        Raise(new Rectangle(10, 10, 5, 5), 4);
        Add(11, 11, 4, TREE, 0);
        Add(12, 11, 9, TREE, 0);
        Choose(11, 11, 12, 11);
        _area.Copy();

        _area.Settings.Paste.Height = PasteHeight.Follow;
        _area.Put(new Point(51, 30), 0);
        _objects.Skip(2).Should().Equal(new MapStatic(50, 30, 21, TREE, 0), new MapStatic(51, 30, 28, TREE, 0));

        _area.Settings.Paste.Height = PasteHeight.Same;
        _area.Put(new Point(51, 35), 0);
        _objects.Skip(4).Should().Equal(new MapStatic(50, 35, 4, TREE, 0), new MapStatic(51, 35, 9, TREE, 0));
    }

    [Fact]
    public void Copy_WithTheGround_BringsItsTilesAndShape()
    {
        _land[new Point(10, 10)] = new LandCell(0x71, 5);
        _land[new Point(12, 11)] = new LandCell(0x72, -3);
        _area.Settings.Take.Ground = true;
        _area.Settings.Take.Objects = false;
        Add(10, 10, 0, WALL, 0);
        Choose(9, 9, 13, 11);
        _area.Copy();
        Raise(new Rectangle(40, 40, 20, 20), 20);

        _area.Put(new Point(50, 50), 0);

        _objects.Should().ContainSingle();
        int middle = AverageOf(11, 10);
        _land[new Point(49, 50)].Should().Be(new LandCell(0x71, (sbyte)(20 + 5 - middle)));
        _land[new Point(51, 51)].Should().Be(new LandCell(0x72, (sbyte)(20 - 3 - middle)));
        _land[new Point(52, 52)].Should().Be(new LandCell(GRASS, 20));
    }

    [Theory]
    [InlineData(1, 0)]
    [InlineData(-1, 1)]
    [InlineData(30, 20)]
    public void Move_TakesThemAlong_EvenOntoTheirOwnPlace(int byX, int byY)
    {
        for (int x = 10; x < 14; x++)
            Add(x, 10, 0, WALL, 0);

        Add(11, 12, 7, TREE, 3);
        Choose(10, 10, 13, 12);
        MapStatic[] before = [.. _objects];

        _area.Move().Should().Be(AreaProblem.None);
        _objects.Should().Equal(before, "they stay until they are put down");
        _area.Put(new Point(12 + byX, 11 + byY), 0).Should().Be(AreaProblem.None);

        _objects.Should().BeEquivalentTo(before.Select(item => item with { X = (ushort)(item.X + byX), Y = (ushort)(item.Y + byY) }));
        _area.IsMoving.Should().BeFalse();
        _area.Selection.Should().Be(new Rectangle(10 + byX, 10 + byY, 4, 3));
        _area.Put(new Point(30, 30), 0).Should().Be(AreaProblem.NothingCopied);
    }

    [Fact]
    public void Put_CanClearWhatIsThere_ButNotWhatItMoves()
    {
        Add(10, 10, 0, WALL, 0);
        Add(11, 10, 0, WALL, 0);
        Add(12, 10, 0, TREE, 0);
        Choose(10, 10, 11, 10);
        _area.Settings.Paste.ClearsFirst = true;
        _area.Move();
        _area.Put(new Point(12, 10), 0);

        _objects.Should().BeEquivalentTo([new MapStatic(11, 10, 0, WALL, 0), new MapStatic(12, 10, 0, WALL, 0)]);
    }

    [Fact]
    public void Put_RefusesWhatDoesNotFit()
    {
        Add(10, 10, 100, WALL, 0);
        Choose(10, 10, 14, 14);
        _area.Copy();

        _area.Put(new Point(1, 40), 0).Should().Be(AreaProblem.OutsideMap);
        _area.Put(new Point(40, SIZE - 1), 0).Should().Be(AreaProblem.OutsideMap);
        _area.Put(new Point(40, 40), 28).Should().Be(AreaProblem.TooHighOrLow);
        _sent.Should().Be(0);
    }

    [Fact]
    public void TheHeightLimit_HoldsForEveryTool()
    {
        Add(10, 10, 0, WALL, 0);
        Add(10, 10, 20, WALL, 0);
        Add(10, 10, 40, WALL, 0);
        Choose(10, 10, 10, 10);
        _area.Settings.Take.LimitsHeight = true;
        _area.Settings.Take.MinZ = 10;
        _area.Settings.Take.MaxZ = 30;
        _area.Settings.Swap.FromObject = WALL;
        _area.Settings.Swap.ToObject = TREE;

        _area.Swap();
        _objects.Select(item => item.Graphic).Should().BeEquivalentTo([WALL, TREE, WALL]);
        _area.Delete();
        _objects.Select(item => (int)item.Z).Should().BeEquivalentTo([0, 40]);
        _area.Delete().Should().Be(AreaProblem.NothingThere);
    }

    [Fact]
    public void WhatIsHidden_IsLeftAlone_AndNothingGoesThere()
    {
        var view = new HeightView();
        _area.Settings.Take.View = view;
        view.ShowFloor(20);
        Add(10, 10, 0, WALL, 0);
        Add(10, 10, 20, WALL, 0);
        Add(10, 10, 40, WALL, 0);
        Choose(10, 10, 10, 10);

        _area.Settings.Fill.Kind = AreaFill.Object;
        _area.Settings.Fill.Graphic = TREE;
        _area.Fill().Should().Be(AreaProblem.OutOfView);
        _area.Move();
        _area.Put(new Point(12, 10), 20).Should().Be(AreaProblem.OutOfView);
        _area.IsMoving.Should().BeTrue();
        _sent.Should().Be(0);

        _area.Delete().Should().Be(AreaProblem.None);
        _objects.Should().BeEquivalentTo([new MapStatic(10, 10, 0, WALL, 0), new MapStatic(10, 10, 40, WALL, 0)]);
    }

    [Fact]
    public void HiddenGround_IsLeftAlone()
    {
        var view = new HeightView();
        _area.Settings.Take.View = view;
        Raise(new Rectangle(20, 20, 10, 10), 20);
        view.ShowFloor(20);
        view.ShowAllGround(false);
        _area.Settings.Fill.Kind = AreaFill.GroundTile;
        _area.Settings.Fill.Tile = WATER;

        Choose(15, 25, 25, 25);
        _area.Fill().Should().Be(AreaProblem.None);

        _land[new Point(15, 25)].Graphic.Should().Be(GRASS);
        _land[new Point(25, 25)].Graphic.Should().Be(WATER);
    }

    [Fact]
    public void ARoomUpstairs_ComesDownOnTheGround_OrOnAnotherFloor()
    {
        var view = new HeightView();
        _area.Settings.Take.View = view;
        Raise(new Rectangle(5, 5, 10, 10), -40);
        Add(10, 10, 20, WALL, 0);
        Choose(10, 10, 10, 10);

        view.ShowFloor(20);
        _area.Copy();
        view.ShowFloor(40);
        _area.Put(new Point(30, 30), 0);
        view.Turn(false);
        _area.Put(new Point(32, 30), 0);

        _objects.Should().Contain([new MapStatic(30, 30, 40, WALL, 0), new MapStatic(32, 30, 0, WALL, 0)]);
    }

    [Fact]
    public void Swap_KeepsTheColourUnlessOneIsGiven_AndLeavesTheOtherLayerAlone()
    {
        Add(10, 10, 0, WALL, 9);
        Add(11, 10, 0, TREE, 9);
        Add(30, 10, 0, WALL, 9);
        Choose(5, 5, 20, 20);
        SwapSettings swap = _area.Settings.Swap;
        swap.FromObject = WALL;
        swap.ToObject = TREE;

        _area.Swap();
        _objects.Should().BeEquivalentTo([new MapStatic(10, 10, 0, TREE, 9), new MapStatic(11, 10, 0, TREE, 9), new MapStatic(30, 10, 0, WALL, 9)]);

        swap.FromObject = TREE;
        swap.Hue = 33;
        _area.Swap();
        _objects.Count(item => item.Hue == 33).Should().Be(2);

        swap.Ground = true;
        _area.Swap().Should().Be(AreaProblem.NothingChosen);
        swap.FromGround = GRASS;
        swap.ToGround = 0x71;
        _area.Swap();
        _land.Count(cell => cell.Value.Graphic == 0x71).Should().Be(16 * 16);
    }

    [Fact]
    public void Fill_WithAnObject_StandsOnTheGroundOrAtAHeight()
    {
        Raise(new Rectangle(0, 0, 12, SIZE), 6);
        Choose(8, 10, 15, 10);
        _area.Settings.Fill.Kind = AreaFill.Object;
        _area.Fill().Should().Be(AreaProblem.NothingChosen);
        _area.Settings.Fill.Graphic = WALL;
        _area.Settings.Fill.Hue = 4;

        _area.Fill();
        _objects.Should().HaveCount(8).And.OnlyContain(item => item.Graphic == WALL && item.Hue == 4 && item.Z == AverageOf(item.X, item.Y));

        _objects = [];
        _area.Settings.Fill.Z = 33;
        _area.Fill();
        _objects.Should().HaveCount(8).And.OnlyContain(item => item.Z == 33);
    }

    [Fact]
    public void Fill_WithGround_BlendsItsEdges_AndATileDoesNot()
    {
        int dirt = GroundBorders.Default.NumberOf("dirt");
        Choose(20, 20, 29, 29);
        _area.Settings.Fill.Ground = dirt;
        _area.Fill().Should().Be(AreaProblem.None);

        GroundBorders.Default.CornersOf(_land[new Point(25, 25)].Graphic).Should().OnlyContain(ground => ground == dirt);
        GroundBorders.Default.CornersOf(_land[new Point(19, 25)].Graphic).Should().Contain(dirt).And.Contain(GroundBorders.Default.NumberOf("grass"));

        _area.Settings.Fill.Kind = AreaFill.GroundTile;
        _area.Settings.Fill.Tile = 0x16;
        _area.Fill();
        _land.Count(cell => cell.Value.Graphic == 0x16).Should().Be(100);
    }

    [Fact]
    public void ASet_IsMixed_ByFillAndSwap()
    {
        var walls = new TileSet { Name = "walls", Tiles = [WALL, WALL + 1, WALL + 2] };
        var trees = new TileSet { Name = "trees", Tiles = [TREE, TREE + 1] };
        Choose(10, 10, 29, 29);
        _area.Settings.Fill.Kind = AreaFill.Object;
        _area.Settings.Fill.Graphic = new TileChoice(0, new TileSet());
        _area.Fill().Should().Be(AreaProblem.NothingChosen);

        _area.Settings.Fill.Graphic = new TileChoice(0, walls);
        _area.Fill().Should().Be(AreaProblem.None);
        _objects.Should().HaveCount(400);
        _objects.Select(item => item.Graphic).Distinct().Should().BeEquivalentTo(walls.Tiles);

        Add(15, 15, 0, 999, 0);
        _area.Settings.Swap.FromObject = new TileChoice(0, walls);
        _area.Settings.Swap.ToObject = new TileChoice(0, trees);
        _area.Swap().Should().Be(AreaProblem.None);
        _objects.Should().HaveCount(401).And.ContainSingle(item => item.Graphic == 999);
        _objects.Select(item => item.Graphic).Distinct().Should().BeEquivalentTo([.. trees.Tiles, (ushort)999]);
    }

    [Fact]
    public void ASetOfGround_IsMixed_ByFillAndSwap()
    {
        var dirt = new TileSet { Name = "dirt", Tiles = [0x71, 0x72, 0x73] };
        Choose(10, 10, 29, 29);
        _area.Settings.Fill.Kind = AreaFill.GroundTile;
        _area.Settings.Fill.Tile = new TileChoice(0, dirt);
        _area.Fill().Should().Be(AreaProblem.None);
        _land.Values.Select(cell => cell.Graphic).Distinct().Should().BeEquivalentTo([GRASS, .. dirt.Tiles]);

        _area.Settings.Swap.Ground = true;
        _area.Settings.Swap.FromGround = new TileChoice(0, dirt);
        _area.Settings.Swap.ToGround = GRASS;
        _area.Swap().Should().Be(AreaProblem.None);
        _land.Values.Should().OnlyContain(cell => cell.Graphic == GRASS);
    }

    [Fact]
    public void Scatter_LeavesOutAnEmptySet_AndCountsASetAsOne()
    {
        Choose(10, 10, 49, 49);
        ScatterSettings scatter = _area.Settings.Scatter;
        scatter.Percent = 100;
        scatter.Graphics.Add(new TileChoice(0, new TileSet()));
        _area.Scatter().Should().Be(AreaProblem.NothingChosen);

        scatter.Graphics.Add(WALL);
        scatter.Graphics.Add(new TileChoice(0, new TileSet { Tiles = [TREE, TREE + 1, TREE + 2, TREE + 3] }));
        _area.Scatter();

        _objects.Should().HaveCount(1600);
        _objects.Count(item => item.Graphic == WALL).Should().BeInRange(700, 900);
        _objects.Select(item => item.Graphic).Distinct().Should().HaveCount(5);
    }

    [Theory]
    [InlineData(10, 0)]
    [InlineData(100, 0)]
    [InlineData(50, 2)]
    public void Scatter_KeepsToTheNumberTheSpacingAndFreeGround(int percent, int spacing)
    {
        for (int y = 20; y < 40; y++)
        {
            _land[new Point(25, y)] = new LandCell(WATER, 0);
            Add(30, y, 0, WALL, 0);
        }

        Choose(20, 20, 39, 39);
        ScatterSettings scatter = _area.Settings.Scatter;
        scatter.Percent = percent;
        scatter.Spacing = spacing;
        _area.Scatter().Should().Be(AreaProblem.NothingChosen);
        scatter.Graphics.AddRange([TREE, TREE + 1]);
        _area.Scatter().Should().Be(AreaProblem.None);

        List<MapStatic> trees = _objects.FindAll(item => item.Graphic != WALL);
        trees.Should().OnlyContain(item => item.X != 25 && item.X != 30 && item.X >= 20 && item.X < 40 && item.Y >= 20 && item.Y < 40);
        trees.Select(item => (item.X, item.Y)).Should().OnlyHaveUniqueItems();
        trees.Select(item => item.Graphic).Distinct().Should().HaveCount(2);

        if (spacing == 0)
            trees.Should().HaveCount(18 * 20 * percent / 100);
        else
            trees.Should().OnlyContain(one => !trees.Exists(other => other != one && Math.Max(Math.Abs(other.X - one.X), Math.Abs(other.Y - one.Y)) <= spacing));
    }

    [Fact]
    public void LeavingTheMap_KeepsACopyButNotAMove()
    {
        Add(10, 10, 0, WALL, 0);
        Choose(10, 10, 10, 10);
        _area.Copy();
        _area.LeaveMap();
        _area.Selection.Should().BeNull();
        _area.Copied.Should().NotBeNull();

        Choose(10, 10, 10, 10);
        _area.Move();
        _area.LeaveMap();
        _area.Copied.Should().BeNull();
    }

    [Fact]
    public void Templates_ComeBackAsTheyWere()
    {
        string folder = Path.Combine(Path.GetTempPath(), Path.GetRandomFileName());

        try
        {
            var store = new TemplateStore(folder);
            store.Names().Should().BeEmpty();
            Add(10, 10, 7, WALL, 5);
            _area.Settings.Take.Ground = true;
            Choose(10, 10, 12, 11);
            _area.Copy();

            store.Save("Small house", _area.Copied!).Should().BeTrue();
            store.Save("small HOUSE", _area.Copied!).Should().BeFalse("it would replace the first on some systems");
            store.Names().Should().Equal("Small house");
            store.Load("Small house").Should().BeEquivalentTo(_area.Copied);

            File.WriteAllText(Path.Combine(folder, "Odd.json"), """{"Width":2,"Height":2,"Ground":[3],"GroundZ":[0]}""");
            store.Load("Odd").Should().BeNull();
            store.Load("Gone").Should().BeNull();
            store.Delete("Small house").Should().BeTrue();
            store.Names().Should().Equal("Odd");
        }
        finally
        {
            Directory.Delete(folder, true);
        }
    }

    [Theory]
    [InlineData("Inn", true)]
    [InlineData("Old mill, 2nd floor", true)]
    [InlineData("", false)]
    [InlineData("../other", false)]
    [InlineData("a:b", false)]
    [InlineData(".hidden", false)]
    [InlineData("ends.", false)]
    [InlineData("nul", false)]
    [InlineData("COM1.old", false)]
    [InlineData("Common room", true)]
    public void IsValidName_KeepsToWhatEverySystemTakes(string name, bool valid) => TemplateStore.IsValidName(name).Should().Be(valid);

    [Fact]
    public void ManyChanges_WriteWhatTheyCount()
    {
        var item = new MapStatic(1, 2, 3, 4, 5);

        foreach (MapStaticChange change in new[] { new MapStaticChange(item, null), new MapStaticChange(null, item), new MapStaticChange(item, item) })
        {
            var writer = new StackDataWriter(change.PacketLength);
            change.Write(ref writer);
            writer.BufferWritten.Length.Should().Be(change.PacketLength);
            writer.BufferWritten[0].Should().Be((byte)((change.From != null ? 1 : 0) + (change.To != null ? 2 : 0)));
            writer.Dispose();
        }
    }

    [Fact]
    public void TheWidestArea_IsFilledWithoutALongWait()
    {
        for (int x = 0; x < AreaEditor.MAX_SIZE + 2; x++)
        {
            for (int y = 0; y < AreaEditor.MAX_SIZE + 2; y++)
                _land[new Point(x, y)] = new LandCell(GRASS, 0);
        }

        Choose(1, 1, AreaEditor.MAX_SIZE, AreaEditor.MAX_SIZE);
        _area.Settings.Fill.Ground = GroundBorders.Default.NumberOf("dirt");
        var watch = System.Diagnostics.Stopwatch.StartNew();
        _area.Fill();

        watch.Elapsed.Should().BeLessThan(TimeSpan.FromSeconds(5));
    }

    LandCell? IAreaMap.ReadLand(Point tile) => _land.TryGetValue(tile, out LandCell cell) ? cell : null;

    List<MapStatic> IAreaMap.ReadObjects(Rectangle area) => _objects.FindAll(item => area.Contains(item.X, item.Y));

    bool IAreaMap.IsWater(ushort graphic) => graphic == WATER;

    bool IAreaMap.IsBlocked(ushort graphic) => graphic == WATER;

    void IAreaMap.Send(List<MapStaticChange> objects, List<MapLandChange> ground)
    {
        _sent++;

        foreach (MapStaticChange change in objects)
        {
            if (change.From is { } from)
                _objects.Remove(from).Should().BeTrue("the server refuses to take away what isn't there");

            if (change.To is { } to)
                _objects.Add(to);
        }

        foreach (MapLandChange change in ground)
            _land[new Point(change.X, change.Y)] = change.Cell;
    }

    private void Add(int x, int y, int z, ushort graphic, ushort hue) => _objects.Add(new MapStatic((ushort)x, (ushort)y, (sbyte)z, graphic, hue));

    private void Choose(int left, int top, int right, int bottom) => _area.Select(new Point(left, top), new Point(right, bottom));

    private void Raise(Rectangle area, sbyte z)
    {
        for (int x = area.Left; x < area.Right; x++)
        {
            for (int y = area.Top; y < area.Bottom; y++)
                _land[new Point(x, y)] = new LandCell(GRASS, z);
        }
    }

    private int AverageOf(int x, int y)
    {
        int top = _land[new Point(x, y)].Z, right = _land[new Point(x + 1, y)].Z;
        int left = _land[new Point(x, y + 1)].Z, bottom = _land[new Point(x + 1, y + 1)].Z;

        return (Math.Abs(top - bottom) > Math.Abs(left - right) ? left + right : top + bottom) >> 1;
    }
}
