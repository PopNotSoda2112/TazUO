#nullable enable
using System;
using ClassicUO.Game.Managers;

namespace ClassicUO.Game.UI.Controls;

/// <summary>
/// A scroll area for long lists: its content glides to where the scroll bar points, and only children in view are
/// drawn. Children must report their real height.
/// </summary>
public sealed class SmoothScrollArea : ScrollArea
{
    /// <summary>
    /// How quickly the content catches up. It covers about two thirds of what is left in 1 / this seconds: enough to
    /// soften the wheel's steps, while the list still stops as the wheel does.
    /// </summary>
    private const float CATCH_UP_PER_SECOND = 90f;

    private const float CLOSE_ENOUGH = 0.5f;

    private float _shown;

    /// <param name="x">Left edge in the parent</param>
    /// <param name="y">Top edge in the parent</param>
    /// <param name="width">Width, of which the scroll bar takes <see cref="ScrollArea.SCROLLBAR_WIDTH"/></param>
    /// <param name="height">Height of the visible part</param>
    public SmoothScrollArea(int x, int y, int width, int height) : base(x, y, width, height, true)
    {
    }

    protected override int ShownScroll => (int)MathF.Round(_shown);

    public override void PreDraw()
    {
        int before = ShownScroll;
        _shown = Glide(_shown, ScrollValue, Time.Delta);

        if (ShownScroll != before)
            UIManager.InvalidateMouseOver();

        base.PreDraw();
    }

    /// <summary>The next position on the way to a target, the same after any number of frames</summary>
    /// <param name="shown">The current position</param>
    /// <param name="target">Where it is going</param>
    /// <param name="seconds">The time since the last frame</param>
    /// <returns>The new position, never past the target</returns>
    internal static float Glide(float shown, int target, float seconds)
    {
        float left = target - shown;

        if (Math.Abs(left) <= CLOSE_ENOUGH)
            return target;

        return shown + left * (1f - MathF.Exp(-CATCH_UP_PER_SECOND * Math.Max(0f, seconds)));
    }

    protected override bool ShouldDraw(IGui child, int top) => top < Height && top + child.Height > 0;
}
