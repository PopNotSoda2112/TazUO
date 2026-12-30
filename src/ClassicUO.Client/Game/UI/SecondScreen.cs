#nullable enable
using Microsoft.Xna.Framework;

namespace ClassicUO.Game.UI;

/// <summary>
/// The part of the interface that is shown in a window beside the game's. It lies far to the right of the game's own
/// part, so that gumps and the cursor there never meet those in the game, and everything else works as usual.
/// </summary>
internal static class SecondScreen
{
    /// <summary>Where it starts. Its top is at 0.</summary>
    public const int LEFT = 200000;

    // Nothing in the game's own window gets near this, even at the smallest scale on the largest screen
    private const int BORDER = LEFT / 2;

    /// <summary>How large its window is</summary>
    public static Point Size { get; set; }

    /// <summary>Whether something at this position belongs to it</summary>
    /// <param name="x">The horizontal position in the interface</param>
    /// <returns>False for the game's own window.</returns>
    public static bool Contains(int x) => x >= BORDER;

    /// <summary>The bounds of the window that something is in, which it should stay within</summary>
    /// <param name="x">Its horizontal position in the interface</param>
    /// <returns>The bounds, in the interface's coordinates.</returns>
    public static Rectangle BoundsAt(int x) => Contains(x)
        ? new Rectangle(LEFT, 0, Size.X, Size.Y)
        : new Rectangle(0, 0, ScaleHelper.LogicalWindowWidth, ScaleHelper.LogicalWindowHeight);
}
