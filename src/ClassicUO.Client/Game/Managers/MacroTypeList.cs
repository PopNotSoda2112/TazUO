#nullable enable
using ClassicUO.Common.Enums;

namespace ClassicUO.Game.Managers
{
    /// <summary>Which macro action types the editors offer, and the type an action shows as</summary>
    public static class MacroTypeList
    {
        #region Public methods

        /// <summary>
        /// Whether the editors leave a type out of their lists. School spell actions show as Cast Spell; R&amp;R has no
        /// Masteries, so a Cast Mastery Spell action would only fail. Hard-coded for R&amp;R: the client can't ask the
        /// server which official books it has.
        /// </summary>
        /// <param name="type">A macro action type</param>
        /// <returns>True for a type the lists leave out.</returns>
        public static bool IsHidden(MacroType type) => type is MacroType.CastSchoolSpell or MacroType.CastMasterySpell;

        /// <summary>The type an action shows as in an editor's type list</summary>
        /// <param name="action">A macro action</param>
        /// <returns>Cast Spell for either kind of spell action; otherwise the action's own type.</returns>
        public static MacroType ListedType(MacroObject action) =>
            CastSpellChoices.IsCastSpell(action) ? MacroType.CastSpell : action.Code;

        /// <summary>Whether two action types are the same entry in the editors' type list</summary>
        /// <param name="first">An action type</param>
        /// <param name="second">Another action type</param>
        /// <returns>True when equal, or both cast a spell from the Cast Spell list.</returns>
        public static bool SameListedType(MacroType first, MacroType second) =>
            first == second || (IsSpellType(first) && IsSpellType(second));

        /// <summary>
        /// The type list for one action's row: the offered types, plus the action's own type last when it is hidden,
        /// so a saved action keeps showing its type and the row can return to it
        /// </summary>
        /// <param name="offered">The editor's list, without hidden types</param>
        /// <param name="action">The row's action</param>
        /// <returns><paramref name="offered"/> itself, or a longer copy.</returns>
        public static MacroType[] RowTypes(MacroType[] offered, MacroObject action)
        {
            MacroType listed = ListedType(action);

            return IsHidden(listed) ? [.. offered, listed] : offered;
        }

        #endregion

        #region Private methods

        private static bool IsSpellType(MacroType type) => type is MacroType.CastSpell or MacroType.CastSchoolSpell;

        #endregion
    }
}
