#nullable enable
using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using SDL3;

namespace ClassicUO.Renderer;

/// <summary>
/// A window beside the game's own, drawn with the same graphics device. Use it on the main thread only, and draw it
/// after the game's frame was presented, since it goes through the same back buffer.
/// </summary>
public sealed class SecondWindow
{
    private const SDL.SDL_WindowFlags GRAPHICS_FLAGS = SDL.SDL_WindowFlags.SDL_WINDOW_OPENGL
        | SDL.SDL_WindowFlags.SDL_WINDOW_VULKAN
        | SDL.SDL_WindowFlags.SDL_WINDOW_METAL;

    private const SDL.SDL_WindowFlags UNSEEN_FLAGS = SDL.SDL_WindowFlags.SDL_WINDOW_HIDDEN
        | SDL.SDL_WindowFlags.SDL_WINDOW_MINIMIZED
        | SDL.SDL_WindowFlags.SDL_WINDOW_OCCLUDED;

    // The buffer grows in steps, as growing it halts the graphics card and a window is often resized gradually
    private const int BUFFER_STEP = 256;

    private const int MIN_SIZE = 200;

    private readonly GraphicsDevice _device;
    private readonly IntPtr _mainWindow;
    private readonly IntPtr _window;
    private RenderTarget2D? _target;

    /// <summary>Whether it is open, even when it is minimized or covered</summary>
    public bool IsOpen { get; private set; }

    /// <summary>Whether it covers a whole screen</summary>
    public bool IsFullscreen => (SDL.SDL_GetWindowFlags(_window) & SDL.SDL_WindowFlags.SDL_WINDOW_FULLSCREEN) != 0;

    /// <summary>The size of its picture</summary>
    public Point Size
    {
        get
        {
            SDL.SDL_GetWindowSizeInPixels(_window, out int width, out int height);

            return new Point(width, height);
        }
    }

    /// <summary>Its place on the desktop. Some systems, such as Wayland, don't tell the position.</summary>
    public Rectangle Bounds
    {
        get
        {
            SDL.SDL_GetWindowPosition(_window, out int x, out int y);
            SDL.SDL_GetWindowSize(_window, out int width, out int height);

            return new Rectangle(x, y, width, height);
        }
    }

    /// <summary>Makes a window, which stays hidden until <see cref="Show"/></summary>
    /// <param name="device">The game's graphics device</param>
    /// <param name="mainWindow">The game's window</param>
    /// <param name="title">What its title bar says</param>
    /// <exception cref="InvalidOperationException">The system refused to make a window.</exception>
    public SecondWindow(GraphicsDevice device, IntPtr mainWindow, string title)
    {
        _device = device;
        _mainWindow = mainWindow;
        SDL.SDL_WindowFlags graphics = SDL.SDL_GetWindowFlags(mainWindow) & GRAPHICS_FLAGS;
        _window = SDL.SDL_CreateWindow(title, MIN_SIZE, MIN_SIZE,
            graphics | SDL.SDL_WindowFlags.SDL_WINDOW_RESIZABLE | SDL.SDL_WindowFlags.SDL_WINDOW_HIDDEN);

        if (_window == IntPtr.Zero)
            throw new InvalidOperationException(SDL.SDL_GetError());

        SDL.SDL_SetWindowMinimumSize(_window, MIN_SIZE, MIN_SIZE);

        // Each window has to ask for typed text
        SDL.SDL_StartTextInput(_window);
    }

    /// <summary>Whether an event belongs to this window</summary>
    /// <param name="sdlEvent">The event</param>
    /// <returns>True for its own events only.</returns>
    public bool Owns(ref SDL.SDL_Event sdlEvent) => SDL.SDL_GetWindowFromEvent(ref sdlEvent) == _window;

    /// <summary>Opens it</summary>
    /// <param name="bounds">Its place on the desktop</param>
    /// <param name="hasPosition">Whether to use the position of the bounds, and not only their size</param>
    public void Show(Rectangle bounds, bool hasPosition)
    {
        IsOpen = true;
        SDL.SDL_SetWindowSize(_window, Math.Max(MIN_SIZE, bounds.Width), Math.Max(MIN_SIZE, bounds.Height));

        if (hasPosition && IsOnAScreen(bounds))
            SDL.SDL_SetWindowPosition(_window, bounds.X, bounds.Y);

        SDL.SDL_ShowWindow(_window);
        SDL.SDL_RaiseWindow(_window);
    }

    /// <summary>Brings it to the front</summary>
    public void Raise() => SDL.SDL_RaiseWindow(_window);

    /// <summary>Switches between the whole screen and a window</summary>
    public void ToggleFullscreen() => SDL.SDL_SetWindowFullscreen(_window, !IsFullscreen);

    /// <summary>
    /// Closes it. The window itself is kept for the next <see cref="Show"/>, because the graphics device may hold on to
    /// every window it has drawn to.
    /// </summary>
    public void Hide()
    {
        IsOpen = false;
        SDL.SDL_HideWindow(_window);
        _target?.Dispose();
        _target = null;
    }

    /// <summary>
    /// Shows the game's own frame. It is only a part of the back buffer once that was enlarged for a second window.
    /// </summary>
    /// <param name="device">The game's graphics device</param>
    /// <param name="width">The width of the game's frame</param>
    /// <param name="height">The height of the game's frame</param>
    /// <returns>False when the buffer has the usual size, so that the frame is to be presented as usual.</returns>
    public static bool TryPresentMain(GraphicsDevice device, int width, int height)
    {
        PresentationParameters buffer = device.PresentationParameters;

        if (buffer.BackBufferWidth <= width && buffer.BackBufferHeight <= height)
            return false;

        device.Present(new Rectangle(0, 0, width, height), null, IntPtr.Zero);

        return true;
    }

