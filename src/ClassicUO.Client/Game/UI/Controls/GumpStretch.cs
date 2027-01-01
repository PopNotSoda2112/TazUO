#nullable enable
using System;
using System.Collections.Generic;
using ClassicUO.Game.UI.Gumps;
using Microsoft.Xna.Framework;

namespace ClassicUO.Game.UI.Controls;

/// <summary>How a control moves and grows with its gump, in percent of what the gump gained over its smallest size</summary>
/// <param name="X">How much its left edge moves</param>
/// <param name="Y">How much its top edge moves</param>
/// <param name="Width">How much wider it gets</param>
/// <param name="Height">How much taller it gets</param>
public readonly record struct GumpStretch(int X, int Y, int Width, int Height)
{
    /// <summary>The server gump layout command that sets it for the controls that follow</summary>
    public const string COMMAND = "stretch";

    private const int PARTS = 5;
    private const int WHOLE = 100;

    /// <summary>Reads "stretch x y width height"</summary>
    /// <param name="parts">The command and its values</param>
    /// <returns>The values, or none when one is missing or wrong</returns>
    public static GumpStretch Read(List<string> parts) =>
        parts.Count >= PARTS
        && int.TryParse(parts[1], out int x)
        && int.TryParse(parts[2], out int y)
        && int.TryParse(parts[3], out int width)
        && int.TryParse(parts[4], out int height)
            ? new GumpStretch(x, y, width, height)
            : default;

    /// <summary>Where a control goes when its gump changes size. Edges are rounded as the server does, so nothing jumps later.</summary>
    /// <param name="box">Where it is now</param>
    /// <param name="from">What the gump has gained over its smallest size now, in the server's numbers</param>
    /// <param name="to">The same after the change</param>
    /// <param name="scale">How much larger than the server's numbers the gump is drawn</param>
    /// <returns>The new place</returns>
    internal Rectangle Apply(Rectangle box, Point from, Point to, double scale)
    {
        int left = Moved(X, from.X, to.X);
        int top = Moved(Y, from.Y, to.Y);

        return new Rectangle(
            box.X + (int)(left * scale),
            box.Y + (int)(top * scale),
            Math.Max(0, box.Width + (int)((Moved(X + Width, from.X, to.X) - left) * scale)),
            Math.Max(0, box.Height + (int)((Moved(Y + Height, from.Y, to.Y) - top) * scale))
        );
    }

    private static int Moved(int percent, int from, int to) => to * percent / WHOLE - from * percent / WHOLE;
}

/// <summary>The controls of a server gump that stretch with it</summary>
public sealed class StretchingControls
{
    private readonly List<(IGui Control, GumpStretch Stretch)> _controls = [];
    private readonly List<Rectangle> _boxes = [];
    private int _seen;

    /// <summary>How the controls added from now on stretch</summary>
    public GumpStretch Current { get; set; }

    /// <summary>Notes the controls a gump got since the last call. Needed before <see cref="Current"/> changes or a control moves into a list.</summary>
    /// <param name="gump">The gump being built</param>
    public void Note(Gump gump)
    {
        for (int i = _seen; i < gump.Children.Count; i++)
        {
            if (Current != default)
                _controls.Add((gump.Children[i], Current));
        }

        _seen = gump.Children.Count;
    }

    /// <summary>Takes the places the controls have now as those to start from</summary>
    internal void Measure()
    {
        _boxes.Clear();

        foreach ((IGui control, _) in _controls)
            _boxes.Add(new Rectangle(control.X, control.Y, control.Width, control.Height));
    }

    /// <summary>Puts every control where it goes at another size</summary>
    /// <param name="from">What the gump had gained over its smallest size when <see cref="Measure"/> was called</param>
    /// <param name="to">What it gains now</param>
    /// <param name="scale">How much larger than the server's numbers the gump is drawn</param>
    internal void Apply(Point from, Point to, double scale)
    {
        for (int i = 0; i < _boxes.Count; i++)
        {
            (IGui control, GumpStretch stretch) = _controls[i];
            Rectangle box = stretch.Apply(_boxes[i], from, to, scale);

            control.X = box.X;
            control.Y = box.Y;

            if (control is HtmlControl html)
            {
                html.Resize(box.Width, box.Height);
                continue;
            }

            control.Width = box.Width;
            control.Height = box.Height;
        }
    }
}
