using ClassicUO.Game.UI.Controls;
using FluentAssertions;
using Xunit;

namespace ClassicUO.UnitTests.Game.UI;

public class SmoothScrollAreaTests
{
    [Theory]
    [InlineData(0, 100)]
    [InlineData(100, 0)]
    [InlineData(0, 20000)]
    public void Glide_ReachesTheTarget_WithoutPassingIt(int from, int to)
    {
        float shown = from;

        for (int frame = 0; frame < 120; frame++)
        {
            float next = SmoothScrollArea.Glide(shown, to, 1f / 60f);

            next.Should().BeInRange(System.Math.Min(shown, to), System.Math.Max(shown, to));
            shown = next;
        }

        shown.Should().Be(to);
    }

    [Fact]
    public void Glide_MovesAsFarAtAnyFrameRate()
    {
        float slow = SmoothScrollArea.Glide(0f, 1000, 0.1f);
        float fast = 0f;

        for (int frame = 0; frame < 10; frame++)
            fast = SmoothScrollArea.Glide(fast, 1000, 0.01f);

        fast.Should().BeApproximately(slow, 0.5f);
    }

    [Fact]
    public void Glide_StopsWithTheWheel()
    {
        const int SEVERAL_NOTCHES = 400;
        const int FRAMES_IN_A_TENTH_OF_A_SECOND = 6;
        float shown = 0f;

        for (int frame = 0; frame < FRAMES_IN_A_TENTH_OF_A_SECOND; frame++)
            shown = SmoothScrollArea.Glide(shown, SEVERAL_NOTCHES, 1f / 60f);

        shown.Should().Be(SEVERAL_NOTCHES);
    }

    [Fact]
    public void Glide_StaysPut_WhenNoTimePasses() => SmoothScrollArea.Glide(40f, 1000, 0f).Should().Be(40f);
}