    /// <summary>Draws and shows a frame. The game's own frames must go through <see cref="TryPresentMain"/>.</summary>
    /// <param name="batcher">The batcher, which must not be drawing</param>
    /// <param name="draw">Draws the contents, given the width and height to fill. It begins and ends the batcher itself.</param>
    /// <returns>False when nothing was drawn, as the window can't be seen.</returns>
    public bool Draw(UltimaBatcher2D batcher, Action<int, int> draw)
    {
        if (!IsOpen || (SDL.SDL_GetWindowFlags(_window) & UNSEEN_FLAGS) != 0
            || !SDL.SDL_GetWindowSizeInPixels(_window, out int width, out int height) || width <= 0 || height <= 0)
            return false;

        if (_target == null || _target.IsDisposed || _target.Width != width || _target.Height != height)
        {
            _target?.Dispose();
            _target = new RenderTarget2D(_device, width, height, false, SurfaceFormat.Color, DepthFormat.None);
        }

        try
        {
            _device.SetRenderTarget(_target);
            _device.Clear(Color.Black);
            draw(width, height);
        }
        finally
        {
            _device.SetRenderTarget(null);
        }

        Present(batcher, _target);

        return true;
    }

    private void Present(UltimaBatcher2D batcher, RenderTarget2D target)
    {
        IntPtr context = SDL.SDL_GL_GetCurrentContext();
        bool isOpenGl = context != IntPtr.Zero;
        Point size = new(target.Width, target.Height);

        // OpenGL draws straight to a window. Everything else goes through the back buffer, which has to be large enough.
        if (!isOpenGl)
            EnlargeBuffer(size);

        PresentationParameters buffer = _device.PresentationParameters;

        if (isOpenGl && !DrawsDirectly(buffer))
        {
            float scale = Math.Min(1f, Math.Min(buffer.BackBufferWidth / (float)size.X, buffer.BackBufferHeight / (float)size.Y));
            size = new Point((int)(size.X * scale), (int)(size.Y * scale));
        }

        // OpenGL counts from the bottom, and FNA turns that around with the height of the game's window
        var area = new Rectangle(0, isOpenGl ? buffer.BackBufferHeight - size.Y : 0, size.X, size.Y);
        int swapInterval = 0;

        if (isOpenGl)
        {
            SDL.SDL_GL_GetSwapInterval(out swapInterval);
            SDL.SDL_GL_MakeCurrent(_window, context);

            // Waiting for two screens in turn would slow the game down
            SDL.SDL_GL_SetSwapInterval(0);
        }

        try
        {
            _device.Clear(Color.Black);
            _device.Viewport = new Viewport(area);
            _device.ScissorRectangle = area;
            batcher.Begin();
            batcher.SetSampler(size.X == target.Width ? SamplerState.PointClamp : SamplerState.LinearClamp);
            batcher.Draw(target, new Rectangle(0, 0, size.X, size.Y), target.Bounds, new Vector3(0, 0, 1f));
            batcher.SetSampler(null);
            batcher.End();
            _device.Present(new Rectangle(0, 0, size.X, size.Y), null, _window);
        }
        finally
        {
            if (isOpenGl)
            {
                SDL.SDL_GL_MakeCurrent(_mainWindow, context);
                SDL.SDL_GL_SetSwapInterval(swapInterval);
            }

            var whole = new Rectangle(0, 0, buffer.BackBufferWidth, buffer.BackBufferHeight);
            _device.Viewport = new Viewport(whole);
            _device.ScissorRectangle = whole;
        }
    }

    // The screen it was on may be gone, and part of the title bar has to be within reach
    private static bool IsOnAScreen(Rectangle bounds)
    {
        const int REACH = 100;
        var titleBar = new SDL.SDL_Rect { x = bounds.X, y = bounds.Y, w = bounds.Width, h = 1 };

        if (!SDL.SDL_GetDisplayBounds(SDL.SDL_GetDisplayForRect(ref titleBar), out SDL.SDL_Rect screen))
            return false;

        int visible = Math.Min(titleBar.x + titleBar.w, screen.x + screen.w) - Math.Max(titleBar.x, screen.x);

        return visible >= REACH && titleBar.y >= screen.y && titleBar.y < screen.y + screen.h - REACH;
    }

    private void EnlargeBuffer(Point size)
    {
        PresentationParameters buffer = _device.PresentationParameters;

        if (size.X <= buffer.BackBufferWidth && size.Y <= buffer.BackBufferHeight)
            return;

        buffer = buffer.Clone();
        buffer.BackBufferWidth = Math.Max(buffer.BackBufferWidth, (size.X + BUFFER_STEP - 1) / BUFFER_STEP * BUFFER_STEP);
        buffer.BackBufferHeight = Math.Max(buffer.BackBufferHeight, (size.Y + BUFFER_STEP - 1) / BUFFER_STEP * BUFFER_STEP);
        _device.Reset(buffer);
    }

    // FNA puts a buffer in between when the game's window has another size than its picture, or for antialiasing
    private bool DrawsDirectly(PresentationParameters buffer) =>
        buffer.MultiSampleCount == 0
        && SDL.SDL_GetWindowSizeInPixels(_mainWindow, out int width, out int height)
        && width == buffer.BackBufferWidth && height == buffer.BackBufferHeight;
}
