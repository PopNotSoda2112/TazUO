#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Xml;
using ClassicUO.Common.Enums;
using ClassicUO.Game.Data;
using ClassicUO.Game.Managers;
using ClassicUO.UnitTests.Fixtures;
using FluentAssertions;
using Xunit;

namespace ClassicUO.UnitTests.Game;

/// <summary>
///     The Cast School Spell macro action lists and casts spellschools.json spells by client ID, and survives a save
///     unchanged, including in a client that doesn't know the spell.
/// </summary>
[Collection(SpellsCustomCollection.Name)]
public class SchoolSpellMacroTests : IDisposable
{
    private const string SCHOOLS = """
        { "schools": [
            { "name": "Holy Man", "spells": [ { "id": 782, "name": "Smite" }, { "id": 775, "name": "Heavenly Light" } ] },
            { "name": "Witchcraft", "spells": [ { "id": 134, "name": "Disease Curing" } ] }
        ] }
        """;

    private readonly string _folder = Path.Combine(Path.GetTempPath(), "SchoolSpellMacroTests-" + Guid.NewGuid().ToString("N"));

    public SchoolSpellMacroTests()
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

    [Fact]
    public void TheActionNumberIsFixed()
    {
        ((int)MacroType.CastSchoolSpell).Should().Be(1000, "saved macros store the number");
    }

    [Fact]
    public void Label_NamesTheSpellOrTheUnknownId()
    {
        SchoolSpellMacro.Label(134).Should().Be("Witchcraft: Disease Curing");
        SchoolSpellMacro.Label(999).Should().Be("Unknown spell 999");
    }

    [Fact]
    public void Create_StartsAtTheFirstSpellWithTheSpellList()
    {
        MacroObject action = Macro.Create(MacroType.CastSchoolSpell);

        action.Should().BeOfType<MacroObjectString>().Which.Text.Should().Be("782");
        action.SubMenuType.Should().Be(SchoolSpellMacro.SUB_MENU_TYPE);
        SchoolSpellMacro.TryGetSpellId(action, out int spellId).Should().BeTrue();
        spellId.Should().Be(782);
    }

    [Fact]
    public void Create_WithNoSchoolsLoadedLeavesTheSpellUnset()
    {
        SpellsCustom.LoadFrom();

        MacroObject action = Macro.Create(MacroType.CastSchoolSpell);

        ((MacroObjectString)action).Text.Should().BeEmpty();
        SchoolSpellMacro.TryGetSpellId(action, out _).Should().BeFalse("an unset action casts nothing");
    }

    [Theory]
    [InlineData("")]
    [InlineData("abc")]
    [InlineData("-5")]
    [InlineData("0")]
    [InlineData(" 782")]
    public void TryGetSpellId_RejectsTextThatIsNotASpellId(string text)
    {
        SchoolSpellMacro.TryGetSpellId(new MacroObjectString(MacroType.CastSchoolSpell, MacroSubType.MSC_NONE, text), out _)
            .Should().BeFalse();
    }

    [Fact]
    public void TryGetSpellId_IgnoresOtherActions()
    {
        SchoolSpellMacro.TryGetSpellId(new MacroObjectString(MacroType.Say, MacroSubType.MSC_NONE, "782"), out _).Should().BeFalse();
        SchoolSpellMacro.TryGetSpellId(new MacroObject(MacroType.CastSchoolSpell, MacroSubType.MSC_NONE), out _).Should().BeFalse();
        SchoolSpellMacro.TryGetSpellId(null, out _).Should().BeFalse();
    }

    [Fact]
    public void SetSpell_PointsTheActionAtAnotherSpell()
    {
        MacroObjectString action = SchoolSpellMacro.Create(782);

        SchoolSpellMacro.SetSpell(action, 134);

        SchoolSpellMacro.TryGetSpellId(action, out int spellId).Should().BeTrue();
        spellId.Should().Be(134);
    }

    [Fact]
    public void CreateFastMacro_HoldsTheAction()
    {
        MacroObjectString action = SchoolSpellMacro.Create(775);

        Macro macro = Macro.CreateFastMacro("Heavenly Light", action);

        macro.Name.Should().Be("Heavenly Light");
        macro.Items.Should().BeSameAs(action);
    }

    [Fact]
    public void TryGetCastable_NeedsTheSpellInTheLoadedData()
    {
        MacroObjectString action = SchoolSpellMacro.Create(782);

        SchoolSpellMacro.TryGetCastable(action, out _).Should().BeTrue();
        SchoolSpellMacro.TryGetCastable(SchoolSpellMacro.Create(1), out _).Should().BeFalse("an ID the data lacks is not cast");
        SpellsCustom.LoadFrom();
        SchoolSpellMacro.TryGetCastable(action, out _).Should().BeFalse("without the data the ID could mean another spell");
        SchoolSpellMacro.TryGetSpellId(action, out int kept).Should().BeTrue();
        kept.Should().Be(782);
    }

