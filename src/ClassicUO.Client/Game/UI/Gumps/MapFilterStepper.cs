#nullable enable
using System;
using ClassicUO.Assets;
using ClassicUO.Game.UI.Controls;
using ClassicUO.Input;
using ClassicUO.Renderer;
using Microsoft.Xna.Framework;

namespace ClassicUO.Game.UI.Gumps;

/// <summary>One line of the world map's filters with a value that two buttons change</summary>
internal sealed class MapFilterStepper : Control
{
    private const int TEXT_X = 26;
    private const int TEXT_SIZE = 15;
    private const int BUTTON_WIDTH = 20;
    private const int VALUE_WIDTH = 124;

    private readonly TextBox _name, _value, _less, _more;
    private readonly Func<string> _describeValue;
    private readonly Action<int> _step;

    private int LessX => Width - VALUE_WIDTH - BUTTON_WIDTH * 2;
    private int MoreX => Width - BUTTON_WIDTH;

    /// <summary>Makes a row</summary>
    /// <param name="name">Its name</param>
    /// <param name="describeValue">The value to show; asked every frame</param>
    /// <param name="step">Changes the value, by 1 or -1</param>
    public MapFilterStepper(string name, Func<string> describeValue, Action<int> step)
    {
        _describeValue = describeValue;
        _step = step;
        Height = MapFilterRow.HEIGHT;
        AcceptMouseInput = true;
        WantUpdateSize = false;

        _name = CreateText(name);
        _value = CreateText(describeValue());
        _less = CreateText("<");
        _more = CreateText(">");
    }

    /// <inheritdoc/>
    public override void OnMouseUp(int x, int y, MouseButtonType button)
    {
        if (button == MouseButtonType.Left && MouseIsOver)
            Step(x);
        else
            base.OnMouseUp(x, y, button);
    }

    /// <summary>Counts the second click of two quick ones, which would otherwise be lost</summary>
    public override bool OnMouseDoubleClick(int x, int y, MouseButtonType button)
    {
        if (button == MouseButtonType.Left)
            Step(x);

        return true;
    }

    /// <inheritdoc/>
    public override bool Draw(UltimaBatcher2D batcher, int x, int y)
    {
        string value = _describeValue();

        if (_value.Text != value)
            _value.Text = value;

        _name.Draw(batcher, x + TEXT_X, Middle(_name, y));
        DrawButton(batcher, _less, x, y, LessX);
        DrawButton(batcher, _more, x, y, MoreX);
        _value.Draw(batcher, x + LessX + BUTTON_WIDTH + ((VALUE_WIDTH - _value.MeasuredSize.X) >> 1), Middle(_value, y));

        return base.Draw(batcher, x, y);
    }

    /// <inheritdoc/>
    public override void Dispose()
    {
        _name.Dispose();
        _value.Dispose();
        _less.Dispose();
        _more.Dispose();
        base.Dispose();
    }

    private void Step(int x)
    {
        if (x >= MoreX)
            _step(1);
        else if (x >= LessX && x < LessX + BUTTON_WIDTH)
            _step(-1);
    }

    private void DrawButton(UltimaBatcher2D batcher, TextBox text, int x, int y, int left)
    {
        int mouse = Mouse.Position.X - ScreenCoordinateX;
        bool isHovered = MouseIsOver && mouse >= left && mouse < left + BUTTON_WIDTH;
        batcher.Draw(SolidColorTextureCache.GetTexture(Color.White),
            new Rectangle(x + left, y + 2, BUTTON_WIDTH, MapFilterRow.HEIGHT - 4),
            ShaderHueTranslator.GetHueVector(0, false, isHovered ? 0.35f : 0.15f));
        text.Draw(batcher, x + left + ((BUTTON_WIDTH - text.MeasuredSize.X) >> 1), Middle(text, y));
    }

    private static int Middle(TextBox text, int y) => y + ((MapFilterRow.HEIGHT - text.MeasuredSize.Y) >> 1);

    private static TextBox CreateText(string text) =>
        TextBox.GetOne(text, TrueTypeLoader.EMBEDDED_FONT, TEXT_SIZE, Color.White, TextBox.RTLOptions.Default().DisableCommands());
}
