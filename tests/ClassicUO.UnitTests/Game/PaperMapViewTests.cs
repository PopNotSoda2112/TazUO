#nullable enable
using System;
using ClassicUO.Game.UI.Gumps;
using FluentAssertions;
using Microsoft.Xna.Framework;
using Xunit;

namespace ClassicUO.UnitTests.Game;

public class PaperMapViewTests
{
    [Fact]
    public void AStraightMap_IsAsBefore()
    {
        var view = new PaperMapView(300, 200, false);

        (view.Width, view.Height, view.Scale, view.Rotation).Should().Be((300, 200, 1f, 0f));
        view.ToWindow(12, 34).Should().Be(new Point(12, 34));
        view.TryToMap(12, 34, out Point point).Should().BeTrue();
        point.Should().Be(new Point(12, 34));
        view.TryToMap(300, 34, out _).Should().BeFalse();
    }

    [Fact]
    public void ATurnedMap_HasItsNorthEastCornerOnTheRight_AndNorthWestOnTop()
    {
        var view = new PaperMapView(300, 300, true);

        view.Width.Should().Be(425);
        view.Height.Should().Be(425);
        view.ToWindow(0, 0).X.Should().BeCloseTo(212, 1);
        view.ToWindow(0, 0).Y.Should().BeCloseTo(0, 1);
        view.ToWindow(300, 0).X.Should().BeCloseTo(425, 1);
        view.ToWindow(300, 0).Y.Should().BeCloseTo(212, 1);
        view.ToWindow(0, 300).X.Should().BeCloseTo(0, 1);
        view.ToWindow(300, 300).Y.Should().BeCloseTo(425, 1);
    }

    [Theory]
    [InlineData(300, 300)]
    [InlineData(400, 400)]
    [InlineData(436, 436)]
    [InlineData(400, 200)]
    public void EveryPoint_StaysInTheWindow_AndComesBack(int width, int height)
    {
        var view = new PaperMapView(width, height, true);
        view.Width.Should().BeLessThanOrEqualTo(500);

        for (int x = 2; x < width - 2; x += 7)
        {
            for (int y = 2; y < height - 2; y += 7)
            {
                Point place = view.ToWindow(x, y);
                place.X.Should().BeInRange(0, view.Width);
                place.Y.Should().BeInRange(0, view.Height);
                view.TryToMap(place.X, place.Y, out Point back).Should().BeTrue();
                Math.Abs(back.X - x).Should().BeLessThanOrEqualTo(2);
                Math.Abs(back.Y - y).Should().BeLessThanOrEqualTo(2);
            }
        }
    }

    [Fact]
    public void TheEdges_AreExact()
    {
        new PaperMapView(400, 200, true).TryToMap(172, 30, out _).Should().BeFalse("it is just outside");

        new PaperMapView(300, 300, true).TryToMap(30, 242, out Point point).Should().BeTrue("it is just inside");
        point.X.Should().BeInRange(0, 299);
        point.Y.Should().BeInRange(0, 299);
    }

    [Fact]
    public void TheEmptyCorners_AreNotOnTheMap()
    {
        var view = new PaperMapView(300, 300, true);

        view.TryToMap(10, 10, out _).Should().BeFalse();
        view.TryToMap(415, 10, out _).Should().BeFalse();
        view.TryToMap(10, 415, out _).Should().BeFalse();
        view.TryToMap(415, 415, out _).Should().BeFalse();
        view.TryToMap(212, 212, out Point middle).Should().BeTrue();
        middle.X.Should().BeCloseTo(150, 1);
    }
}
