#nullable enable
using System;
using ClassicUO.Assets;
using ClassicUO.Game.UI.Controls;
using ClassicUO.Input;
using ClassicUO.Renderer;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace ClassicUO.Game.UI.Gumps;

/// <summary>One line of the world map's filters: a picture, a name and a count, greyed out while it is switched off</summary>
internal sealed class MapFilterRow : Control
{
    /// <summary>The height of every row</summary>
    public const int HEIGHT = 24;

    private const int TEXT_X = 26;
    private const int TEXT_SIZE = 15;
    private const float OFF_ALPHA = 0.35f;
    private const long COUNT_INTERVAL = 500;

    private readonly Texture2D _icon;
    private readonly TextBox _name;
    private readonly TextBox _count;
    private readonly Func<bool> _isOn;
    private readonly Action _toggle;
    private readonly Func<string> _describeCount;
    private long _nextCount;

    /// <summary>Makes a row</summary>
    /// <param name="icon">Its picture, which stays the caller's</param>
    /// <param name="name">Its name</param>
    /// <param name="isOn">Whether it is switched on; asked every frame</param>
    /// <param name="toggle">Switches it</param>
    /// <param name="describeCount">The text at its right edge</param>
    public MapFilterRow(Texture2D icon, string name, Func<bool> isOn, Action toggle, Func<string> describeCount)
    {
        _icon = icon;
        _isOn = isOn;
        _toggle = toggle;
        _describeCount = describeCount;
        Height = HEIGHT;
        AcceptMouseInput = true;
        WantUpdateSize = false;

        _name = TextBox.GetOne(name, TrueTypeLoader.EMBEDDED_FONT, TEXT_SIZE, Color.White, TextBox.RTLOptions.Default());
        _count = TextBox.GetOne(string.Empty, TrueTypeLoader.EMBEDDED_FONT, TEXT_SIZE, Color.White, TextBox.RTLOptions.Default());
    }

    /// <inheritdoc/>
    public override void OnMouseUp(int x, int y, MouseButtonType button)
    {
        if (button == MouseButtonType.Left && MouseIsOver)
            _toggle();
        else
            base.OnMouseUp(x, y, button);
    }

    /// <summary>Counts the second click of two quick ones, which would otherwise be lost</summary>
    public override bool OnMouseDoubleClick(int x, int y, MouseButtonType button)
    {
        if (button == MouseButtonType.Left)
            _toggle();

        return true;
    }

    /// <inheritdoc/>
    public override void Update()
    {
        base.Update();

        if (Time.Ticks < _nextCount || Parent is { IsVisible: false })
            return;

        _nextCount = Time.Ticks + COUNT_INTERVAL;
        string count = _describeCount();

        if (_count.Text != count)
            _count.Text = count;
    }

    /// <inheritdoc/>
    public override bool Draw(UltimaBatcher2D batcher, int x, int y)
    {
        float alpha = _isOn() ? 1f : OFF_ALPHA;

        if (MouseIsOver)
            batcher.Draw(SolidColorTextureCache.GetTexture(Color.White), new Rectangle(x, y, Width, HEIGHT),
                ShaderHueTranslator.GetHueVector(0, false, 0.15f));

        batcher.Draw(_icon, new Vector2(x, y + ((HEIGHT - _icon.Height) >> 1)), ShaderHueTranslator.GetHueVector(0, false, alpha));

        _name.Alpha = _count.Alpha = alpha;
        _name.Draw(batcher, x + TEXT_X, y + ((HEIGHT - _name.MeasuredSize.Y) >> 1));
        _count.Draw(batcher, x + Width - _count.MeasuredSize.X - 4, y + ((HEIGHT - _count.MeasuredSize.Y) >> 1));

        return base.Draw(batcher, x, y);
    }

    /// <inheritdoc/>
    public override void Dispose()
    {
        _name.Dispose();
        _count.Dispose();
        base.Dispose();
    }
}
