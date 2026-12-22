#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using ClassicUO.Common.Enums;
using ClassicUO.Game.Data;
using ClassicUO.Game.Managers;
using ClassicUO.UnitTests.Fixtures;
using FluentAssertions;
using Xunit;

namespace ClassicUO.UnitTests.Game;

/// <summary>
///     The macro editors' one Cast Spell list: official and school spells as "School: Spell", schools alphabetical,
///     school spells by required skill then ID, official ones in book order, saved as the action official TazUO reads or as a school spell action.
/// </summary>
[Collection(SpellsCustomCollection.Name)]
public class CastSpellChoicesTests : IDisposable
{
    // Zealot takes Magery's ID 1 (Clumsy); Holy Man's spells are out of skill order in the file
    private const string SCHOOLS = """
        { "schools": [
            { "name": "Holy Man", "spells": [
                { "id": 782, "name": "Smite", "minSkill": 40 },
                { "id": 775, "name": "Heavenly Light", "minSkill": 10 },
                { "id": 771, "name": "Banish", "minSkill": 40 } ] },
            { "name": "Zealot", "spells": [ { "id": 1, "name": "Zeal" } ] }
        ] }
        """;

    private readonly string _folder = Path.Combine(Path.GetTempPath(), "CastSpellChoicesTests-" + Guid.NewGuid().ToString("N"));

    public CastSpellChoicesTests()
    {
        Directory.CreateDirectory(_folder);
        string file = Path.Combine(_folder, SpellsCustom.FILE_NAME);
        File.WriteAllText(file, SCHOOLS);
        SpellsCustom.LoadFrom(file);
    }

    public void Dispose()
    {
        SpellsCustom.LoadFrom();
        Directory.Delete(_folder, true);
    }

    [Theory]
    [InlineData(MacroSubType.Clumsy, 1)]
    [InlineData(MacroSubType.Earthquake, 57)]
    [InlineData(MacroSubType.AnimateDead, 101)]
    [InlineData(MacroSubType.CleanseByFire, 201)]
    [InlineData(MacroSubType.HonorableExecution, 401)]
    [InlineData(MacroSubType.FocusAttack, 501)]
    [InlineData(MacroSubType.ArcaneCircle, 601)]
    [InlineData(MacroSubType.NetherBolt, 678)]
    [InlineData(MacroSubType.RisingColossus, 693)]
    public void TryGetCastSpellId_MapsTheCastSpellRange(MacroSubType sub, int spellId)
    {
        CastSpellChoices.TryGetCastSpellId(sub, out int mapped).Should().BeTrue();
        mapped.Should().Be(spellId);
    }

    [Fact]
    public void TryGetCastSpellId_RunsTheSavedEntriesPastTheRangeAndNothingBeyond()
    {
        // The Mastery spell icon's fast macro saves these
        CastSpellChoices.TryGetCastSpellId(MacroSubType.Hostile, out int first).Should().BeTrue();
        first.Should().Be(700);
        CastSpellChoices.TryGetCastSpellId(MacroSubType.Hostile + 7, out int last).Should().BeTrue();
        last.Should().Be(707);

        CastSpellChoices.TryGetCastSpellId(MacroSubType.Hostile + 8, out _).Should().BeFalse();
        CastSpellChoices.TryGetCastSpellId(MacroSubType.MSC_NONE, out _).Should().BeFalse();
    }

    [Fact]
    public void Build_SortsSchoolsAlphabeticallySchoolSpellsBySkillAndOfficialOnesInBookOrder()
    {
        List<CastSpellChoice> choices = CastSpellChoices.Build();
        List<string> schools = choices.Select(School).Distinct().ToList();

        schools.Should().BeInAscendingOrder(StringComparer.OrdinalIgnoreCase);
        choices.Where(choice => School(choice) == "Holy Man").Select(choice => choice.Label)
            .Should().Equal("Holy Man: Heavenly Light", "Holy Man: Banish", "Holy Man: Smite");
        // Bushido gives later spells lower skill needs, so skill order would differ from book order
        foreach (IGrouping<string, CastSpellChoice> book in choices.Where(choice => choice.OfficialSub != null).GroupBy(School))
            book.Select(choice => choice.SpellId).Should().BeInAscendingOrder(book.Key + " keeps book order");
    }

    [Fact]
    public void Build_SavesOfficialSpellsAsCastSpellSubTypesAndSchoolSpellsAsIds()
    {
        List<CastSpellChoice> choices = CastSpellChoices.Build();

        CastSpellChoice earthquake = choices.Single(choice => choice.OfficialSub == MacroSubType.Earthquake);
        earthquake.SpellId.Should().Be(57);
        earthquake.Label.Should().EndWith(": Earthquake");

        choices.Single(choice => choice.Label == "Zealot: Zeal").OfficialSub.Should().BeNull();
    }

