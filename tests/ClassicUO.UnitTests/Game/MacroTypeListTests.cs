#nullable enable
using ClassicUO.Common.Enums;
using ClassicUO.Game.Managers;
using FluentAssertions;
using Xunit;

namespace ClassicUO.UnitTests.Game;

/// <summary>The macro editors' type list: hidden types, the type an action shows as, and per-row additions</summary>
public class MacroTypeListTests
{
    private static readonly MacroType[] _offered = [MacroType.None, MacroType.Say, MacroType.CastSpell];

    [Fact]
    public void IsHidden_HidesSchoolSpellAndMasteryActionsOnly()
    {
        MacroTypeList.IsHidden(MacroType.CastSchoolSpell).Should().BeTrue();
        MacroTypeList.IsHidden(MacroType.CastMasterySpell).Should().BeTrue();
        MacroTypeList.IsHidden(MacroType.CastSpell).Should().BeFalse();
        MacroTypeList.IsHidden(MacroType.Say).Should().BeFalse();
    }

    [Fact]
    public void ListedType_ShowsBothSpellActionsAsCastSpell()
    {
        MacroTypeList.ListedType(SchoolSpellMacro.Create(782)).Should().Be(MacroType.CastSpell);
        MacroTypeList.ListedType(new MacroObject(MacroType.CastSpell, MacroSubType.Clumsy)).Should().Be(MacroType.CastSpell);
        MacroTypeList.ListedType(new MacroObject(MacroType.CastMasterySpell, MacroSubType.Inspire))
            .Should().Be(MacroType.CastMasterySpell);
    }

    [Fact]
    public void RowTypes_AddsOnlyTheActionsOwnHiddenType()
    {
        MacroTypeList.RowTypes(_offered, new MacroObject(MacroType.CastMasterySpell, MacroSubType.Inspire))
            .Should().Equal(MacroType.None, MacroType.Say, MacroType.CastSpell, MacroType.CastMasterySpell);

        MacroTypeList.RowTypes(_offered, SchoolSpellMacro.Create(782)).Should().BeSameAs(_offered, "it shows as Cast Spell");
        MacroTypeList.RowTypes(_offered, new MacroObject(MacroType.Say, MacroSubType.MSC_NONE)).Should().BeSameAs(_offered);
    }

    [Fact]
    public void SameListedType_TreatsBothSpellActionsAsCastSpell()
    {
        MacroTypeList.SameListedType(MacroType.CastSpell, MacroType.CastSchoolSpell).Should().BeTrue();
        MacroTypeList.SameListedType(MacroType.Say, MacroType.Say).Should().BeTrue();
        MacroTypeList.SameListedType(MacroType.CastSpell, MacroType.CastMasterySpell).Should().BeFalse();
    }
}
