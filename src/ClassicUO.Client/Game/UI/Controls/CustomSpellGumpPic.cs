#nullable enable

using System;
using ClassicUO.Game.Data;
using ClassicUO.Game.Managers;
using ClassicUO.Game.UI.Gumps;
using ClassicUO.Input;
using Microsoft.Xna.Framework;

namespace ClassicUO.Game.UI.Controls
{
    /// <summary>
    /// A server window's picture of a custom spell, which behaves like an icon in the client's own spellbook:
    /// double-click casts, and dragging pulls out a <see cref="UseSpellButtonGump"/>. Grabbing it no longer moves the
    /// window. The server marks such a picture with a tooltip naming the spell, see <see cref="TryPromote"/>.
    /// </summary>
    public sealed class CustomSpellGumpPic : GumpPic
    {
        #region Private members

        private const int ICON_HALF_SIZE = 22;

        private readonly World _world;
        private readonly SpellDefinition _spell;
        private bool _leftPressedHere;

        #endregion

        #region Ctor

        private CustomSpellGumpPic(World world, GumpPic source, SpellDefinition spell)
            : base(source.X, source.Y, source.Graphic, source.Hue)
        {
            _world = world;
            _spell = spell;
            CanMove = false;
            Priority = ClickPriority.High;
            SetTooltip(spell.Name);
        }

        #endregion

        #region Public methods

        /// <summary>
        /// Replaces a server gumppic with a spell picture when its icon and the tooltip label that follows it in the
        /// layout belong to the same custom spell (<see cref="SpellsCustom.TryGetPictured"/>).
        /// </summary>
        /// <param name="world">The world the pulled-out spell button belongs to</param>
        /// <param name="gump">The server gump being built; <paramref name="picture"/> must be its last child</param>
        /// <param name="picture">The gumppic the tooltip followed</param>
        /// <param name="label">The tooltip's argument text</param>
        /// <param name="page">The gump page being built</param>
        /// <returns>True when the picture was replaced.</returns>
        public static bool TryPromote(World world, Gump gump, GumpPic picture, string label, int page)
        {
            if (!SpellsCustom.TryGetPictured(picture.Graphic, label, out SpellDefinition? spell) || spell == null)
                return false;

            var promoted = new CustomSpellGumpPic(world, picture, spell);

            // Keeps whatever text the server's tooltip translated to
            if (picture.Tooltip is string text && text.Length != 0)
                promoted.SetTooltip(text);

            gump.Remove(picture);
            picture.Dispose();
            gump.Add(promoted, page);
            return true;
        }

        public override void OnMouseDown(int x, int y, MouseButtonType button)
        {
            if (button == MouseButtonType.Left)
                _leftPressedHere = true;

            base.OnMouseDown(x, y, button);
        }

        public override void OnMouseUp(int x, int y, MouseButtonType button)
        {
            if (button == MouseButtonType.Left)
                _leftPressedHere = false;

            base.OnMouseUp(x, y, button);
        }

        public override bool OnMouseDoubleClick(int x, int y, MouseButtonType button)
        {
            if (button != MouseButtonType.Left)
                return base.OnMouseDoubleClick(x, y, button);

            GameActions.CastSpell(_spell.ID);
            return true;
        }

        // The window manager only drags whole windows, so the pull-out starts here once a press that began on this
        // picture has moved far enough; the cursor may already have left the picture by then
        public override void Update()
        {
            base.Update();

            if (!_leftPressedHere)
                return;

            if (!Mouse.LButtonPressed || IsDisposed)
            {
                _leftPressedHere = false;
                return;
            }

            Point offset = Mouse.LDragOffset;

            if (Math.Abs(offset.X) < Constants.MIN_PICKUP_DRAG_DISTANCE_PIXELS && Math.Abs(offset.Y) < Constants.MIN_PICKUP_DRAG_DISTANCE_PIXELS)
                return;

            _leftPressedHere = false;
            PullOutSpellButton();
        }

        #endregion

        #region Private methods

        private void PullOutSpellButton()
        {
            // An item on the cursor makes the drag refuse to start; the old button must not be replaced for nothing
            if (Client.Game.UO.GameCursor.ItemHold.Enabled && !Client.Game.UO.GameCursor.ItemHold.IsFixedPosition)
                return;

            SpellbookGump.GetSpellFloatingButton(_spell.ID)?.Dispose();

            var gump = new UseSpellButtonGump(_world, _spell)
            {
                X = Mouse.LClickPosition.X - ICON_HALF_SIZE,
                Y = Mouse.LClickPosition.Y - ICON_HALF_SIZE
            };

            UIManager.Add(gump);
            UIManager.AttemptDragControl(gump, true);
        }

        #endregion
    }
}
