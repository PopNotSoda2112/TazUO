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

/// <summary>The world editor's height maps, on a small map in memory that does what the server would</summary>
public class HeightMapTests : IAreaMap
{
    private const int SIZE = 60;
    private const ushort GRASS = 3;
    private const ushort TREE = 200;
    private const ushort SEA = 201;

    private readonly Dictionary<Point, LandCell> _land = [];
    private readonly AreaEditor _area;
    private readonly HeightMapSettings _settings;

    private List<MapStatic> _objects = [];

    public HeightMapTests()
    {
        foreach (int i in Enumerable.Range(0, SIZE * SIZE))
            _land[new Point(i % SIZE, i / SIZE)] = new LandCell(GRASS, 10);

        _area = new AreaEditor(this, new Random(7));
        _settings = _area.Settings.HeightMap;
        _settings.Edge = 0;
    }

    [Fact]
    public void FromPixels_KeepsGrey_AndWeighsColours()
    {
        byte[] pixels = [0, 0, 0, 255, 77, 77, 77, 255, 255, 255, 255, 255, 0, 255, 0, 255, 0, 0, 255, 255, 255, 255, 255, 0];
        float[] light = HeightMap.FromPixels(6, 1, pixels).Fit(6, 1);

        light[..3].Should().Equal(0, 77, 255);
        light[3].Should().BeGreaterThan(light[4], "green looks lighter than blue");
        light[5].Should().Be(0, "it can't be seen");
    }

    [Fact]
    public void Fit_ShrinksByAveraging_AndStretchesEvenly()
    {
        new HeightMap(4, 2, [0, 100, 200, 200, 0, 100, 100, 100]).Fit(2, 1).Should().Equal(50, 150);
        new HeightMap(3, 1, [0, 90, 240]).Fit(2, 1).Should().Equal(30, 190);

        float[] stretched = new HeightMap(2, 1, [0, 255]).Fit(20, 3);
        stretched[..20].Should().BeInAscendingOrder().And.StartWith(0f).And.EndWith(255f);
        stretched[20..40].Should().Equal(stretched[..20]);
    }

    [Fact]
    public void Apply_NeedsAnAreaAndAPicture()
    {
        _area.ApplyHeightMap().Should().Be(AreaProblem.NoArea);
        _area.Select(new Point(10, 10), new Point(19, 19));
        _area.ApplyHeightMap().Should().Be(AreaProblem.NoPicture);
    }

    [Theory]
    [InlineData(-20, 60)]
    [InlineData(60, -20)]
    [InlineData(5, 5)]
    public void Apply_GoesFromBlackToWhite_InsideTheAreaOnly(int black, int white)
    {
        Use(2, 1, 0, 255);
        (_settings.Black, _settings.White) = (black, white);
        _area.Select(new Point(10, 10), new Point(29, 19));
        _area.ApplyHeightMap().Should().Be(AreaProblem.None);

        _land[new Point(10, 10)].Should().Be(new LandCell(GRASS, (sbyte)black));
        _land[new Point(29, 19)].Should().Be(new LandCell(GRASS, (sbyte)white));
        _land[new Point(9, 10)].Z.Should().Be(10);
        _land[new Point(30, 19)].Z.Should().Be(10);
    }

    [Fact]
    public void Apply_SlopesIntoTheLandAround()
    {
        Use(1, 1, 255);
        _settings.White = 70;
        _settings.Edge = 5;
        _area.Select(new Point(10, 10), new Point(39, 39));
        _area.ApplyHeightMap();

        Enumerable.Range(9, 8).Select(x => (int)_land[new Point(x, 25)].Z).Should().Equal(10, 20, 30, 40, 50, 60, 70, 70);
        _land[new Point(39, 25)].Z.Should().Be(20);
        _land[new Point(25, 39)].Z.Should().Be(20);
    }

