#nullable enable
using System;
using System.Collections.Generic;
using ClassicUO.Common.Enums;
using ClassicUO.Configuration;
using ClassicUO.Game.Data;

namespace ClassicUO.Game.Managers
{
    /// <summary>
    /// The macro editors' one Cast Spell list: official spells and <see cref="SpellsCustom"/> school spells, each shown
    /// as "School: Spell", schools alphabetical, each school's spells by required skill and then spell ID (the
    /// official schools have no skill data, so their spells keep book order: Magery's circles).
    /// </summary>
    /// <remarks>
    /// The list hides how each is saved: an official spell is a <see cref="MacroType.CastSpell"/> action with its
    /// fixed <see cref="MacroSubType"/>, which official TazUO also reads; a school spell is a
    /// <see cref="SchoolSpellMacro"/> action. Picking from the list turns the action into the right one. An official
    /// spell whose ID a school spell uses is left out: the server would cast the school spell. So are Mysticism, which
    /// R&amp;R lacks, and Mastery, which has its own action.
    /// </remarks>
    public static class CastSpellChoices
    {
        #region Private members

        // Spells per official spellbook in the Cast Spell MacroSubType range, in order. Mysticism's 30 include
        // retired entries that map to no spell.
        private static readonly int[] _officialCounts =
        [
            Constants.SPELLBOOK_1_SPELLS_COUNT,
            Constants.SPELLBOOK_2_SPELLS_COUNT,
            Constants.SPELLBOOK_3_SPELLS_COUNT,
            Constants.SPELLBOOK_4_SPELLS_COUNT,
            Constants.SPELLBOOK_5_SPELLS_COUNT,
            Constants.SPELLBOOK_6_SPELLS_COUNT,
            Constants.SPELLBOOK_7_SPELLS_COUNT
        ];

        #endregion

        #region Public methods

        /// <summary>Whether an action is one the Cast Spell list edits</summary>
        /// <param name="action">Any macro action</param>
        /// <returns>True for a Cast Spell or Cast School Spell action.</returns>
        public static bool IsCastSpell(MacroObject? action) =>
            action is { Code: MacroType.CastSpell or MacroType.CastSchoolSpell };

        /// <summary>The spell ID a Cast Spell action's sub-type casts</summary>
        /// <param name="sub">A saved Cast Spell sub-type</param>
        /// <param name="spellId">The spell's ID, or 0</param>
        /// <returns>False past the official books' 151 entries; their retired Mysticism entries map to IDs no spell has.</returns>
        /// <remarks>
        /// The 151 entries reach 8 past the Cast Spell range, into the Select group (Hostile casts 700). Saved macros use
        /// them (the Mastery spell icon's fast macro), so running them keeps working; the list offers only the range.
        /// </remarks>
        public static bool TryGetCastSpellId(MacroSubType sub, out int spellId)
        {
            spellId = 0;

            int index = sub - MacroSubType.Clumsy + 1;
            int total = 0;

            for (int book = 0; book < _officialCounts.Length; book++)
            {
                total += _officialCounts[book];

                if (index < 1 || index > total)
                    continue;

                spellId = index - (total - _officialCounts[book]) + book * 100;

                // The books after Chivalry (2) skip the unused 300 block; Mysticism starts at 678, not 701
                if (book > 2)
                    spellId += 100;

                if (book == 6)
                    spellId -= 23;

                return true;
            }

            return false;
        }

