#nullable enable

using ClassicUO.Game.Data;
using ClassicUO.Game.UI.Gumps;

namespace ClassicUO.Game.UI.Controls
{
    /// <summary>
    /// Turns a server spellbook's picture or button of a custom spell into a spell control. The server marks one by
    /// following it directly with <c>{ tooltip 1114057 @spell name@ }</c>; the control's graphic must be one of that
    /// spell's icons (<see cref="SpellsCustom.TryGetPictured"/>). Other clients just show the tooltip.
    /// </summary>
    internal static class CustomSpellPromotion
    {
        #region Public methods

        /// <summary>
        /// Replaces the gump's last child with the matching spell control, and remembers the icon for this character
        /// (<see cref="SpellIconMemory"/>). A <see cref="GumpPic"/> becomes a <see cref="CustomSpellGumpPic"/>, a
        /// <see cref="Button"/> a <see cref="CustomSpellButton"/>; anything else is left alone.
        /// </summary>
        /// <param name="world">The world the floating spell icons belong to</param>
        /// <param name="gump">The server gump being built; <paramref name="source"/> must be its last child</param>
        /// <param name="source">The control the tooltip followed</param>
        /// <param name="label">The tooltip's argument text</param>
        /// <param name="page">The gump page being built</param>
        /// <returns>True when the control was replaced.</returns>
        public static bool TryPromote(World world, Gump gump, Control source, string label, int page)
        {
            int graphic = source switch
            {
                Button button => button.ButtonGraphicNormal,
                GumpPic picture => picture.Graphic,
                _ => 0
            };

            // A control whose art is missing disposed itself; remembering its graphic would blank the bar icon
            if (source.IsDisposed || graphic == 0 || !SpellsCustom.TryGetPictured(graphic, label, out SpellDefinition? spell) || spell == null)
                return false;

            Control promoted = source is Button sourceButton
                ? new CustomSpellButton(world, sourceButton, spell)
                : new CustomSpellGumpPic(world, (GumpPic)source, spell);

            // Keeps whatever text the server's tooltip translated to
            if (source.Tooltip is string text && text.Length != 0)
                promoted.SetTooltip(text);

            gump.Remove(source);
            source.Dispose();
            gump.Add(promoted, page);

            SpellIconMemory.Remember(spell.ID, graphic);
            return true;
        }

        #endregion
    }
}
