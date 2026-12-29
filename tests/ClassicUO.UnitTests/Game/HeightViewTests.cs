#nullable enable
using ClassicUO.Game.Managers.MapEditing;
using FluentAssertions;
using Xunit;

namespace ClassicUO.UnitTests.Game;

public class HeightViewTests
{
    private readonly HeightView _view = new();

    [Fact]
    public void AFloor_HasItsOwnFloorTile_AndNotTheNext()
    {
        _view.Includes(100).Should().BeTrue("it is off");

        _view.ShowFloor(20);

        _view.Includes(20).Should().BeTrue();
        _view.Includes(18).Should().BeTrue();
        _view.Includes(35).Should().BeTrue();
        _view.Includes(40).Should().BeFalse();
        _view.Includes(0).Should().BeFalse();
    }

    [Fact]
    public void MovingUpAndDown_KeepsTheRange_AndStopsAtTheEnds()
    {
        _view.ShowFloor(0);
        (int min, int max) = (_view.MinZ, _view.MaxZ);

        _view.MoveBy(1);
        _view.MinZ.Should().Be(min + HeightView.FLOOR);
        _view.MoveBy(-1);
        _view.MinZ.Should().Be(min);

        _view.MoveBy(50);
        _view.MaxZ.Should().Be(sbyte.MaxValue);
        (_view.MaxZ - _view.MinZ).Should().Be(max - min);
    }

    [Fact]
    public void TheEnds_CanBeTypedInAnyOrder()
    {
        _view.Turn(true);
        _view.SetRange(20, 5);

        _view.Includes(10).Should().BeTrue();
        _view.Includes(21).Should().BeFalse();

        _view.SetRange(127, 127);
        _view.FloorZ.Should().Be(127);
    }

    [Fact]
    public void TheGround_ShowsAtAnyHeight_UnlessItIsHeldToTheRange()
    {
        _view.ShowFloor(40);
        _view.IncludesGround(0).Should().BeTrue();

        _view.ShowAllGround(false);
        _view.IncludesGround(0).Should().BeFalse();
        _view.IncludesGround(40).Should().BeTrue();

        _view.Reset();
        _view.IncludesGround(0).Should().BeTrue();
        _view.IsOn.Should().BeFalse();
    }
}
