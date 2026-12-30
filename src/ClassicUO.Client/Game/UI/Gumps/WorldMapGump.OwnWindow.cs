#nullable enable
using System;
using ClassicUO.Configuration;
using ClassicUO.Input;
using Microsoft.Xna.Framework;

namespace ClassicUO.Game.UI.Gumps;

/// <summary>Showing the world map in a window of its own, outside the game's</summary>
public partial class WorldMapGump
{
    // Set until the first update, as a window can't be opened while the profile is still being read
    private bool _isOwnWindowDue = ProfileManager.CurrentProfile?.WorldMapWindow.IsUsed ?? false;
    private bool _isPressedInOwnWindow;

    /// <summary>Whether it is in its own window</summary>
    internal bool IsInOwnWindow { get; private set; }

    /// <summary>Moves it out of the game, or brings its window to the front when it is out already</summary>
    /// <param name="isAtCursor">Whether the window opens at the cursor, where the system allows that</param>
    internal void MoveToOwnWindow(bool isAtCursor = false)
    {
        MapWindow window = Client.Game.MapWindow;

        if (IsInOwnWindow)
        {
            window.Raise();
            return;
        }

        if (_isFullscreen)
            ToggleFullscreen();

        if (!window.TryOpen(this, isAtCursor))
            return;

        _preFullscreenBounds = new Rectangle(X, Y, Width, Height);
        IsInOwnWindow = true;
        FillOwnWindow();
        SaveSettings();
    }

    /// <summary>Puts it back where it was in the game. The window calls this when it closes.</summary>
    internal void ReturnFromOwnWindow()
    {
        IsInOwnWindow = false;

        if (IsDisposed)
            return;

        X = _preFullscreenBounds.X;
        Y = _preFullscreenBounds.Y;
        ShowBorder = CanMove = !IsLocked;
        ApplySize(_preFullscreenBounds.Width, _preFullscreenBounds.Height);
        SetInScreen();
        SaveSettings();
    }

    /// <summary>Takes up the whole of its own window, which can't be moved or resized from within</summary>
    internal void FillOwnWindow()
    {
        X = SecondScreen.LEFT;
        Y = 0;
        CanMove = false;

        if (ShowBorder)
            ShowBorder = false;

        if (Width != SecondScreen.Size.X || Height != SecondScreen.Size.Y)
            ApplySize(SecondScreen.Size.X, SecondScreen.Size.Y);
    }

    /// <summary>Dropping it outside the game's window gives it a window of its own</summary>
    /// <param name="x">The cursor's horizontal position on the map</param>
    /// <param name="y">The cursor's vertical position on the map</param>
    protected override void OnDragEnd(int x, int y)
    {
        bool isOutside = !SecondScreen.BoundsAt(0).Contains(Mouse.Position);
        base.OnDragEnd(x, y);

        if (isOutside && !IsInOwnWindow)
            MoveToOwnWindow(true);
    }

    private void OpenOwnWindowWhenDue()
    {
        if (!_isOwnWindowDue)
            return;

        _isOwnWindowDue = false;
        MoveToOwnWindow();
    }

    // In the game a drag moves the map's window, unless the view is free. Here there is nothing to move but the view.
    private void BeginDragInOwnWindow()
    {
        if (!_isPressedInOwnWindow || !Mouse.LButtonPressed)
            return;

        Point moved = Mouse.LDragOffset;

        if (Math.Abs(moved.X) <= CLICK_REACH && Math.Abs(moved.Y) <= CLICK_REACH)
            return;

        _isPressedInOwnWindow = false;
        FreeView = true;
        _lastScroll.X = _center.X;
        _lastScroll.Y = _center.Y;
        _isScrolling = true;
        Client.Game.UO.GameCursor.IsDraggingCursorForced = true;
    }
}
