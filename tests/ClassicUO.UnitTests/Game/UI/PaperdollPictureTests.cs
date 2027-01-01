using ClassicUO.Game.UI.Controls;
using FluentAssertions;
using Microsoft.Xna.Framework;
using Xunit;

namespace ClassicUO.UnitTests.Game.UI;

public class PaperdollPictureTests
{
    [Fact]
    public void Create_ReadsThePlaceAndWhose()
    {
        PaperdollPicture picture = PaperdollPicture.Create([.. "paperdollpicture 18 70 274 280 1234".Split(' ')]);

        picture.Should().NotBeNull();
        new Rectangle(picture.X, picture.Y, picture.Width, picture.Height).Should().Be(new Rectangle(18, 70, 274, 280));
        picture.LocalSerial.Should().Be(1234u);
    }

    [Theory]
    [InlineData("paperdollpicture 1 2 44 40")]
    [InlineData("paperdollpicture 1 2 0 40 1234")]
    [InlineData("paperdollpicture 1 2 44 40 0")]
    [InlineData("paperdollpicture 1 2 44 40 1073741824")]
    [InlineData("paperdollpicture 1 2 44 40 x")]
    public void Create_RefusesAWrongCommand(string layout) =>
        PaperdollPicture.Create([.. layout.Split(' ')]).Should().BeNull();

    [Fact]
    public void Enlarge_PutsTheWholeAreaInItsPlace() =>
        PaperdollPicture.Enlarge(new Rectangle(4, 34, 172, 198), new Rectangle(4, 34, 172, 198), new Rectangle(10, 20, 344, 396))
            .Should().Be(new Rectangle(10, 20, 344, 396));

    [Fact]
    public void Enlarge_KeepsPartsNextToEachOther()
    {
        var area = new Rectangle(4, 34, 172, 198);
        var place = new Rectangle(0, 0, 243, 280);
        Rectangle upper = PaperdollPicture.Enlarge(new Rectangle(10, 40, 50, 33), area, place);
        Rectangle lower = PaperdollPicture.Enlarge(new Rectangle(10, 73, 50, 20), area, place);

        lower.Top.Should().Be(upper.Bottom);
        lower.Left.Should().Be(upper.Left);
    }
}
