#nullable enable
using System;
using ClassicUO.Game.UI.Gumps;
using FluentAssertions;
using Microsoft.Xna.Framework;
using Xunit;

namespace ClassicUO.UnitTests.Game;

public class PaperMapPictureTests
{
    private const int WORLD_SIZE = 1000;
    private const uint SEA = 0xFF503000;
    private const uint LAND = 0xFF208020;
    private const uint SECRET = 0xFF0000FF;

    private static readonly Rectangle _world = new(0, 0, WORLD_SIZE, WORLD_SIZE);
    private static readonly PaperMapView _view = new(300, 300, true);

    [Fact]
    public void TheCorners_ShowTheLandAroundTheMap()
    {
        uint[] pixels = Render(new Rectangle(350, 350, 300, 300), _world, World(LAND));

        pixels.Should().OnlyContain(pixel => pixel == LAND);
    }

    [Fact]
    public void PastTheEdgeOfTheWorld_IsSea()
    {
        uint[] world = World(SEA);
        Fill(world, new Rectangle(20, 20, 960, 960), LAND);

        uint[] pixels = Render(new Rectangle(0, 350, 300, 300), _world, world);

        At(pixels, 3, 3).Should().Be(SEA, "the upper left corner lies west of the world");
        At(pixels, 3, _view.Height - 4).Should().Be(LAND, "the lower left corner lies south");
        At(pixels, _view.Width - 4, 3).Should().Be(LAND);
        At(pixels, _view.Width / 2, _view.Height / 2).Should().Be(LAND);
    }

    [Fact]
    public void ANeighbouringLand_StaysHidden_ButTheMapItselfNever()
    {
        uint[] world = World(SEA);
        Fill(world, new Rectangle(600, 0, 400, WORLD_SIZE), SECRET);
        var land = new Rectangle(0, 0, 600, WORLD_SIZE);

        Render(new Rectangle(300, 350, 300, 300), land, world).Should().NotContain(SECRET);
        Render(new Rectangle(310, 350, 300, 300), land, world).Should().Contain(SECRET, "the map covers ten tiles of it");
    }

    [Fact]
    public void EveryPlace_IsUnderItsPin()
    {
        var mapArea = new Rectangle(200, 300, 600, 600);
        uint[] world = World(SEA);
        Fill(world, new Rectangle(mapArea.X + 2 * 80 - 6, mapArea.Y + 2 * 210 - 6, 12, 12), LAND);

        uint[] pixels = Render(mapArea, _world, world);
        Point pin = _view.ToWindow(80, 210);

        At(pixels, pin.X, pin.Y).Should().Be(LAND);
        At(pixels, pin.X + 12, pin.Y).Should().Be(SEA);
    }

    private static uint[] Render(Rectangle mapArea, Rectangle shown, uint[] world) =>
        PaperMapPicture.Render(_view, mapArea, shown, world, WORLD_SIZE, WORLD_SIZE, _world);

    private static uint At(uint[] pixels, int column, int row) => pixels[row * _view.Width + column];

    private static uint[] World(uint color)
    {
        uint[] world = new uint[WORLD_SIZE * WORLD_SIZE];
        Fill(world, _world, color);

        return world;
    }

    private static void Fill(uint[] world, Rectangle area, uint color)
    {
        for (int row = area.Top; row < area.Bottom; row++)
            world.AsSpan(row * WORLD_SIZE + area.Left, area.Width).Fill(color);
    }
}
