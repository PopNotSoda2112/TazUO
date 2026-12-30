#nullable enable
using System;
using ClassicUO.Game.UI.Controls;
using ClassicUO.Input;
using ClassicUO.Renderer;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace ClassicUO.Game.UI.Gumps;

/// <summary>A button with a picture on the world map</summary>
internal sealed class MapToolButton : Control
{
    private readonly Texture2D _icon;
    private readonly Action _onClick;

    /// <summary>Makes a square button</summary>
    /// <param name="size">Its width and height</param>
    /// <param name="icon">Its picture, which stays the caller's</param>
    /// <param name="onClick">What a click does</param>
    public MapToolButton(int size, Texture2D icon, Action onClick)
    {
        _icon = icon;
        _onClick = onClick;
        Width = Height = size;
        AcceptMouseInput = true;
        WantUpdateSize = false;
    }

    /// <inheritdoc/>
    public override void OnMouseUp(int x, int y, MouseButtonType button)
    {
        if (button == MouseButtonType.Left && Contains(x, y) && MouseIsOver)
            _onClick();
        else
            base.OnMouseUp(x, y, button);
    }

    /// <inheritdoc/>
    public override bool Draw(UltimaBatcher2D batcher, int x, int y)
    {
        Color background = MouseIsOver ? Color.DimGray : Color.Black;
        batcher.Draw(SolidColorTextureCache.GetTexture(background), new Rectangle(x, y, Width, Height),
            ShaderHueTranslator.GetHueVector(0, false, 0.75f));

        batcher.Draw(_icon, new Vector2(x + 2, y + 2), ShaderHueTranslator.GetHueVector(0));

        return base.Draw(batcher, x, y);
    }
}
