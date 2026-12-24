#nullable enable
using System;
using System.Linq;
using ClassicUO.Common.Enums;
using ClassicUO.Game.Managers;
using ClassicUO.Game.UI.Controls;
using ClassicUO.IO;
using FluentAssertions;
using Xunit;

namespace ClassicUO.UnitTests.Game;

/// <summary>Asking the server which gear has a new look, and the glow's shape</summary>
public class TransmogrifyLooksTests
{
    private const uint CAP = 0x40000001;
    private const uint BOW = 0x40000002;

    private readonly TransmogrifyLooks _looks = new();

    [Fact]
    public void IsNew_AsksOnceAndRemembersTheAnswer()
    {
        _looks.IsNew(CAP).Should().BeFalse("nothing is known yet");
        _looks.IsNew(CAP);
        _looks.TakeRequest().Should().Equal(CAP);

        Answer(1, 0x40, 0, 0, 1, 1);

        _looks.IsNew(CAP).Should().BeTrue();
        _looks.TakeRequest().Should().BeEmpty();
    }

    [Fact]
    public void Refresh_KeepsTheOldAnswerUntilTheNewOne()
    {
        _looks.IsNew(CAP);
        _looks.TakeRequest();
        Answer(1, 0x40, 0, 0, 1, 1);

        _looks.Refresh(CAP);
        _looks.IsNew(CAP).Should().BeTrue("a glow shouldn't flicker");
        _looks.TakeRequest().Should().Equal(CAP);

        Answer(1, 0x40, 0, 0, 1, 0);
        _looks.IsNew(CAP).Should().BeFalse();
    }

    [Fact]
    public void AnswerWithoutItems_MeansSupportAndAsksAboutEverythingAgain()
    {
        _looks.IsSupported.Should().BeFalse();
        _looks.IsNew(CAP);
        _looks.IsNew(BOW);
        _looks.TakeRequest();

        Answer(0);

        _looks.IsSupported.Should().BeTrue();
        _looks.IsNew(CAP);
        _looks.IsNew(BOW);
        _looks.TakeRequest().Should().BeEquivalentTo([CAP, BOW]);
    }

    [Fact]
    public void ReadAnswer_IgnoresItemsThatAreGoneAndCutOffEntries()
    {
        _looks.IsNew(CAP);
        _looks.IsNew(BOW);
        _looks.TakeRequest();
        _looks.Remove(CAP);

        Answer(2, 0x40, 0, 0, 1, 1, 0x40, 0, 0);

        _looks.IsNew(CAP).Should().BeFalse("it is asked about afresh");
        _looks.IsNew(BOW).Should().BeFalse();
        _looks.TakeRequest().Should().Equal(CAP);
    }

    [Fact]
    public void TakeRequest_SplitsWhatDoesNotFitInOnePacket()
    {
        for (uint i = 0; i < TransmogrifyLooks.MAX_ITEMS + 5; i++)
            _looks.IsNew(CAP + i);

        _looks.TakeRequest().Should().HaveCount(TransmogrifyLooks.MAX_ITEMS);
        _looks.TakeRequest().Should().HaveCount(5);
        _looks.TakeRequest().Should().BeEmpty();
    }

    [Fact]
    public void Clear_ForgetsTheServerToo()
    {
        Answer(0);
        _looks.IsNew(CAP);
        _looks.Clear();

        _looks.IsSupported.Should().BeFalse();
        _looks.TakeRequest().Should().BeEmpty();
    }

    [Fact]
    public void OptionsChanged_TellsTheServerOncePerChangeAndAfterEachLogin()
    {
        _looks.OptionsChanged(true).Should().BeFalse("the server hasn't said it supports this");
        Answer(0);

        _looks.OptionsChanged(false).Should().BeFalse("servers ask by default");
        _looks.OptionsChanged(true).Should().BeTrue();
        _looks.OptionsChanged(true).Should().BeFalse();
        _looks.OptionsChanged(false).Should().BeTrue();

        _looks.OptionsChanged(true);
        _looks.Clear();
        Answer(0);
        _looks.OptionsChanged(true).Should().BeTrue("a new connection starts over");
    }

    [Fact]
    public void MacroNumber_StaysTheSame() =>
        ((int)MacroType.TransmogrifyItem).Should().Be(1001, "saved macros store the number");

    [Fact]
    public void Glow_IsFullOnTheItemAndFadesEvenlyAround()
    {
        const int REACH = ItemGlow.REACH;
        const int SIZE = 1 + REACH * 2;

        float[] glow = ItemGlow.BuildStrengths([0xFFFFFFFFu], 1, 1);

        glow.Should().HaveCount(SIZE * SIZE);
        glow[REACH * SIZE + REACH].Should().Be(1f);
        float[] right = [.. Enumerable.Range(0, REACH + 1).Select(step => glow[REACH * SIZE + REACH + step])];
        right.Should().BeInDescendingOrder().And.OnlyHaveUniqueItems();
        right[^1].Should().Be(0f);
        glow.Zip(glow.Reverse(), (one, opposite) => MathF.Abs(one - opposite))
            .Should().OnlyContain(difference => difference < 0.0001f, "it is the same on every side");
    }

    [Fact]
    public void Glow_IsNothingForEmptyArt() =>
        ItemGlow.BuildStrengths([0u, 0u], 2, 1).Should().OnlyContain(strength => strength == 0f);

    private void Answer(params byte[] data)
    {
        var reader = new StackDataReader(data);
        _looks.ReadAnswer(ref reader);
    }
}