    [Theory]
    [InlineData("65535", true)]
    [InlineData("65536", false)]
    [InlineData("65537", false)]
    public void TryGetSpellId_AcceptsOnlyIdsTheCastRequestCarries(string text, bool accepted)
    {
        SchoolSpellMacro.TryGetSpellId(new MacroObjectString(MacroType.CastSchoolSpell, MacroSubType.MSC_NONE, text), out _)
            .Should().Be(accepted);
    }

    [Fact]
    public void FastMacroName_IsSchoolAndSpellWhateverTheLanguage()
    {
        SpellsCustom.TryGet(134, out SpellDefinition? curing).Should().BeTrue();

        SchoolSpellMacro.FastMacroName(curing!).Should().Be("Witchcraft: Disease Curing");
    }

    [Fact]
    public void FirstSpellId_IsTheFirstLoadedSpell()
    {
        SchoolSpellMacro.FirstSpellId().Should().Be(782);
        SpellsCustom.LoadFrom();
        SchoolSpellMacro.FirstSpellId().Should().BeNull();
    }

    [Fact]
    public void Load_KeepsTheActionBetweenOthersAndInLoopsThroughASave()
    {
        // As official TazUO writes such a macro back: it keeps the code, sub-menu type and text it doesn't know
        const string XML = """
            <macro name="Mixed" key="0" alt="False" ctrl="False" shift="False">
              <actions>
                <action code="1" subcode="0" submenutype="2" text="hello" />
                <action code="1000" subcode="0" submenutype="3" text="782" />
                <loop loopcount="2" delaybetween="0">
                  <action code="1000" subcode="0" submenutype="3" text="134" />
                  <action code="1" subcode="0" submenutype="2" text="bye" />
                </loop>
              </actions>
            </macro>
            """;

        foreach (Macro macro in new[] { Load(XML), RoundTrip(Load(XML)) })
        {
            List<MacroObject> top = Actions(macro);
            top.Select(action => action.Code).Should().Equal(MacroType.Say, MacroType.CastSchoolSpell, MacroType.LoopContainer);
            SchoolSpellMacro.TryGetSpellId(top[1], out int first).Should().BeTrue();
            first.Should().Be(782);

            var loop = (MacroLoopContainer)top[2];
            loop.Items.Select(action => action.Code).Should().Equal(MacroType.CastSchoolSpell, MacroType.Say);
            SchoolSpellMacro.TryGetSpellId(loop.Items.First(), out int inLoop).Should().BeTrue();
            inLoop.Should().Be(134);
            loop.Items.First().SubMenuType.Should().Be(SchoolSpellMacro.SUB_MENU_TYPE);
        }
    }

    [Fact]
    public void SaveAndLoad_KeepTheAction()
    {
        var macro = new Macro("Smite");
        macro.PushToBack(SchoolSpellMacro.Create(782));

        MacroObject loaded = (MacroObject)RoundTrip(macro).Items;

        loaded.Code.Should().Be(MacroType.CastSchoolSpell);
        loaded.SubMenuType.Should().Be(SchoolSpellMacro.SUB_MENU_TYPE);
        SchoolSpellMacro.TryGetSpellId(loaded, out int spellId).Should().BeTrue();
        spellId.Should().Be(782);
    }

    [Fact]
    public void SaveAndLoad_KeepASpellTheDataLacks()
    {
        var macro = new Macro("Gone");
        macro.PushToBack(SchoolSpellMacro.Create(4242));
        SpellsCustom.LoadFrom();

        MacroObject loaded = (MacroObject)RoundTrip(macro).Items;

        SchoolSpellMacro.TryGetSpellId(loaded, out int spellId).Should().BeTrue();
        spellId.Should().Be(4242);
    }

    /// <summary>Writes a macro out and reads it back, as saving and restarting the client would</summary>
    /// <param name="macro">The macro to persist</param>
    /// <returns>The macro as it comes back.</returns>
    private static Macro RoundTrip(Macro macro)
    {
        var text = new StringWriter();

        using (var writer = new XmlTextWriter(text))
        {
            macro.Save(writer);
        }

        return Load(text.ToString(), macro.Name);
    }

    /// <summary>Reads a macro from one <c>&lt;macro&gt;</c> element's markup</summary>
    /// <param name="xml">The element, as text</param>
    /// <param name="name">The macro's name</param>
    /// <returns>The macro.</returns>
    private static Macro Load(string xml, string name = "Mixed")
    {
        var document = new XmlDocument();
        document.LoadXml(xml);
        var loaded = new Macro(name);
        loaded.Load(document.DocumentElement!);

        return loaded;
    }

    /// <summary>A macro's top-level actions, in order</summary>
    /// <param name="macro">The macro</param>
    /// <returns>The actions.</returns>
    private static List<MacroObject> Actions(Macro macro)
    {
        var actions = new List<MacroObject>();

        for (var action = (MacroObject?)macro.Items; action != null; action = (MacroObject?)action.Next)
            actions.Add(action);

        return actions;
    }
}
