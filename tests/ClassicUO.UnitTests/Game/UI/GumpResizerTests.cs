using ClassicUO.Game.UI.Controls;
using ClassicUO.Game.UI.Gumps;
using FluentAssertions;
using Microsoft.Xna.Framework;
using Xunit;

namespace ClassicUO.UnitTests.Game.UI;

public class GumpResizerTests
{
    private static readonly Point _smallest = new(900, 600);
    private static readonly Point _largest = new(2400, 1600);

    private static Point Resize(Point moved, Point edges, double scale = 1.0) =>
        GumpResizer.Resize(new Point(1000, 700), moved, edges, scale, _smallest, _largest);

    [Fact]
    public void Resize_FollowsTheMouse_FromTheCorner() =>
        Resize(new Point(50, -30), new Point(1, 1)).Should().Be(new Point(1050, 670));

    [Fact]
    public void Resize_ChangesOnlyTheDraggedDirection() =>
        Resize(new Point(50, 80), new Point(1, 0)).Should().Be(new Point(1050, 700));

    [Fact]
    public void Resize_StaysWithinTheLimits()
    {
        Resize(new Point(-500, -500), new Point(1, 1)).Should().Be(_smallest);
        Resize(new Point(5000, 5000), new Point(1, 1)).Should().Be(_largest);
    }

    [Fact]
    public void Resize_CountsInTheServersNumbers_WhenTheGumpIsScaled() =>
        Resize(new Point(100, 100), new Point(1, 1), 2.0).Should().Be(new Point(1050, 750));

    [Fact]
    public void Fit_ShrinksOnlyWhatIsTooLarge()
    {
        GumpResizer.Fit(new Point(2400, 800), new Point(1920, 1080), 1.0, _smallest).Should().Be(new Point(1920, 800));
        GumpResizer.Fit(new Point(1200, 800), new Point(1920, 1080), 2.0, _smallest).Should().Be(new Point(960, 600));
        GumpResizer.Fit(new Point(1000, 700), new Point(640, 480), 1.0, _smallest).Should().Be(_smallest);
    }

    [Fact]
    public void Contains_OnlyTheRightAndBottomEdges()
    {
        GumpResizer resizer = GumpResizer.Create([.. "resizable 900 600 900 600 2400 1600 176 1".Split(' ')])!;

        resizer.Contains(450, 300).Should().BeFalse();
        resizer.Contains(2, 2).Should().BeFalse();
        resizer.Contains(896, 300).Should().BeTrue();
        resizer.Contains(450, 596).Should().BeTrue();
        resizer.Contains(885, 585).Should().BeTrue();
        resizer.Contains(900, 300).Should().BeFalse();
    }

    [Theory]
    [InlineData("resizable 900 600 900 600 2400 1600 176")]
    [InlineData("resizable 900 600 2400 600 900 1600 176 1")]
    [InlineData("resizable 0 600 900 600 2400 1600 176 1")]
    [InlineData("resizable 900 x 900 600 2400 1600 176 1")]
    public void Create_RefusesAWrongCommand(string layout) => GumpResizer.Create([.. layout.Split(' ')]).Should().BeNull();

    [Theory]
    [InlineData(0, 0, 0, 0, 10, 20, 300, 400)]
    [InlineData(100, 100, 0, 0, 21, 27, 300, 400)]
    [InlineData(40, 0, 60, 100, 14, 20, 307, 407)]
    [InlineData(0, 0, 40, 0, 10, 20, 304, 400)]
    public void Stretch_MovesAndGrows(int x, int y, int width, int height, int newX, int newY, int newWidth, int newHeight) =>
        new GumpStretch(x, y, width, height)
            .Apply(new Rectangle(10, 20, 300, 400), new Point(100, 100), new Point(111, 107), 1.0)
            .Should().Be(new Rectangle(newX, newY, newWidth, newHeight));

    [Fact]
    public void Stretch_LeavesNoGap_BetweenNeighbours()
    {
        for (int gained = 0; gained < 500; gained++)
        {
            var to = new Point(gained, 0);
            Rectangle list = new GumpStretch(0, 0, 40, 0).Apply(new Rectangle(0, 0, 336, 10), Point.Zero, to, 1.0);
            Rectangle details = new GumpStretch(40, 0, 60, 0).Apply(new Rectangle(336, 0, 300, 10), Point.Zero, to, 1.0);

            details.X.Should().Be(list.Right);
            details.Right.Should().Be(636 + gained);
        }
    }

    [Fact]
    public void Follow_StretchesOnlyWhatCameAfterTheCommand_AndGoesBack()
    {
        var gump = new Gump(null, 1, 2);
        var still = new HitBoxButton(5, 5, 50, 20, 1, ButtonAction.Activate, 0);
        var moving = new HitBoxButton(800, 5, 50, 20, 2, ButtonAction.Activate, 0);
        var controls = new StretchingControls();

        gump.Children.Add(still);
        controls.Note(gump);
        controls.Current = GumpStretch.Read([.. "stretch 100 0 0 50".Split(' ')]);
        gump.Children.Add(moving);
        controls.Note(gump);
        controls.Measure();

        controls.Apply(Point.Zero, new Point(100, 40), 1.0);
        new Rectangle(moving.X, moving.Y, moving.Width, moving.Height).Should().Be(new Rectangle(900, 5, 50, 40));
        still.X.Should().Be(5);

        controls.Apply(Point.Zero, Point.Zero, 1.0);
        new Rectangle(moving.X, moving.Y, moving.Width, moving.Height).Should().Be(new Rectangle(800, 5, 50, 20));
    }

    [Fact]
    public void Cover_ShowsAllOfAPicture_InABoxOfItsShape() =>
        FillPicture.Cover(900, 600, 1800, 1200).Should().Be(new Rectangle(0, 0, 900, 600));

    [Fact]
    public void Cover_CutsTheSides_InATallBox() =>
        FillPicture.Cover(900, 600, 900, 1200).Should().Be(new Rectangle(225, 0, 450, 600));

    [Fact]
    public void Cover_CutsTheTopAndBottom_InAWideBox() =>
        FillPicture.Cover(900, 600, 1800, 600).Should().Be(new Rectangle(0, 150, 900, 300));
}