    [Fact]
    public void Build_LeavesOutOfficialSpellsASchoolSpellHides()
    {
        List<CastSpellChoice> choices = CastSpellChoices.Build();

        choices.Should().NotContain(choice => choice.OfficialSub == MacroSubType.Clumsy, "the server would cast Zeal");
        choices.Where(choice => choice.SpellId == 1).Should().ContainSingle().Which.Label.Should().Be("Zealot: Zeal");
        choices.Should().NotContain(
            choice => choice.OfficialSub != null && choice.SpellId >= 678,
            "R&R has no Mysticism, Mastery has its own action and retired Mysticism entries cast nothing"
        );
    }

    [Fact]
    public void Find_ShowsAHiddenOfficialSpellAsTheSchoolSpellItCasts()
    {
        List<CastSpellChoice> choices = CastSpellChoices.Build();
        int count = choices.Count;

        int index = CastSpellChoices.Find(choices, new MacroObject(MacroType.CastSpell, MacroSubType.Clumsy));

        choices.Should().HaveCount(count);
        choices[index].Label.Should().Be("Zealot: Zeal");
    }

    [Fact]
    public void Find_KeepsASavedMasteryCastListedUnderItsOwnLabel()
    {
        List<CastSpellChoice> choices = CastSpellChoices.Build();
        int count = choices.Count;

        int index = CastSpellChoices.Find(choices, new MacroObject(MacroType.CastSpell, MacroSubType.Hostile + 1));

        index.Should().Be(0);
        choices.Should().HaveCount(count + 1);
        choices[0].Should().Be(choices[0] with { SpellId = 701, OfficialSub = MacroSubType.Hostile + 1 });
        choices[0].Label.Should().EndWith(": Inspire");
    }

    [Fact]
    public void Find_KeepsASavedMysticismCastListedUnderItsOwnLabel()
    {
        List<CastSpellChoice> choices = CastSpellChoices.Build();
        int count = choices.Count;

        CastSpellChoices.Find(choices, new MacroObject(MacroType.CastSpell, MacroSubType.NetherBolt)).Should().Be(0);
        choices.Should().HaveCount(count + 1);
        choices[0].Label.Should().EndWith(": Nether Bolt");
    }

    [Fact]
    public void Find_ShowsASavedCastOfAnIdNoSpellHasAsUnknown()
    {
        List<CastSpellChoice> choices = CastSpellChoices.Build();

        CastSpellChoices.Find(choices, new MacroObject(MacroType.CastSpell, MacroSubType.Hostile)).Should().Be(0);
        choices[0].Label.Should().Be("Unknown spell 700");
    }

    [Fact]
    public void Find_LocatesEitherKindAndKeepsAnUnknownSchoolSpell()
    {
        List<CastSpellChoice> choices = CastSpellChoices.Build();

        int earthquake = CastSpellChoices.Find(choices, new MacroObject(MacroType.CastSpell, MacroSubType.Earthquake));
        choices[earthquake].SpellId.Should().Be(57);

        int smite = CastSpellChoices.Find(choices, SchoolSpellMacro.Create(782));
        choices[smite].Label.Should().Be("Holy Man: Smite");

        int count = choices.Count;
        CastSpellChoices.Find(choices, SchoolSpellMacro.Create(4242)).Should().Be(0);
        choices.Should().HaveCount(count + 1);
        choices[0].Label.Should().Be("Unknown spell 4242");

        CastSpellChoices.Find(choices, SchoolSpellMacro.Create(null)).Should().Be(-1, "an unset action has no spell");
    }

    [Fact]
    public void Apply_ChangesAnActionInPlaceOrReplacesItWithTheOtherKind()
    {
        List<CastSpellChoice> choices = CastSpellChoices.Build();
        CastSpellChoice earthquake = choices.Single(choice => choice.OfficialSub == MacroSubType.Earthquake);
        CastSpellChoice smite = choices.Single(choice => choice.Label == "Holy Man: Smite");
        CastSpellChoice banish = choices.Single(choice => choice.Label == "Holy Man: Banish");

        var official = new MacroObject(MacroType.CastSpell, MacroSubType.Feeblemind);
        CastSpellChoices.Apply(official, earthquake).Should().BeNull();
        official.SubCode.Should().Be(MacroSubType.Earthquake);

        MacroObject? toSchool = CastSpellChoices.Apply(official, smite);
        SchoolSpellMacro.TryGetSpellId(toSchool, out int schoolSpell).Should().BeTrue();
        schoolSpell.Should().Be(782);

        CastSpellChoices.Apply(toSchool!, banish).Should().BeNull();
        SchoolSpellMacro.TryGetSpellId(toSchool, out schoolSpell).Should().BeTrue();
        schoolSpell.Should().Be(771);

        MacroObject? toOfficial = CastSpellChoices.Apply(toSchool!, earthquake);
        toOfficial!.Code.Should().Be(MacroType.CastSpell);
        toOfficial.SubCode.Should().Be(MacroSubType.Earthquake);
    }

    private static string School(CastSpellChoice choice) => choice.Label[..choice.Label.LastIndexOf(": ", StringComparison.Ordinal)];
}
