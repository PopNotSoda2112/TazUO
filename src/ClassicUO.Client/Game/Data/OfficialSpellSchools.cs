#nullable enable
using System.Collections.Generic;

namespace ClassicUO.Game.Data
{
    /// <summary>The official spell schools the client offers when picking or searching for a spell</summary>
    /// <remarks>
    /// R&amp;R has no Mysticism or Masteries, so their spells would only fail. Hard-coded: the client can't ask the
    /// server which official books it has. Lookups by spell ID still know them, so saved cells and macros keep their
    /// names.
    /// </remarks>
    internal static class OfficialSpellSchools
    {
        /// <summary>Each offered school's TazLang name key and its spells, in the official book order</summary>
        public static IEnumerable<(string NameKey, IEnumerable<SpellDefinition> Spells)> Offered =>
        [
            ("spellschool_magery", SpellsMagery.GetAllSpells.Values),
            ("spellschool_necromancy", SpellsNecromancy.GetAllSpells.Values),
            ("spellschool_chivalry", SpellsChivalry.GetAllSpells.Values),
            ("spellschool_bushido", SpellsBushido.GetAllSpells.Values),
            ("spellschool_ninjitsu", SpellsNinjitsu.GetAllSpells.Values),
            ("spellschool_spellweaving", SpellsSpellweaving.GetAllSpells.Values)
        ];
    }
}
