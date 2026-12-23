using System;
using System.IO;
using System.Linq;
using System.Xml;
using ClassicUO.Game.Data;
using ClassicUO.Game.Managers;
using ClassicUO.Game.UI.Gumps;
using ClassicUO.UnitTests.Fixtures;
using FluentAssertions;
using Xunit;

namespace ClassicUO.UnitTests.Game;

/// <summary>
///     Custom spell schools come from spellschools.json and shadow official spells that share an ID, so every lookup
///     (casting, bars, search) sees one spell per ID.
/// </summary>
[Collection(SpellsCustomCollection.Name)]
public class SpellsCustomTests : IDisposable
{
    private const string HOLY_MAN = """
        { "schools": [ { "name": "Holy Man", "spells": [
            { "id": 782, "name": "Smite", "powerWords": "Percutiat", "icons": [ { "gump": 2416, "hue": 1071 } ],
              "manaCost": 20, "minSkill": 40, "tithingCost": 80, "targetType": "Harmful" },
            { "id": 775, "name": "Heavenly Light", "icons": [ { "gump": 2409 } ], "targetType": "Beneficial" },
        ] } ] }
        """;

    private readonly string _folder = Path.Combine(Path.GetTempPath(), "SpellsCustomTests-" + Guid.NewGuid().ToString("N"));

    public SpellsCustomTests() => Directory.CreateDirectory(_folder);

    public void Dispose()
    {
        SpellsCustom.LoadFrom();
        Directory.Delete(_folder, true);
    }

    [Fact]
    public void LoadFrom_ReadsSchoolsAndSpellsInFileOrder()
    {
        SpellsCustom.LoadFrom(Write("a.json", HOLY_MAN));

        SpellsCustom.Schools.Should().ContainSingle().Which.Name.Should().Be("Holy Man");
        SpellsCustom.AllSpells.Select(s => s.Name).Should().Equal("Smite", "Heavenly Light");

        SpellsCustom.TryGet(782, out SpellDefinition smite).Should().BeTrue();
        smite.PowerWords.Should().Be("Percutiat");
        smite.GumpIconID.Should().Be(2416);
        smite.GumpIconSmallID.Should().Be(2416, "the small icon is the first icon too");
        smite.ManaCost.Should().Be(20);
        smite.MinSkill.Should().Be(40);
        smite.TithingCost.Should().Be(80);
        smite.TargetType.Should().Be(TargetType.Harmful);
    }

    [Fact]
    public void CustomSpells_ShadowOfficialSpellsWithTheSameId()
    {
        SpellDefinition official = SpellDefinition.FullIndexGetSpell(701);
        SpellsCustom.LoadFrom(Write("b.json", """{ "schools": [ { "name": "Test", "spells": [ { "id": 701, "name": "Custom" } ] } ] }"""));

        SpellDefinition.FullIndexGetSpell(701).Name.Should().Be("Custom");
        SpellDefinition[] all = SpellDefinition.GetAllSpells();
        all.Where(s => s.ID == 701).Select(s => s.Name).Should().Equal("Custom");
        all[0].Name.Should().Be("Custom", "custom spells come first");

        SpellsCustom.LoadFrom();
        SpellDefinition.FullIndexGetSpell(701).Should().BeSameAs(official, "the official spell returns once the custom one is gone");
    }

    [Fact]
    public void LoadFrom_LaterFileReplacesAnIdAndDropsEmptiedSchools()
    {
        string first = Write("first.json", """{ "schools": [ { "name": "Old", "spells": [ { "id": 900, "name": "A" } ] } ] }""");
        string second = Write("second.json", """{ "schools": [ { "name": "New", "spells": [ { "id": 900, "name": "B" } ] } ] }""");

        SpellsCustom.LoadFrom(first, second);

        SpellsCustom.Schools.Select(s => s.Name).Should().Equal("New");
        SpellsCustom.AllSpells.Should().ContainSingle().Which.Name.Should().Be("B");
    }

    [Fact]
    public void LoadFrom_SkipsInvalidSpellsAndUnreadableOrMissingFiles()
    {
        string broken = Write("broken.json", "{ not json");
        string mixed = Write(
            "mixed.json",
            """
            { "schools": [ { "name": "S", "spells": [ { "id": 0, "name": "NoId" }, { "id": 70000, "name": "TooBig" },
                { "id": 5, "name": "" }, { "id": 901, "name": "Good" } ] } ] }
            """
        );

        SpellsCustom.LoadFrom(broken, Path.Combine(_folder, "missing.json"), string.Empty, mixed);

        SpellsCustom.AllSpells.Select(s => s.Name).Should().Equal("Good");
    }

    [Fact]
    public void LoadFrom_ReplacesEverythingLoadedBefore()
    {
        SpellsCustom.LoadFrom(Write("a.json", HOLY_MAN));
        SpellsCustom.LoadFrom();

        SpellsCustom.Schools.Should().BeEmpty();
        SpellsCustom.Contains(782).Should().BeFalse();
    }

