#nullable enable

using ClassicUO.Game.Data;
using ClassicUO.Input;

namespace ClassicUO.Game.UI.Controls
{
    /// <summary>
    /// A server window's picture of a custom spell, which behaves like an icon in the client's own spellbook:
    /// double-click casts, and dragging pulls out a floating spell icon. Grabbing it no longer moves the window.
    /// Made by <see cref="CustomSpellPromotion"/>.
    /// </summary>
    public sealed class CustomSpellGumpPic : GumpPic
    {
        #region Private members

        private readonly SpellDefinition _spell;
        private readonly SpellPullOut _pullOut;

        #endregion

        #region Ctor

        /// <param name="world">The world the floating spell icon belongs to</param>
        /// <param name="source">The server's picture, whose place, graphic and hue this takes</param>
        /// <param name="spell">The spell it shows</param>
        internal CustomSpellGumpPic(World world, GumpPic source, SpellDefinition spell)
            : base(source.X, source.Y, source.Graphic, source.Hue)
        {
            _spell = spell;
            _pullOut = new SpellPullOut(world, spell);
            CanMove = false;
            Priority = ClickPriority.High;
            SetTooltip(spell.Name);
        }

        #endregion

        #region Public methods

        public override void OnMouseDown(int x, int y, MouseButtonType button)
        {
            _pullOut.OnMouseDown(button);
            base.OnMouseDown(x, y, button);
        }

        public override void OnMouseUp(int x, int y, MouseButtonType button)
        {
            _pullOut.OnMouseUp(button);
            base.OnMouseUp(x, y, button);
        }

        public override bool OnMouseDoubleClick(int x, int y, MouseButtonType button)
        {
            if (button != MouseButtonType.Left)
                return base.OnMouseDoubleClick(x, y, button);

            GameActions.CastSpell(_spell.ID);
            return true;
        }

        public override void Update()
        {
            base.Update();
            _pullOut.Update(IsDisposed);
        }

        #endregion
    }
}
