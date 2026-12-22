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
    /// Pulls a floating <see cref="UseSpellButtonGump"/> out of a spellbook control once a left press that began on it
    /// has moved far enough. The owning control forwards its mouse presses and calls <see cref="Update"/> every frame.
    /// </summary>
    internal sealed class SpellPullOut
    {
        #region Private members

        private const int ICON_HALF_SIZE = 22;

        private readonly World _world;
        private readonly SpellDefinition _spell;
        private bool _leftPressedHere;
        private bool _pulledThisPress;

        #endregion

        #region Ctor

        /// <param name="world">The world the floating spell icon belongs to</param>
        /// <param name="spell">The spell to pull out</param>
        public SpellPullOut(World world, SpellDefinition spell)
        {
            _world = world;
            _spell = spell;
        }

        #endregion

        #region Public methods

        /// <summary>Call from the owner's OnMouseDown</summary>
        /// <param name="button">The button pressed</param>
        public void OnMouseDown(MouseButtonType button)
        {
            if (button == MouseButtonType.Left)
            {
                _leftPressedHere = true;
                _pulledThisPress = false;
            }
        }

        /// <summary>
        /// Whether a left release ends a drag rather than a click: the icon was pulled out, or the press moved far
        /// enough before <see cref="Update"/> could pull it out. Call before <see cref="OnMouseUp"/>.
        /// </summary>
        /// <param name="button">The button released</param>
        /// <returns>True when the owner should not treat the release as a click.</returns>
        public bool EndsDrag(MouseButtonType button) =>
            button == MouseButtonType.Left && (_pulledThisPress || (_leftPressedHere && MovedFarEnough()));

        /// <summary>Call from the owner's OnMouseUp</summary>
        /// <param name="button">The button released</param>
        public void OnMouseUp(MouseButtonType button)
        {
            if (button == MouseButtonType.Left)
                _leftPressedHere = false;
        }

        /// <summary>
        /// Call from the owner's Update. The window manager only drags whole windows, so the pull-out starts here; the
        /// cursor may already have left the owner by then.
        /// </summary>
        /// <param name="ownerDisposed">Whether the owning control is disposed</param>
        /// <returns>True on the frame the icon was pulled out; the drag takes the mouse, so no release follows.</returns>
        public bool Update(bool ownerDisposed)
        {
            if (!_leftPressedHere)
                return false;

            if (!Mouse.LButtonPressed || ownerDisposed)
            {
                _leftPressedHere = false;
                return false;
            }

            if (!MovedFarEnough())
                return false;

            _leftPressedHere = false;
            _pulledThisPress = true;
            PullOut();
            return true;
        }

        #endregion

        #region Private methods

        private static bool MovedFarEnough()
        {
            Point offset = Mouse.LDragOffset;

            return Math.Abs(offset.X) >= Constants.MIN_PICKUP_DRAG_DISTANCE_PIXELS
                || Math.Abs(offset.Y) >= Constants.MIN_PICKUP_DRAG_DISTANCE_PIXELS;
        }

        private void PullOut()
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
