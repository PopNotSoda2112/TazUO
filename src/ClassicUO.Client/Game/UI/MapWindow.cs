#nullable enable
using System;
using ClassicUO.Configuration;
using ClassicUO.Game.Managers;
using ClassicUO.Game.UI.Gumps;
using ClassicUO.Input;
using ClassicUO.Renderer;
using ClassicUO.Utility.Logging;
using Microsoft.Xna.Framework;
using SDL3;

namespace ClassicUO.Game.UI;

/// <summary>The window beside the game's that shows <see cref="SecondScreen"/>, with the world map. Main thread only.</summary>
internal sealed class MapWindow
{
    private const int START_SIZE = 900;
    private const int IDLE_INTERVAL = 33;

    private readonly GameController _game;
    private readonly Action<int, int> _drawContents;
    private SecondWindow? _window;
    private WorldMapGump? _map;
    private long _nextFrame;
    private bool _isCloseRequested;

    /// <summary>Makes nothing yet; the window is made when it is first opened</summary>
    /// <param name="game">The game it belongs to</param>
    public MapWindow(GameController game)
    {
        _game = game;
        _drawContents = DrawContents;
    }

    /// <summary>Opens it</summary>
    /// <param name="map">The map to show</param>
    /// <param name="isAtCursor">Whether to open at the cursor instead of where it was last</param>
    /// <returns>False when the system refused to make a window.</returns>
    public bool TryOpen(WorldMapGump map, bool isAtCursor)
    {
        MapWindowSettings? settings = ProfileManager.CurrentProfile?.WorldMapWindow;
        Rectangle bounds = settings?.GetBounds() ?? new Rectangle(0, 0, START_SIZE, START_SIZE);

        if (isAtCursor)
            bounds.Location = CursorOnDesktop();

        try
        {
            _window ??= new SecondWindow(_game.GraphicsDevice, _game.Window.Handle, TazLang.Get("map_own_window_title"));
        }
        catch (InvalidOperationException e)
        {
            Log.Error($"No window for the map: {e.Message}");
            return false;
        }

        _window.Show(bounds, isAtCursor || settings?.GetBounds() != null);
        _map = map;
        _isCloseRequested = false;
        SecondScreen.Size = _window.Size;

        if (settings != null)
            settings.IsUsed = true;

        return true;
    }

    /// <summary>Brings it to the front</summary>
    public void Raise() => _window?.Raise();

    /// <summary>Switches between the whole screen and a window</summary>
    public void ToggleFullscreen()
    {
        RememberBounds();
        _window?.ToggleFullscreen();
    }

    /// <summary>
    /// Closes it before the next frame and puts the map back into the game. Not right away: the system quits the game
    /// when the last visible window but one is hidden while it is being closed.
    /// </summary>
    public void Close() => _isCloseRequested = true;

    /// <summary>Closes it right away, to be opened again with the next world map</summary>
    public void Suspend()
    {
        if (_window is not { IsOpen: true })
            return;

        RememberBounds();
        _window.Hide();
        Mouse.SetWindow(false);
        UIManager.ShowContextMenu(null);
        _map?.ReturnFromOwnWindow();
        _map = null;
    }

    /// <summary>
    /// Handles what happens to this window. The mouse and the keyboard are left to the game, which is told by
    /// <see cref="Mouse.IsInOtherWindow"/> where the cursor is.
    /// </summary>
    /// <param name="sdlEvent">The event</param>
    /// <returns>True when the event is not for the game.</returns>
    public bool Handle(ref SDL.SDL_Event sdlEvent)
    {
        if (_window is not { IsOpen: true })
            return false;

        bool isOwn = _window.Owns(ref sdlEvent);

        switch ((SDL.SDL_EventType)sdlEvent.type)
        {
            case SDL.SDL_EventType.SDL_EVENT_MOUSE_MOTION:
            case SDL.SDL_EventType.SDL_EVENT_MOUSE_BUTTON_DOWN:
            case SDL.SDL_EventType.SDL_EVENT_MOUSE_BUTTON_UP:
            case SDL.SDL_EventType.SDL_EVENT_MOUSE_WHEEL:
                Mouse.SetWindow(isOwn);
                return false;

            case SDL.SDL_EventType.SDL_EVENT_WINDOW_MOUSE_LEAVE when isOwn:
                Mouse.LeaveOtherWindow();
                return true;

            // The game stays active, and forgets held keys, as when switching to and from its own window
            case SDL.SDL_EventType.SDL_EVENT_WINDOW_FOCUS_GAINED:
            case SDL.SDL_EventType.SDL_EVENT_WINDOW_FOCUS_LOST:
            case SDL.SDL_EventType.SDL_EVENT_KEY_DOWN:
            case SDL.SDL_EventType.SDL_EVENT_KEY_UP:
            case SDL.SDL_EventType.SDL_EVENT_TEXT_INPUT:
                return false;

            case SDL.SDL_EventType.SDL_EVENT_WINDOW_CLOSE_REQUESTED when isOwn:
                Close();
                return true;

            // The system only quits the game when no other window is left
            case SDL.SDL_EventType.SDL_EVENT_WINDOW_CLOSE_REQUESTED:
                Suspend();
                return false;

            default:
                return isOwn;
        }
    }

    /// <summary>Draws it when its next frame is due. Call after the game's frame was presented.</summary>
    /// <param name="batcher">The batcher, which must not be drawing</param>
    public void Draw(UltimaBatcher2D batcher)
    {
        if (_window is not { IsOpen: true } || _map == null)
            return;

        if (_isCloseRequested || _map.IsDisposed)
        {
            // A map that was closed itself opens in its own window again
            if (_isCloseRequested && ProfileManager.CurrentProfile is { } profile)
                profile.WorldMapWindow.IsUsed = false;

            _isCloseRequested = false;
            Suspend();
            return;
        }

        SecondScreen.Size = _window.Size;
        _map.FillOwnWindow();
        long now = Environment.TickCount64;

        if (!Mouse.IsInOtherWindow && now < _nextFrame)
            return;

        _nextFrame = now + IDLE_INTERVAL;
        _window.Draw(batcher, _drawContents);
    }

    private void RememberBounds()
    {
        if (_window is { IsFullscreen: false })
            ProfileManager.CurrentProfile?.WorldMapWindow.SetBounds(_window.Bounds);
    }

    private void DrawContents(int width, int height)
    {
        UltimaBatcher2D batcher = _game.Batcher;
        var toWindow = Matrix.CreateTranslation(-SecondScreen.LEFT, 0, 0);
        UIManager.DrawSecondScreen(batcher, toWindow);

        if (!Mouse.IsInOtherWindow)
            return;

        batcher.Begin(null, toWindow);
        _game.UO.GameCursor?.Draw(batcher);
        batcher.End();
    }

    private static Point CursorOnDesktop()
    {
        SDL.SDL_GetGlobalMouseState(out float x, out float y);

        return new Point((int)x, (int)y);
    }
}
