#nullable enable

using ClassicUO.Renderer;
using Microsoft.Xna.Framework;

namespace ClassicUO.Game.UI.Controls;

/// <summary>A gold frame in the look of the server's painted windows, dark inside unless told otherwise</summary>
public sealed class PaintedPanel : Control
{
    private const ushort LINE = 9157, UPRIGHT = 9155;
    private const int THICKNESS = 2;
    private const float DARKNESS = 0.69f;

    private readonly bool _isDark;

    /// <param name="box">Where it goes</param>
    /// <param name="isDark">Darkens what is behind it, for text to be easy to read</param>
    public PaintedPanel(Rectangle box, bool isDark = true)
    {
        _isDark = isDark;
        X = box.X;
        Y = box.Y;
        Width = box.Width;
        Height = box.Height;
        AcceptMouseInput = false;
        WantUpdateSize = false;
    }

    public override bool Draw(UltimaBatcher2D batcher, int x, int y)
    {
        if (_isDark)
            Fill(batcher, new Rectangle(x, y, Width, Height), Color.Black, DARKNESS);

        Frame(batcher, new Rectangle(x, y, Width, Height));

        return base.Draw(batcher, x, y);
    }

    /// <summary>Draws the gold frame on its own</summary>
    /// <param name="batcher">The batcher</param>
    /// <param name="box">Where it goes on the screen</param>
    internal static void Frame(UltimaBatcher2D batcher, Rectangle box)
    {
        Line(batcher, box.X, box.Y, box.Width);
        Line(batcher, box.X, box.Bottom - THICKNESS, box.Width);
        Tile(batcher, UPRIGHT, new Rectangle(box.X, box.Y, THICKNESS, box.Height));
        Tile(batcher, UPRIGHT, new Rectangle(box.Right - THICKNESS, box.Y, THICKNESS, box.Height));
    }

    /// <summary>Draws a gold line</summary>
    /// <param name="batcher">The batcher</param>
    /// <param name="x">Left edge on the screen</param>
    /// <param name="y">Top edge on the screen</param>
    /// <param name="width">Its length</param>
    private static void Line(UltimaBatcher2D batcher, int x, int y, int width) =>
        Tile(batcher, LINE, new Rectangle(x, y, width, THICKNESS));

    /// <summary>Draws a see-through box</summary>
    /// <param name="batcher">The batcher</param>
    /// <param name="box">Where it goes on the screen</param>
    /// <param name="colour">Its colour</param>
    /// <param name="alpha">How solid it is, up to 1</param>
    internal static void Fill(UltimaBatcher2D batcher, Rectangle box, Color colour, float alpha) =>
        batcher.Draw(SolidColorTextureCache.GetTexture(colour), box, ShaderHueTranslator.GetHueVector(0, false, alpha));

    private static void Tile(UltimaBatcher2D batcher, ushort graphic, Rectangle box)
    {
        ref readonly SpriteInfo art = ref Client.Game.UO.Gumps.GetGump(graphic);

        if (art.Texture != null)
            batcher.DrawTiled(art.Texture, box, art.UV, ShaderHueTranslator.GetHueVector(0, false, 1f, true));
    }
}