        /// <summary>The full list, sorted for display</summary>
        /// <returns>A new list.</returns>
        public static List<CastSpellChoice> Build()
        {
            var schools = new List<(string Name, List<CastSpellChoice> Spells)>();

            foreach (CustomSpellSchool school in SpellsCustom.Schools)
                schools.Add((school.Name, Sorted(school.Name, school.Spells, null)));

            Dictionary<int, MacroSubType> officialSubs = OfficialSubTypes();
            AddOfficial(schools, "spellschool_magery", SpellsMagery.GetAllSpells.Values, officialSubs);
            AddOfficial(schools, "spellschool_necromancy", SpellsNecromancy.GetAllSpells.Values, officialSubs);
            AddOfficial(schools, "spellschool_chivalry", SpellsChivalry.GetAllSpells.Values, officialSubs);
            AddOfficial(schools, "spellschool_bushido", SpellsBushido.GetAllSpells.Values, officialSubs);
            AddOfficial(schools, "spellschool_ninjitsu", SpellsNinjitsu.GetAllSpells.Values, officialSubs);
            AddOfficial(schools, "spellschool_spellweaving", SpellsSpellweaving.GetAllSpells.Values, officialSubs);

            // Not Mysticism: R&R has none, so its spells would only fail. Hard-coded: the client can't ask the server.

            schools.Sort((first, second) => StringComparer.OrdinalIgnoreCase.Compare(first.Name, second.Name));

            var choices = new List<CastSpellChoice>();

            foreach ((string _, List<CastSpellChoice> spells) in schools)
                choices.AddRange(spells);

            return choices;
        }

        /// <summary>
        /// Finds an action's spell in a list. An official spell a school spell hides finds that school spell. Any other
        /// spell the list lacks (one the loaded data doesn't have, a Mastery one) is put first under its own label, so
        /// opening an editor never changes it.
        /// </summary>
        /// <param name="choices">A list from <see cref="Build"/>; may get the placeholder</param>
        /// <param name="action">A Cast Spell or Cast School Spell action</param>
        /// <returns>The index of its spell, or -1 for an action with no spell set.</returns>
        public static int Find(List<CastSpellChoice> choices, MacroObject action)
        {
            CastSpellChoice? current = Describe(action);

            if (current == null)
                return -1;

            for (int i = 0; i < choices.Count; i++)
                if (choices[i].OfficialSub == current.Value.OfficialSub && choices[i].SpellId == current.Value.SpellId)
                    return i;

            // An official spell a school spell hides: the server casts the school spell for that ID
            if (current.Value.OfficialSub != null)
                for (int i = 0; i < choices.Count; i++)
                    if (choices[i].OfficialSub == null && choices[i].SpellId == current.Value.SpellId)
                        return i;

            choices.Insert(0, current.Value);

            return 0;
        }

        /// <summary>Points an action at a picked spell</summary>
        /// <param name="action">A Cast Spell or Cast School Spell action</param>
        /// <param name="choice">The picked spell</param>
        /// <returns>
        /// Null when the action was changed in place; otherwise a new action of the other kind, which the caller puts
        /// in the macro in the action's place.
        /// </returns>
        public static MacroObject? Apply(MacroObject action, CastSpellChoice choice)
        {
            if (choice.OfficialSub is { } sub)
            {
                if (action.Code == MacroType.CastSpell)
                {
                    action.SubCode = sub;

                    return null;
                }

                return new MacroObject(MacroType.CastSpell, sub);
            }

            if (action is MacroObjectString { Code: MacroType.CastSchoolSpell } schoolAction)
            {
                SchoolSpellMacro.SetSpell(schoolAction, choice.SpellId);

                return null;
            }

            return SchoolSpellMacro.Create(choice.SpellId);
        }

        #endregion

        #region Private methods

        // Official spell ID -> its Cast Spell sub-type
        private static Dictionary<int, MacroSubType> OfficialSubTypes()
        {
            var subs = new Dictionary<int, MacroSubType>();

            // Only the Cast Spell range; TryGetCastSpellId also takes the 8 entries past it
            for (MacroSubType sub = MacroSubType.Clumsy; sub < MacroSubType.Hostile; sub++)
                if (TryGetCastSpellId(sub, out int spellId))
                    subs.TryAdd(spellId, sub);

            return subs;
        }

