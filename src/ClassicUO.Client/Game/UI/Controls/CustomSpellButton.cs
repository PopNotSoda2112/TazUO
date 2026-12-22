#nullable enable

using ClassicUO.Game.Data;
using ClassicUO.Input;

namespace ClassicUO.Game.UI.Controls
{
    /// <summary>
    /// A server window's button showing a custom spell's icon. A click still sends the server's reply (which casts),
    /// and dragging pulls out a floating spell icon. Made by <see cref="CustomSpellPromotion"/>.
    /// </summary>
    public sealed class CustomSpellButton : Button
    {
        #region Private members

        private readonly SpellPullOut _pullOut;

        #endregion

        #region Ctor

        /// <param name="world">The world the floating spell icon belongs to</param>
        /// <param name="source">The server's button, whose place, graphics and reply this takes</param>
        /// <param name="spell">The spell it shows</param>
        internal CustomSpellButton(World world, Button source, SpellDefinition spell)
            : base(source.ButtonID, source.ButtonGraphicNormal, source.ButtonGraphicPressed, source.ButtonGraphicOver)
        {
            // What Button(List<string>) sets for a server button
            X = source.X;
            Y = source.Y;
            ButtonAction = source.ButtonAction;
            ToPage = source.ToPage;
            WantUpdateSize = false;
            ContainsByBounds = true;
            IsFromServer = true;

            _pullOut = new SpellPullOut(world, spell);
        }

        #endregion

        #region Public methods

        public override void OnMouseDown(int x, int y, MouseButtonType button)
        {
            _pullOut.OnMouseDown(button);
            base.OnMouseDown(x, y, button);
        }

        // A drag never sends the server's reply, even one released over the button before the pull-out began
        public override void OnMouseUp(int x, int y, MouseButtonType button)
        {
            bool drag = _pullOut.EndsDrag(button);
            _pullOut.OnMouseUp(button);

            if (drag)
            {
                IsClicked = false;
                return;
            }

            base.OnMouseUp(x, y, button);
        }

        public override void Update()
        {
            base.Update();

            // The drag takes the mouse, so no release reaches the button to unpress it
            if (_pullOut.Update(IsDisposed))
                IsClicked = false;
        }

        #endregion
    }
}
