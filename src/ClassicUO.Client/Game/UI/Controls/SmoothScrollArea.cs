#nullable enable
using System;
using System.Collections.Generic;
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

    /// <summary>Where each list with a name of its own was last scrolled to</summary>
    private static readonly Dictionary<(uint Gump, int List), int> _places = new();

    private float _shown;
    private (uint Gump, int List)? _name;
    private bool _isPlaced;
    private (int Top, int Bottom)? _wanted;

    /// <param name="x">Left edge in the parent</param>
    /// <param name="y">Top edge in the parent</param>
    /// <param name="width">Width, of which the scroll bar takes <see cref="ScrollArea.SCROLLBAR_WIDTH"/></param>
    /// <param name="height">Height of the visible part</param>
    public SmoothScrollArea(int x, int y, int width, int height) : base(x, y, width, height, true)
    {
    }

    /// <summary>
    /// Opens the list where one with the same name was last scrolled to, and remembers where it is left. For gumps the
    /// server sends again after every click.
    /// </summary>
    /// <param name="gump">The kind of gump</param>
    /// <param name="list">Which of its lists</param>
    public void RememberPlace(uint gump, int list) => _name = (gump, list);

    /// <summary>Scrolls just far enough to show a part of the content, once the content has been measured</summary>
    /// <param name="top">The part's top edge in the content</param>
    /// <param name="bottom">Its bottom edge</param>
    public void BringIntoView(int top, int bottom) => _wanted = (top, bottom);

    /// <summary>The nearest scroll position that shows a part of the content, or its top when it's taller than the view</summary>
    /// <param name="scroll">The current position</param>
    /// <param name="view">The height of the view</param>
    /// <param name="top">The part's top edge in the content</param>
    /// <param name="bottom">Its bottom edge</param>
    /// <returns>The position</returns>
    internal static int ScrollToShow(int scroll, int view, int top, int bottom) => Math.Min(Math.Max(scroll, bottom - view), top);

    protected override int ShownScroll => (int)MathF.Round(_shown);

    public override void PreDraw()
    {
        int before = ShownScroll;
        _shown = Glide(_shown, ScrollValue, Time.Delta);

        if (ShownScroll != before)
            UIManager.InvalidateMouseOver();

        base.PreDraw();

        if (_name is { } name)
            KeepPlace(name);

        if (_wanted is { } wanted)
        {
            _wanted = null;
            ScrollTo(ScrollToShow(ScrollValue, Height, wanted.Top, wanted.Bottom));
        }
    }

    /// <summary>The scroll bar only knows its limits once the content has been measured, so the place is found again after that</summary>
    private void KeepPlace((uint Gump, int List) name)
    {
        if (_isPlaced)
        {
            _places[name] = ScrollValue;
            return;
        }

        _isPlaced = true;

        if (_places.TryGetValue(name, out int place))
        {
            ScrollTo(place);
            _shown = ScrollValue;
            base.PreDraw();
        }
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