    [Fact]
    public void LoadFrom_RemovesItsPowerWordsOnReloadAndGivesOfficialOnesBack()
    {
        SpellDefinition greaterHeal = SpellsMagery.GetSpell(29);
        SpellDefinition.WordToTargettype["In Vas Mani"].Should().BeSameAs(greaterHeal);
        SpellsCustom.LoadFrom(Write(
            "a.json",
            """
            { "schools": [ { "name": "S", "spells": [ { "id": 900, "name": "Mine", "powerWords": "In Vas Mani" },
                { "id": 901, "name": "Other", "powerWords": "Novum Verbum" } ] } ] }
            """
        ));

        SpellDefinition.WordToTargettype["In Vas Mani"].ID.Should().Be(900);
        SpellDefinition.WordToTargettype["Novum Verbum"].ID.Should().Be(901);

        SpellsCustom.LoadFrom();

        SpellDefinition.WordToTargettype["In Vas Mani"].Should().BeSameAs(greaterHeal);
        SpellDefinition.WordToTargettype.ContainsKey("Novum Verbum").Should().BeFalse();
    }

    [Fact]
    public void LoadFrom_DropsThePowerWordsOfASpellALaterFileReplaced()
    {
        string first = Write("first.json", """{ "schools": [ { "name": "S", "spells": [ { "id": 900, "name": "A", "powerWords": "Old Words" } ] } ] }""");
        string second = Write("second.json", """{ "schools": [ { "name": "S", "spells": [ { "id": 900, "name": "B", "powerWords": "New Words" } ] } ] }""");

        SpellsCustom.LoadFrom(first, second);

        SpellDefinition.WordToTargettype.ContainsKey("Old Words").Should().BeFalse();
        SpellDefinition.WordToTargettype["New Words"].Name.Should().Be("B");
    }

    [Fact]
    public void LoadFrom_KeepsPowerWordsASurvivingSpellShares()
    {
        string first = Write(
            "first.json",
            """
            { "schools": [ { "name": "S", "spells": [ { "id": 901, "name": "Keeper", "powerWords": "Shared Words" },
                { "id": 900, "name": "Old", "powerWords": "Shared Words" } ] } ] }
            """
        );
        string second = Write("second.json", """{ "schools": [ { "name": "S", "spells": [ { "id": 900, "name": "New", "powerWords": "New Words" } ] } ] }""");

        SpellsCustom.LoadFrom(first, second);

        SpellDefinition.WordToTargettype["Shared Words"].Name.Should().Be("Keeper");
    }

    [Fact]
    public void ReadSlot_KeepsALegacySpellId()
    {
        var doc = new XmlDocument();
        XmlElement cell = doc.CreateElement("control");
        cell.SetAttribute("spellid", "302");

        BarXml.ReadSlot(cell).SpellId.Should().Be(302);
    }

    [Fact]
    public void TryGetPictured_FindsTheSpellByIconAndName()
    {
        SpellsCustom.LoadFrom(Write("a.json", HOLY_MAN));

        SpellsCustom.TryGetPictured(2416, "SMITE", out SpellDefinition smite).Should().BeTrue("names match case-insensitively");
        smite.Name.Should().Be("Smite");
        SpellsCustom.TryGetPictured(2416, "Purity of Body", out _).Should().BeFalse("another book may reuse the icon");
        SpellsCustom.TryGetPictured(0x8C0, "Smite", out _).Should().BeFalse("the icon must be the spell's own");

        SpellsCustom.LoadFrom();
        SpellsCustom.TryGetPictured(2416, "Smite", out _).Should().BeFalse();
    }

    [Fact]
    public void GetIcon_GivesTheFirstIconInTheTintAServerPictureIsDrawnIn()
    {
        SpellsCustom.LoadFrom(Write("a.json", HOLY_MAN));
        SpellsCustom.TryGet(782, out SpellDefinition smite);
        SpellsCustom.TryGet(775, out SpellDefinition light);

        SpellsCustom.GetIcon(smite).Graphic.Should().Be(2416);
        SpellsCustom.GetIcon(smite).Hue.Should().Be(1072, "a server gumppic's hue is drawn one higher");
        SpellsCustom.GetIcon(light).Hue.Should().Be(0);

        SpellDefinition official = SpellsMagery.GetSpell(29);
        SpellsCustom.GetIcon(official).Graphic.Should().Be((ushort)official.GumpIconSmallID);
        SpellsCustom.GetIcon(official).Hue.Should().Be(0);
        SpellsCustom.GetIcon(null).Graphic.Should().Be(0);
    }

    [Fact]
    public void TryGetPictured_FindsASpellByAnyOfItsIconsAndDropsUnusableOnes()
    {
        SpellsCustom.LoadFrom(Write("e.json", ELEMENTAL));

        foreach (int icon in new[] { 11477, 11509, 11541, 11573 })
            SpellsCustom.TryGetPictured(icon, "Elemental Armor", out _).Should().BeTrue($"icon {icon} is one of its pictures");

        SpellsCustom.TryGetPictured(0, "Elemental Armor", out _).Should().BeFalse();
        SpellsCustom.TryGet(301, out SpellDefinition spell);
        spell.GumpIconID.Should().Be(11477, "the unusable icons listed first were dropped");
    }

