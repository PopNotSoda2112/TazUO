#nullable enable
using System.Collections.Generic;
using System.Globalization;
using ClassicUO.Common.Enums;
using ClassicUO.Configuration;
using ClassicUO.Game.Data;

namespace ClassicUO.Game.Managers
{
    /// <summary>
    /// The macro action that casts a spell from <see cref="SpellsCustom"/>, whose IDs the built-in Cast Spell action
    /// can't hold (its spells are a fixed <see cref="MacroSubType"/> range). The action is a
    /// <see cref="MacroObjectString"/> whose text is the spell's client ID. The editors list it under Cast Spell
    /// (<see cref="CastSpellChoices"/>), so players never pick this action type itself.
    /// </summary>
    /// <remarks>
    /// Its code (<see cref="MacroType.CastSchoolSpell"/>) and <see cref="SUB_MENU_TYPE"/> are unknown to official
    /// TazUO, which loads such an action, skips it and saves it back unchanged. Its Assistant shows the action as
    /// "None", and picking "None" there replaces it with the end-of-macro marker, cutting off the actions after it.
    /// </remarks>
    public static class SchoolSpellMacro
    {
        #region Public accessors

        /// <summary><see cref="MacroObject.SubMenuType"/> of the action: the editors show a spell list for it</summary>
        public const sbyte SUB_MENU_TYPE = 3;

        #endregion

        #region Public methods

        /// <summary>The label for a spell ID: "School: Spell", or a placeholder naming the ID if it is not loaded</summary>
        /// <param name="spellId">The spell's client ID</param>
        /// <returns>The label.</returns>
        public static string Label(int spellId)
        {
            foreach (CustomSpellSchool school in SpellsCustom.Schools)
                foreach (SpellDefinition spell in school.Spells)
                    if (spell.ID == spellId)
                        return ChoiceLabel(school.Name, spell.Name);

            return TazLang.GetEx(
                "macrostab_schoolspell_unknown",
                "Unknown spell {0}",
                new[] { spellId.ToString(CultureInfo.InvariantCulture) }
            );
        }

        /// <summary>
        /// The name of the macro a floating spell icon makes and finds for a school spell: "School: Spell", untranslated so
        /// a language change keeps finding it
        /// </summary>
        /// <param name="spell">A loaded school spell</param>
        /// <returns>The name, or the spell's own name if it is not a loaded school spell.</returns>
        public static string FastMacroName(SpellDefinition spell)
        {
            foreach (CustomSpellSchool school in SpellsCustom.Schools)
                foreach (SpellDefinition schoolSpell in school.Spells)
                    if (schoolSpell.ID == spell.ID)
                        return school.Name + ": " + schoolSpell.Name;

            return spell.Name;
        }

        /// <summary>Reads the spell ID a Cast School Spell action holds</summary>
        /// <param name="action">Any macro action</param>
        /// <param name="spellId">The spell's client ID, or 0</param>
        /// <returns>True for a Cast School Spell action whose text is an ID the cast request can carry (1-65535).</returns>
        public static bool TryGetSpellId(MacroObject? action, out int spellId)
        {
            spellId = 0;

            if (action is not MacroObjectString { Code: MacroType.CastSchoolSpell } stringAction
                || !ushort.TryParse(stringAction.Text, NumberStyles.None, CultureInfo.InvariantCulture, out ushort id)
                || id == 0)
                return false;

            spellId = id;

            return true;
        }

        /// <summary>The spell a Cast School Spell action casts right now</summary>
        /// <param name="action">Any macro action</param>
        /// <param name="spellId">The spell's client ID, or 0</param>
        /// <returns>
        /// True when the action holds a spell the loaded data has. Without it the ID could mean another shard's or an
        /// official spell, so the action does nothing, and keeps its ID for when the data returns.
        /// </returns>
        public static bool TryGetCastable(MacroObject? action, out int spellId) =>
            TryGetSpellId(action, out spellId) && SpellsCustom.Contains(spellId);

        /// <summary>The first loaded school spell, which a new action starts at</summary>
        /// <returns>Its client ID, or null when no spellschools.json is loaded.</returns>
        public static int? FirstSpellId()
        {
            foreach (CustomSpellSchool school in SpellsCustom.Schools)
                foreach (SpellDefinition spell in school.Spells)
                    return spell.ID;

            return null;
        }

        /// <summary>A new Cast School Spell action</summary>
        /// <param name="spellId">The spell's client ID, or null to leave it unset (an unset action does nothing)</param>
        /// <returns>The action.</returns>
        public static MacroObjectString Create(int? spellId) =>
            new(
                MacroType.CastSchoolSpell,
                MacroSubType.MSC_NONE,
                spellId?.ToString(CultureInfo.InvariantCulture) ?? string.Empty
            );

        /// <summary>Points an action at a spell, keeping it in place in its macro</summary>
        /// <param name="action">A Cast School Spell action</param>
        /// <param name="spellId">The spell's client ID</param>
        public static void SetSpell(MacroObjectString action, int spellId) =>
            action.Text = spellId.ToString(CultureInfo.InvariantCulture);

        #endregion

        #region Private methods

        private static string ChoiceLabel(string school, string spell) =>
            TazLang.GetEx("macrostab_schoolspell_choice", "{0}: {1}", new[] { school, spell });

        #endregion
    }
}
