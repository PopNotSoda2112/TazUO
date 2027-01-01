#nullable enable

using System;
using ClassicUO.Input;
using ClassicUO.Renderer;
using Microsoft.Xna.Framework;

namespace ClassicUO.Game.UI.Controls;

/// <summary>A box to click that lights up under the mouse and stays lit while it's chosen. What it shows is added as children.</summary>
public sealed class PlateButton : Control
{
    private const float CHOSEN = 0.51f, UNDER_MOUSE = 0.25f, DARKNESS = 0.67f;

    private static readonly Color _plate = new(150, 96, 30);

    private readonly Action _clicked;
    private readonly Func<bool>? _isChosen;
    private readonly bool _hasFrame;

    /// <param name="box">Where it goes</param>
    /// <param name="clicked">What a click does</param>
    /// <param name="isChosen">Whether it's the chosen one, asked every frame</param>
    /// <param name="hasFrame">Gives it a gold frame, as on a tab</param>
    public PlateButton(Rectangle box, Action clicked, Func<bool>? isChosen = null, bool hasFrame = false)
    {
        _clicked = clicked;
        _isChosen = isChosen;
        _hasFrame = hasFrame;
        X = box.X;
        Y = box.Y;
        Width = box.Width;
        Height = box.Height;
        AcceptMouseInput = true;
        CanMove = false;
        WantUpdateSize = false;
    }

    public override bool Draw(UltimaBatcher2D batcher, int x, int y)
    {
        var box = new Rectangle(x, y, Width, Height);

        if (_hasFrame)
            PaintedPanel.Fill(batcher, box, Color.Black, DARKNESS);

        if (_isChosen?.Invoke() == true)
            PaintedPanel.Fill(batcher, box, _plate, CHOSEN);
        else if (MouseIsOver)
            PaintedPanel.Fill(batcher, box, _plate, UNDER_MOUSE);

        if (_hasFrame)
            PaintedPanel.Frame(batcher, box);

        return base.Draw(batcher, x, y);
    }

    public override void OnMouseUp(int x, int y, MouseButtonType button)
    {
        base.OnMouseUp(x, y, button);

        if (button == MouseButtonType.Left && MouseIsOver)
            _clicked();
    }
}
