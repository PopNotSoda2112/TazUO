#nullable enable
using ClassicUO.Configuration;
using ClassicUO.Game;
using ClassicUO.Game.Data;
using ClassicUO.Game.Managers;
using ClassicUO.Game.UI.Gumps;
using FluentAssertions;
using Xunit;
using Kind = ClassicUO.Game.Managers.ContainerStyleChoices.Kind;

namespace ClassicUO.UnitTests.Game.Managers;

/// <summary>Which window a container opens in, and which items count as kept</summary>
public class ContainerStyleChoicesTests
{
    [Fact]
    public void BackpackAndBank_FollowTheirOwnOption()
    {
        var profile = new Profile
        {
            BackpackContainerStyle = ContainerStyleOverride.Grid,
            BankContainerStyle = ContainerStyleOverride.Original
        };

        foreach (ContainerStyle others in new[] { ContainerStyle.Grid, ContainerStyle.Original })
        {
            profile.ContainerStyle = others;

            ContainerStyleChoices.OpensAsGrid(profile, Kind.Backpack, null).Should().BeTrue();
            ContainerStyleChoices.OpensAsGrid(profile, Kind.Bank, null).Should().BeFalse();
            ContainerStyleChoices.OpensAsGrid(profile, Kind.Other, null).Should().Be(others == ContainerStyle.Grid);
        }
    }

    [Theory]
    [InlineData(ContainerStyle.Grid, false, true)]
    [InlineData(ContainerStyle.Grid, true, false)]
    [InlineData(ContainerStyle.Original, false, false)]
    public void WithoutAChoice_EverythingFollowsTheGeneralPreference(ContainerStyle style, bool originalView, bool grid)
    {
        var profile = new Profile { ContainerStyle = style, GridContainersDefaultToOldStyleView = originalView };

        foreach (Kind kind in new[] { Kind.Backpack, Kind.Bank, Kind.Other })
            ContainerStyleChoices.OpensAsGrid(profile, kind, null).Should().Be(grid, kind.ToString());
    }

    [Fact]
    public void AnyOtherContainer_RemembersItsOwnView()
    {
        var profile = new Profile { ContainerStyle = ContainerStyle.Original };
        ContainerStyleChoices.OpensAsGrid(profile, Kind.Other, false).Should().BeTrue();

        profile.ContainerStyle = ContainerStyle.Grid;
        ContainerStyleChoices.OpensAsGrid(profile, Kind.Other, true).Should().BeFalse();
    }

    [Fact]
    public void Corpses_FollowOnlyTheirOption()
    {
        var profile = new Profile { ContainerStyle = ContainerStyle.Original, CorpseContainerStyle = CorpseContainerStyle.Grid };
        ContainerStyleChoices.OpensAsGrid(profile, Kind.Corpse, true).Should().BeTrue();

        profile.CorpseContainerStyle = CorpseContainerStyle.OldGridLootAndContainer;
        ContainerStyleChoices.OpensAsGrid(profile, Kind.Corpse, null).Should().BeFalse("it follows the other containers");
    }

    [Theory]
    [InlineData("Weight: 1 stone\n<BASEFONT COLOR=#FF0000>[Kept]</BASEFONT>\nDurability 5 / 5", (int)ClilocValues.BracketedNote, true)] // in red
    [InlineData("<BASEFONT COLOR=#FF0000>[Magic]</BASEFONT>", (int)ClilocValues.BracketedNote, false)] // another coloured note
    [InlineData("Weight: 1 stone\nKept", (int)ClilocValues.BracketedNote, true)] // Frost and Ember's cliloc file
    [InlineData("Weight: 1 stone\n[Kept]", (int)ClilocValues.BracketedNote, true)] // the original one
    [InlineData("Kept", 1072788, false)] // the words alone, such as an engraving
    [InlineData("[Magic]", (int)ClilocValues.BracketedNote, false)] // another note
    [InlineData("Magic\nKept by a friend", (int)ClilocValues.BracketedNote, false)] // another note, beside an engraving
    public void IsKept_NeedsTheServersNote(string data, int cliloc, bool kept)
    {
        var properties = new World().OPL;
        properties.IsKept(1).Should().BeFalse("its tooltip hasn't arrived");

        typeof(ObjectPropertiesListManager)
            .GetField("_itemsProperties", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!
            .GetValue(properties)
            .As<System.Collections.Generic.Dictionary<uint, ItemProperty>>()[1] =
            new ItemProperty { Serial = 1, Name = "A Sword", Data = data, Clilocs = [cliloc] };

        properties.IsKept(1).Should().Be(kept);
    }

    [Theory]
    [InlineData(0x091A, true)]
    [InlineData(0x092E, true)]
    [InlineData(0x003C, false)]
    public void GameBoards_NeverOpenAsAGrid(int graphic, bool board) =>
        ContainerGump.IsGameBoard((ushort)graphic).Should().Be(board);
}