    [Fact]
    public void GetIcon_PrefersTheIconThisCharactersBookShowed()
    {
        SpellsCustom.LoadFrom(Write("e.json", ELEMENTAL));
        SpellsCustom.TryGet(301, out SpellDefinition armor);
        string fire = Path.Combine(_folder, "fire-mage"), water = Path.Combine(_folder, "water-mage");
        Directory.CreateDirectory(fire);
        Directory.CreateDirectory(water);

        try
        {
            SetProfilePath(fire);
            SpellsCustom.GetIcon(armor).Graphic.Should().Be(11477, "nothing is remembered yet");
            SpellIconMemory.Remember(301, 11541);
            SpellsCustom.GetIcon(armor).Graphic.Should().Be(11541);

            SetProfilePath(water);
            SpellsCustom.GetIcon(armor).Graphic.Should().Be(11477, "each character remembers its own");
            SpellIconMemory.Remember(301, 12345);
            SpellsCustom.GetIcon(armor).Graphic.Should().Be(11477, "a remembered icon the spell doesn't list is ignored");

            SetProfilePath(fire);
            SpellsCustom.GetIcon(armor).Graphic.Should().Be(11541, "read back from the character's file");
        }
        finally
        {
            SetProfilePath(null);
        }
    }

    [Fact]
    public void EveryOfficialSpell_ResolvesBackToItself()
    {
        SpellsCustom.LoadFrom();

        foreach (SpellDefinition spell in SpellDefinition.GetAllSpells().Where(s => s.ID >= 1))
            SpellDefinition.FullIndexGetSpell(spell.ID).ID.Should().Be(spell.ID, $"{spell.Name} must survive the slot's exact-ID check");
    }

    [Fact]
    public void GetOfferedSpells_LeavesOutMysticismAndMasteryButScriptsAndIdsStillFindThem()
    {
        SpellsCustom.LoadFrom();
        SpellDefinition[] searched = SpellDefinition.GetOfferedSpells();

        searched.Should().NotIntersectWith(SpellsMysticism.GetAllSpells.Values);
        searched.Should().NotIntersectWith(SpellsMastery.GetAllSpells.Values);
        searched.Should().Contain(SpellsMagery.GetAllSpells.Values).And.Contain(SpellsSpellweaving.GetAllSpells.Values);

        SpellDefinition.GetAllSpells().Should().Contain(SpellsMysticism.GetAllSpells.Values)
            .And.Contain(SpellsMastery.GetAllSpells.Values, "scripts cast by name");

        // Saved cells and macros find their spell by ID
        SpellDefinition.FullIndexGetSpell(678).Should().NotBe(SpellDefinition.EmptySpell);
        SpellDefinition.FullIndexGetSpell(701).Should().NotBe(SpellDefinition.EmptySpell);
    }

    [Fact]
    public void Schools_ReadBeforeAReloadStayUnchanged()
    {
        SpellsCustom.LoadFrom(Write("a.json", HOLY_MAN));
        var before = SpellsCustom.Schools;

        SpellsCustom.LoadFrom();

        before.Should().ContainSingle().Which.Spells.Should().HaveCount(2);
    }

    [Fact]
    public void ReadSlot_KeepsASpellIdNothingDefines()
    {
        var doc = new XmlDocument();
        XmlElement cell = doc.CreateElement("control");
        cell.SetAttribute("slottype", ((int)CounterBarSlotType.Spell).ToString());
        cell.SetAttribute("spellid", "902");

        CounterBarSlot slot = BarXml.ReadSlot(cell);

        slot.Type.Should().Be(CounterBarSlotType.Spell);
        slot.SpellId.Should().Be(902, "a missing spellschools.json must not cost the player the slot at the next save");
    }

    [Fact]
    public void ReadSlot_KeepsAnIdTheOfficialLookupWouldMapElsewhere()
    {
        var doc = new XmlDocument();
        XmlElement cell = doc.CreateElement("control");
        cell.SetAttribute("slottype", ((int)CounterBarSlotType.Spell).ToString());
        cell.SetAttribute("spellid", "301");

        CounterBarSlot slot = BarXml.ReadSlot(cell);

        slot.SpellId.Should().Be(301);
        slot.Spell.Should().BeSameAs(SpellDefinition.EmptySpell, "301 is not Bushido's 401, whatever the range lookup says");
    }

    private const string ELEMENTAL = """
        { "schools": [ { "name": "Elementalism", "spells": [
            { "id": 301, "name": "Elemental Armor", "icons": [ { "gump": 0 }, { "gump": 70000 },
              { "gump": 11477 }, { "gump": 11509 }, { "gump": 11541 }, { "gump": 11573 } ] }
        ] } ] }
        """;

    private static void SetProfilePath(string path) =>
        typeof(ClassicUO.Configuration.ProfileManager).GetProperty("ProfilePath")!.SetValue(null, path);

    private string Write(string name, string json)
    {
        string path = Path.Combine(_folder, name);
        File.WriteAllText(path, json);
        return path;
    }
}
