#nullable enable
using System;
using ClassicUO.Game.UI.Controls;
using ClassicUO.Input;
using ClassicUO.Renderer;
using Microsoft.Xna.Framework;

namespace ClassicUO.Game.UI.Gumps;

/// <summary>The button on the world map that opens its filters</summary>
internal sealed class MapFilterButton : Control
{
    private readonly Action _onClick;

    /// <summary>Makes a square button</summary>
    /// <param name="size">Its width and height</param>
    /// <param name="onClick">What a click does</param>
    public MapFilterButton(int size, Action onClick)
    {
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

        batcher.Draw(MapPlaceIcons.Filters, new Vector2(x + 2, y + 2), ShaderHueTranslator.GetHueVector(0));

        return base.Draw(batcher, x, y);
    }
}
