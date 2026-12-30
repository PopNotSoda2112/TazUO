#nullable enable
using System.Collections.Generic;
using SDL3;

namespace ClassicUO.Game.UI.Controls
{
    /// <summary>
    /// A text box in a server gump where Enter presses one of the gump's buttons. It only takes the keyboard when
    /// clicked, so a gump the server keeps reopening doesn't catch what the player types elsewhere.
    /// </summary>
    public sealed class ServerSearchBox : StbTextBox
    {
        /// <summary>The layout command that adds one</summary>
        public const string COMMAND = "searchentry";

        private const int PARTS = 10;

        private readonly int _buttonID;

        private ServerSearchBox(List<string> parts, string[] lines, int buttonID) : base(parts, lines) => _buttonID = buttonID;

        /// <summary>Reads "searchentry x y width height hue id text maxlength button"</summary>
        /// <param name="parts">The command and its values</param>
        /// <param name="lines">The gump's texts</param>
        /// <returns>The text box, or null when values are missing</returns>
        public static ServerSearchBox? Create(List<string> parts, string[] lines) =>
            parts.Count >= PARTS && int.TryParse(parts[PARTS - 1], out int buttonID) ? new ServerSearchBox(parts, lines, buttonID) : null;

        public override void OnKeyDown(SDL.SDL_Keycode key, SDL.SDL_Keymod mod)
        {
            if (key is SDL.SDL_Keycode.SDLK_RETURN or SDL.SDL_Keycode.SDLK_KP_ENTER)
                OnButtonClick(_buttonID);
            else
                base.OnKeyDown(key, mod);
        }
    }
}
