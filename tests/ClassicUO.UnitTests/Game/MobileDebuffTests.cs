#nullable enable
using ClassicUO.Game.Data;
using ClassicUO.Game.UI;
using ClassicUO.IO;
using FluentAssertions;
using Microsoft.Xna.Framework;
using Xunit;

namespace ClassicUO.UnitTests.Game;

/// <summary>Reading the server's creature debuffs and counting them down</summary>
public class MobileDebuffTests
{
    private const long NOW = 1000;
    private static readonly ushort[] _graphics = [0x754C, 0x754A];

    [Fact]
    public void ReadList_ReadsBuffIconsAndOwnPictures()
    {
        MobileDebuff[]? debuffs = Read(
            2,
            0x03, 0xEA, 0, 0, 0, 0, 0x1F, 0x40, // buff icon 1002, 8 seconds
            0, 0, 0x03, 0xE9, 0, 0, 0, 0 // its own picture (1001), no set time
        );

        debuffs.Should().Equal(new MobileDebuff(0x754A, NOW + 8000), new MobileDebuff(1001, 0));
    }

    [Fact]
    public void ReadList_SkipsWhatItCannotDrawAndCutOffEntries()
    {
        Read(0).Should().BeNull();
        Read(1, 0x04, 0x00, 0, 0, 0, 0, 0x1F, 0x40).Should().BeNull("no picture is known for that buff icon");
        Read(2, 0x03, 0xE9, 0, 0, 0, 0, 0x1F, 0x40, 0x03).Should().ContainSingle("the second entry is cut off");
    }

    [Fact]
    public void ReadList_GivesEachEffectItsText()
    {
        Read(
            3,
            0x04, 0x00, 0, 0, 0, 0, 0, 0, // no picture is known for this one
            0x03, 0xE9, 0, 0, 0, 0, 0, 0,
            0, 0, 0x7D, 0x85, 0, 0, 0, 0,
            0, 2, (byte)'N', (byte)'o', 0, 0, 0, 3, (byte)'P', (byte)'a', (byte)'w'
        ).Should().Equal(new MobileDebuff(0x754C, 0), new MobileDebuff(0x7D85, 0, "Paw"));
    }

    [Fact]
    public void ReadList_KeepsTheEffectsWhenATextIsCutOff() =>
        Read(1, 0x03, 0xE9, 0, 0, 0, 0, 0, 0, 0, 9, (byte)'P').Should().Equal(new MobileDebuff(0x754C, 0));

    [Theory]
    [InlineData(8000, "8")]
    [InlineData(7001, "8")]
    [InlineData(1, "1")]
    [InlineData(99000, "99")]
    [InlineData(100000, "2m")]
    [InlineData(121000, "3m")]
    public void TimeLeft_RoundsUp(long left, string expected) =>
        new MobileDebuff(1, NOW + left).TimeLeft(NOW).Should().Be(expected);

    [Fact]
    public void IsActive_EndsOnTimeUnlessItHasNone()
    {
        new MobileDebuff(1, NOW + 1).IsActive(NOW).Should().BeTrue();
        new MobileDebuff(1, NOW).IsActive(NOW).Should().BeFalse();
        new MobileDebuff(1, 0).IsActive(NOW).Should().BeTrue();
        new MobileDebuff(1, 0).TimeLeft(NOW).Should().BeEmpty();
    }

    [Theory]
    [InlineData(100, 3, 254)] // room on the right
    [InlineData(850, 3, 770)] // only on the left
    [InlineData(850, 20, 640)] // eight to a row
    [InlineData(0, 40, 154)] // no room on the left either
    public void Strip_GoesLeftOfABarAtTheWindowsEdge(int barX, int count, int expected) =>
        DebuffStrip.LeftEdge(new Rectangle(barX, 0, 150, 60), count, barX == 0 ? 200 : 1000).Should().Be(expected);

    private static MobileDebuff[]? Read(params byte[] data)
    {
        var reader = new StackDataReader(data);

        return MobileDebuff.ReadList(ref reader, NOW, _graphics);
    }
}