        private static void AddOfficial(
            List<(string Name, List<CastSpellChoice> Spells)> schools,
            string schoolKey,
            IEnumerable<SpellDefinition> spells,
            Dictionary<int, MacroSubType> officialSubs
        )
        {
            var listed = new List<SpellDefinition>();

            foreach (SpellDefinition spell in spells)
                if (officialSubs.ContainsKey(spell.ID) && !SpellsCustom.Contains(spell.ID))
                    listed.Add(spell);

            if (listed.Count == 0)
                return;

            string school = TazLang.Get(schoolKey);
            schools.Add((school, Sorted(school, listed, officialSubs)));
        }

        private static List<CastSpellChoice> Sorted(
            string school,
            IEnumerable<SpellDefinition> spells,
            Dictionary<int, MacroSubType>? officialSubs
        )
        {
            var sorted = new List<SpellDefinition>(spells);

            // Official books keep book order (Magery's is its circles); some give later spells lower skill needs
            if (officialSubs != null)
                sorted.Sort((first, second) => first.ID.CompareTo(second.ID));
            else
                sorted.Sort((first, second) => first.MinSkill != second.MinSkill
                    ? first.MinSkill.CompareTo(second.MinSkill)
                    : first.ID.CompareTo(second.ID));

            var choices = new List<CastSpellChoice>(sorted.Count);

            foreach (SpellDefinition spell in sorted)
            {
                MacroSubType? sub = officialSubs != null ? officialSubs[spell.ID] : null;
                choices.Add(new CastSpellChoice(Label(school, SpellName(spell)), spell.ID, sub));
            }

            return choices;
        }

        // The current spell of an action as a list entry, under its own label
        private static CastSpellChoice? Describe(MacroObject action)
        {
            if (action.Code == MacroType.CastSchoolSpell)
            {
                return SchoolSpellMacro.TryGetSpellId(action, out int schoolSpell)
                    ? new CastSpellChoice(SchoolSpellMacro.Label(schoolSpell), schoolSpell, null)
                    : null;
            }

            if (!TryGetCastSpellId(action.SubCode, out int spellId))
                return null;

            return new CastSpellChoice(OfficialLabel(spellId), spellId, action.SubCode);
        }

        private static string OfficialLabel(int spellId)
        {
            (string Key, IReadOnlyDictionary<int, SpellDefinition> Spells)[] books =
            [
                ("spellschool_magery", SpellsMagery.GetAllSpells),
                ("spellschool_necromancy", SpellsNecromancy.GetAllSpells),
                ("spellschool_chivalry", SpellsChivalry.GetAllSpells),
                ("spellschool_bushido", SpellsBushido.GetAllSpells),
                ("spellschool_ninjitsu", SpellsNinjitsu.GetAllSpells),
                ("spellschool_spellweaving", SpellsSpellweaving.GetAllSpells),
                ("spellschool_mysticism", SpellsMysticism.GetAllSpells),
                ("spellschool_mastery", SpellsMastery.GetAllSpells)
            ];

            // Not by key: some books key their spells by position in the book
            foreach ((string key, IReadOnlyDictionary<int, SpellDefinition> spells) in books)
                foreach (SpellDefinition spell in spells.Values)
                    if (spell.ID == spellId)
                        return Label(TazLang.Get(key), SpellName(spell));

            return SchoolSpellMacro.Label(spellId);
        }

        private static string Label(string school, string spell) =>
            TazLang.GetEx("macrostab_schoolspell_choice", "{0}: {1}", new[] { school, spell });

        // The client's own language for official spells; tests and early start-up have no cliloc files
        private static string SpellName(SpellDefinition spell) =>
            Client.Game?.UO?.FileManager?.Clilocs != null ? spell.GetLocalizedName() : spell.Name;

        #endregion
    }

    /// <summary>A spell as the Cast Spell list shows it</summary>
    /// <param name="Label">"School: Spell"</param>
    /// <param name="SpellId">The spell's client ID</param>
    /// <param name="OfficialSub">An official spell's Cast Spell sub-type; null for a school spell</param>
    public readonly record struct CastSpellChoice(string Label, int SpellId, MacroSubType? OfficialSub);
}
