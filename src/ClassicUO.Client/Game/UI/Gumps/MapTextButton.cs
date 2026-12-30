#nullable enable
using System;
using ClassicUO.Assets;
using ClassicUO.Game.UI.Controls;
using ClassicUO.Input;
using ClassicUO.Renderer;
using Microsoft.Xna.Framework;

namespace ClassicUO.Game.UI.Gumps;

/// <summary>A button with a word on the world map, as wide as the word needs</summary>
internal sealed class MapTextButton : Control
{
    /// <summary>The height of every button</summary>
    public const int HEIGHT = 22;

    private const int TEXT_SIZE = 15;
    private const int PADDING = 7;

    private readonly TextBox _text;
    private readonly Action _onClick;

    /// <summary>Makes a button</summary>
    /// <param name="text">What it says</param>
    /// <param name="onClick">What a click does</param>
    public MapTextButton(string text, Action onClick)
    {
        _onClick = onClick;
        _text = TextBox.GetOne(text, TrueTypeLoader.EMBEDDED_FONT, TEXT_SIZE, Color.White, TextBox.RTLOptions.Default());
        Width = _text.MeasuredSize.X + PADDING * 2;
        Height = HEIGHT;
        AcceptMouseInput = true;
        WantUpdateSize = false;
    }

    /// <inheritdoc/>
    public override void OnMouseUp(int x, int y, MouseButtonType button)
    {
        if (button == MouseButtonType.Left && MouseIsOver)
            _onClick();
        else
            base.OnMouseUp(x, y, button);
    }

    /// <inheritdoc/>
    public override bool Draw(UltimaBatcher2D batcher, int x, int y)
    {
        if (IsDisposed)
            return false;

        batcher.Draw(SolidColorTextureCache.GetTexture(MouseIsOver ? Color.Gray : Color.DimGray), new Rectangle(x, y, Width, HEIGHT),
            ShaderHueTranslator.GetHueVector(0, false, 0.8f));
        _text.Draw(batcher, x + PADDING, y + ((HEIGHT - _text.MeasuredSize.Y) >> 1));

        return base.Draw(batcher, x, y);
    }

    /// <inheritdoc/>
    public override void Dispose()
    {
        _text.Dispose();
        base.Dispose();
    }
}
