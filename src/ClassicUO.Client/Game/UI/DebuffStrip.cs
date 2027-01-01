#nullable enable
using System;
using ClassicUO.Assets;
using ClassicUO.Game.Data;
using ClassicUO.Input;
using ClassicUO.Renderer;
using Microsoft.Xna.Framework;

namespace ClassicUO.Game.UI
{
    /// <summary>Draws a creature's debuffs as rows of small icons, each with its countdown on top</summary>
    internal static class DebuffStrip
    {
        private const int ICON_SIZE = 24;
        private const int GAP = 2;
        private const int PER_ROW = 8;
        private const int BAR_GAP = 4;

        private static string? _hoveredText;

        /// <summary>The text of the icon under the mouse in the frame being drawn; asking clears it</summary>
        /// <returns>The text, or null when the mouse is on no icon that has one.</returns>
        public static string? TakeHoveredText()
        {
            string? text = _hoveredText;
            _hoveredText = null;

            return text;
        }

        /// <summary>Draws the running debuffs right of the bar, or left of it when the window ends; call it every frame</summary>
        /// <param name="batcher">The batch to draw in</param>
        /// <param name="debuffs">The creature's debuffs; null draws nothing</param>
        /// <param name="bar">Where the health bar is on screen</param>
        public static void Draw(UltimaBatcher2D batcher, MobileDebuff[]? debuffs, Rectangle bar)
        {
            if (debuffs == null)
                return;

            Vector3 iconHue = ShaderHueTranslator.GetHueVector(0);
            long now = MobileDebuff.Now;
            int count = CountActive(debuffs, now);
            int left = LeftEdge(bar, count, ScaleHelper.LogicalWindowWidth);
            int rows = (count + PER_ROW - 1) / PER_ROW;
            int top = Math.Min(bar.Y, ScaleHelper.LogicalWindowHeight - rows * (ICON_SIZE + GAP));
            int drawn = 0;

            foreach (MobileDebuff debuff in debuffs)
            {
                if (!debuff.IsActive(now))
                    continue;

                ref readonly SpriteInfo icon = ref Client.Game.UO.Gumps.GetGump(debuff.Graphic);

                if (icon.Texture == null)
                    continue;

                int x = left + drawn % PER_ROW * (ICON_SIZE + GAP);
                int y = top + drawn / PER_ROW * (ICON_SIZE + GAP);

                var bounds = new Rectangle(x, y, ICON_SIZE, ICON_SIZE);

                if (debuff.Text.Length > 0 && bounds.Contains(Mouse.Position))
                    _hoveredText = debuff.Text;

                batcher.Draw(icon.Texture, bounds, icon.UV, iconHue);
                DrawCountdown(batcher, debuff.TimeLeft(now), x, y);

                drawn++;
            }
        }

        /// <summary>Where the strip starts</summary>
        /// <param name="bar">Where the health bar is on screen</param>
        /// <param name="count">How many icons there are</param>
        /// <param name="windowWidth">The window's width, in the bar's coordinates</param>
        /// <returns>Right of the bar, or left of it when only that side has room.</returns>
        internal static int LeftEdge(Rectangle bar, int count, int windowWidth)
        {
            int width = Math.Min(count, PER_ROW) * (ICON_SIZE + GAP) - GAP;
            int right = bar.Right + BAR_GAP;
            int left = bar.X - BAR_GAP - width;

            return right + width > windowWidth && left >= 0 ? left : right;
        }

        private static int CountActive(MobileDebuff[] debuffs, long now)
        {
            int count = 0;

            foreach (MobileDebuff debuff in debuffs)
            {
                if (debuff.IsActive(now))
                    count++;
            }

            return count;
        }

        // White on a one-pixel shadow, so it reads on any icon
        private static void DrawCountdown(UltimaBatcher2D batcher, string text, int x, int y)
        {
            if (text.Length == 0)
                return;

            Vector2 size = Fonts.Bold.MeasureString(text);
            int textX = x + (ICON_SIZE - (int)size.X) / 2;
            int textY = y + ICON_SIZE - (int)size.Y + 2;

            batcher.DrawString(Fonts.Bold, text, textX + 1, textY + 1, ShaderHueTranslator.GetHueVector(1));
            batcher.DrawString(Fonts.Bold, text, textX, textY, ShaderHueTranslator.GetHueVector(0));
        }
    }
}
