#nullable enable
using ClassicUO.Configuration;
using FluentAssertions;
using Xunit;

namespace ClassicUO.UnitTests.Configuration;

/// <summary>The delay between item actions, and moving existing profiles off its old default</summary>
public class ObjectDelayTests
{
    [Theory]
    [InlineData(Profile.OLD_DEFAULT_OBJECT_DELAY, Profile.DEFAULT_OBJECT_DELAY)]
    [InlineData(750, 750)] // the player's own choice
    [InlineData(1100, 1100)]
    public void AnExistingProfile_OnlyMovesOffTheOldDefault(int saved, int expected)
    {
        var profile = new Profile { MoveMultiObjectDelay = saved };

        profile.AdoptFasterObjectDelay();

        profile.MoveMultiObjectDelay.Should().Be(expected);
    }

    [Fact]
    public void GoingBackToTheOldDelay_Lasts()
    {
        var profile = new Profile();
        profile.AdoptFasterObjectDelay();
        profile.MoveMultiObjectDelay = Profile.OLD_DEFAULT_OBJECT_DELAY;

        profile.AdoptFasterObjectDelay();

        profile.MoveMultiObjectDelay.Should().Be(Profile.OLD_DEFAULT_OBJECT_DELAY);
    }
}