    [Fact]
    public void Apply_Again_ChangesNothing()
    {
        Use(2, 2, 0, 90, 180, 255);
        _settings.White = 70;
        _settings.Edge = 5;
        _area.Select(new Point(10, 10), new Point(39, 39));
        _area.ApplyHeightMap();
        Dictionary<Point, LandCell> once = new(_land);
        _area.ApplyHeightMap();

        _land.Should().Equal(once);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Apply_TakesObjectsAlong_ButNotWater(bool moves)
    {
        // The second stands before the area, on a tile that slopes up into it
        _objects = [At(20, 20, 13, TREE), At(9, 20, 10, TREE), At(20, 21, 10, SEA), At(40, 40, 10, TREE)];
        int before = AverageOf(9, 20);
        Use(1, 1, 255);
        _settings.White = 50;
        _settings.MovesObjects = moves;
        _area.Select(new Point(10, 10), new Point(29, 29));
        _area.ApplyHeightMap().Should().Be(AreaProblem.None);

        int risen = AverageOf(9, 20) - before;
        risen.Should().BePositive();
        _objects.Should().BeEquivalentTo(
            [At(20, 20, moves ? 53 : 13, TREE), At(9, 20, moves ? 10 + risen : 10, TREE), At(20, 21, 10, SEA), At(40, 40, 10, TREE)]
        );
    }

    [Fact]
    public void Apply_TakesObjectsOutOfTheHeightsShown()
    {
        _objects = [At(20, 20, 10, TREE)];
        Use(1, 1, 255);
        _settings.White = 50;
        var view = new HeightView();
        view.Turn(true);
        view.SetRange(0, 20);
        _area.Settings.Take.View = view;
        _area.Select(new Point(10, 10), new Point(29, 29));

        _area.ApplyHeightMap().Should().Be(AreaProblem.None);
        _objects.Should().Equal(At(20, 20, 50, TREE));
    }

    [Fact]
    public void Apply_RefusesToPushAnObjectOffTheMap()
    {
        _objects = [At(20, 20, 100, TREE)];
        Use(1, 1, 255);
        _settings.White = 60;
        _area.Select(new Point(10, 10), new Point(29, 29));

        _area.ApplyHeightMap().Should().Be(AreaProblem.TooHighOrLow);
        _land[new Point(20, 20)].Z.Should().Be(10);
    }

    [Fact]
    public void Apply_PaintsByHeight_WithWaterLyingFlat()
    {
        Use(2, 1, 0, 255);
        (_settings.Black, _settings.White) = (-30, 60);
        _settings.Paints = true;
        SetBands(("rock", 127), ("water", -5), ("grass", 40), ("sand", 5));
        _area.Select(new Point(10, 10), new Point(49, 29));
        _area.ApplyHeightMap().Should().Be(AreaProblem.None);

        PlainAt(11).Should().Be("water");
        _land[new Point(11, 20)].Z.Should().Be(-5);
        _land.Where(tile => IsPlain(tile.Value.Graphic, "water")).Should().OnlyContain(tile => tile.Value.Z == -5);
        PlainAt(33).Should().Be("grass");
        PlainAt(48).Should().Be("rock");
        _land.Values.Should().Contain(cell => IsPlain(cell.Graphic, "sand"));
    }

    [Fact]
    public void Apply_PaintsTheSlopeLikeTheHillItBelongsTo()
    {
        Use(1, 1, 255);
        _settings.White = 70;
        _settings.Edge = 5;
        _settings.Paints = true;
        SetBands(("water", 25), ("rock", 127), (null, 0), (null, 0));
        _area.Select(new Point(10, 10), new Point(39, 39));
        _area.ApplyHeightMap();

        PlainAt(11).Should().Be("rock");
        _land[new Point(10, 20)].Z.Should().Be(20);
        _land.Values.Should().NotContain(cell => IsPlain(cell.Graphic, "water"));
    }

    [Fact]
    public void Apply_WithoutAGroundForAHeight_LeavesThatGroundAlone()
    {
        Use(2, 1, 0, 255);
        _settings.Paints = true;
        SetBands((null, 127), ("dirt", 10), (null, 0), (null, 0));
        _area.Select(new Point(10, 10), new Point(49, 29));
        _area.ApplyHeightMap();

        PlainAt(12).Should().Be("dirt");
        PlainAt(48).Should().Be("grass");
    }

    [Theory]
    [InlineData(-100, 100)]
    [InlineData(3, 60)]
    [InlineData(7, 7)]
    public void ReadHeights_GivesAPictureThatBringsThemBack(int low, int high)
    {
        var random = new Random(3);
        var area = new Rectangle(10, 10, 30, 20);

        for (int i = 0; i < area.Width * area.Height; i++)
            _land[new Point(area.X + i % area.Width, area.Y + i / area.Width)] = new LandCell(GRASS, (sbyte)random.Next(low, high + 1));

        Dictionary<Point, LandCell> before = new(_land);
        _area.Select(area.Location, new Point(area.Right - 1, area.Bottom - 1));
        _area.ReadHeights(out float[] light, out int lowest, out int highest).Should().Be(AreaProblem.None);

        foreach (Point tile in before.Keys)
            _land[tile] = new LandCell(GRASS, 0);

        // As a file holds them
        _settings.Picture = new HeightMap(area.Width, area.Height, [.. light.Select(value => (byte)MathF.Round(value))]);
        (_settings.Black, _settings.White) = (lowest, highest);
        _area.ApplyHeightMap().Should().Be(AreaProblem.None);

        before.Where(tile => area.Contains(tile.Key)).Should().OnlyContain(tile => _land[tile.Key] == tile.Value);
    }

    [Fact]
    public void TheWidestArea_IsShapedWithoutALongWait()
    {
        for (int i = 0; i < 260 * 260; i++)
            _land[new Point(i % 260, i / 260)] = new LandCell(GRASS, 0);

        var random = new Random(3);
        var light = new byte[2048 * 2048];
        random.NextBytes(light);
        _settings.Picture = new HeightMap(2048, 2048, light);
        _settings.Paints = true;
        SetBands(("sand", 18), ("grass", 20), ("rock", 127), (null, 0));
        _area.Select(new Point(1, 1), new Point(256, 256));
        var watch = System.Diagnostics.Stopwatch.StartNew();
        _area.ApplyHeightMap().Should().Be(AreaProblem.None);

        watch.Elapsed.Should().BeLessThan(TimeSpan.FromSeconds(20), "it takes about two on a computer with nothing else to do");
    }

    LandCell? IAreaMap.ReadLand(Point tile) => _land.TryGetValue(tile, out LandCell cell) ? cell : null;

    List<MapStatic> IAreaMap.ReadObjects(Rectangle area) => _objects.FindAll(item => area.Contains(item.X, item.Y));

    bool IAreaMap.IsBlocked(ushort graphic) => false;

    bool IAreaMap.IsWater(ushort graphic) => graphic == SEA;

    void IAreaMap.Send(List<MapStaticChange> objects, List<MapLandChange> ground)
    {
        foreach (MapStaticChange change in objects)
        {
            _objects.Remove(change.From!.Value).Should().BeTrue("the server refuses to take away what isn't there");
            _objects.Add(change.To!.Value);
        }

        foreach (MapLandChange change in ground)
            _land[new Point(change.X, change.Y)] = change.Cell;
    }

    private static MapStatic At(int x, int y, int z, ushort graphic) => new((ushort)x, (ushort)y, (sbyte)z, graphic, 0);

    private static bool IsPlain(ushort graphic, string ground) =>
        GroundBorders.Default.CornersOf(graphic) is { } corners && corners.All(corner => corner == GroundBorders.Default.NumberOf(ground));

    private void Use(int width, int height, params byte[] light) => _settings.Picture = new HeightMap(width, height, light);

    private void SetBands(params (string? Ground, int Top)[] bands)
    {
        for (int i = 0; i < bands.Length; i++)
        {
            _settings.Bands[i].Ground = bands[i].Ground is { } key ? GroundBorders.Default.NumberOf(key) : null;
            _settings.Bands[i].Top = bands[i].Top;
        }
    }

    private string PlainAt(int x)
    {
        int[]? corners = GroundBorders.Default.CornersOf(_land[new Point(x, 20)].Graphic);

        return corners != null && corners.All(corner => corner == corners[0]) ? GroundBorders.Default.Grounds[corners[0]].Key : "a border";
    }

    private int AverageOf(int x, int y)
    {
        int top = _land[new Point(x, y)].Z, right = _land[new Point(x + 1, y)].Z;
        int left = _land[new Point(x, y + 1)].Z, bottom = _land[new Point(x + 1, y + 1)].Z;

        return (Math.Abs(top - bottom) > Math.Abs(left - right) ? left + right : top + bottom) >> 1;
    }
}
