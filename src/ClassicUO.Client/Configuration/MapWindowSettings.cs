#nullable enable
using Microsoft.Xna.Framework;

namespace ClassicUO.Configuration;

/// <summary>What is remembered about the world map's own window</summary>
public class MapWindowSettings
{
    /// <summary>Whether the world map opens in its own window</summary>
    public bool IsUsed { get; set; }

    /// <summary>The distance from the left of the desktop</summary>
    public int X { get; set; }

    /// <summary>The distance from the top of the desktop</summary>
    public int Y { get; set; }

    /// <summary>The width, or 0 when it was never opened</summary>
    public int Width { get; set; }

    /// <summary>The height, or 0 when it was never opened</summary>
    public int Height { get; set; }

    /// <summary>Remembers where the window is</summary>
    /// <param name="bounds">Its place on the desktop</param>
    public void SetBounds(Rectangle bounds)
    {
        X = bounds.X;
        Y = bounds.Y;
        Width = bounds.Width;
        Height = bounds.Height;
    }

    /// <summary>Where the window was</summary>
    /// <returns>Null when it was never opened.</returns>
    public Rectangle? GetBounds() => Width > 0 && Height > 0 ? new Rectangle(X, Y, Width, Height) : null;
}
