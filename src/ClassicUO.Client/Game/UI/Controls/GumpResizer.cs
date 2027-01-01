#nullable enable
using System;
using System.Collections.Generic;
using ClassicUO.Game.Managers;
using ClassicUO.Game.UI.Gumps;
using ClassicUO.Input;
using ClassicUO.Renderer;
using Microsoft.Xna.Framework;

namespace ClassicUO.Game.UI.Controls;

/// <summary>
/// Lets the player drag a gump's right edge, bottom edge or corner. A server gump's <see cref="StretchingControls"/>
/// follow the mouse, and letting go presses one of the gump's buttons with the new size as a text entry, so the server
/// can send the gump again that large. One of the client's own is told about every new size instead.
/// Covers the whole gump but only takes the mouse at those edges, so it has to be added last.
/// </summary>
public sealed class GumpResizer : Control
{
    /// <summary>The server gump layout command that adds one</summary>
    public const string COMMAND = "resizable";

    private const int PARTS = 9;
    private const int EDGE = 8;
    private const int CORNER = 20;
    private const int LINE = 4;
    private const ushort GRIP = 0x837;

    /// <summary>How long a drag outlives its gump, for a server that sends the gump again meanwhile</summary>
    private const uint KEPT_FOR = 2000;

    private static readonly Color _gold = new(200, 155, 85);

    /// <summary>Not kept in the control, because the server may replace the gump while the player is dragging</summary>
    private static Drag? _drag;

    private readonly int _buttonID;
    private readonly ushort _entryID;
    private readonly Action<Point>? _resized;
    private readonly Point _smallest;
    private readonly Point _largest;
    private readonly Point _size;

    private StretchingControls? _controls;
    private Point _shown;
    private bool _isFitted;

    private GumpResizer(int[] values)
    {
        _size = new Point(values[0], values[1]);
        _smallest = new Point(values[2], values[3]);
        _largest = new Point(values[4], values[5]);
        _shown = _size;
        _buttonID = values[6];
        _entryID = (ushort)values[7];

        Width = _size.X;
        Height = _size.Y;
        AcceptMouseInput = true;
        CanMove = false;
        WantUpdateSize = false;
        IsFromServer = true;
    }

    /// <summary>For one of the client's own gumps, which puts its controls in place itself</summary>
    /// <param name="size">The gump's size</param>
    /// <param name="smallest">The smallest size</param>
    /// <param name="largest">The largest size</param>
    /// <param name="resized">Gets each new size while the player drags</param>
    public GumpResizer(Point size, Point smallest, Point largest, Action<Point> resized)
        : this([size.X, size.Y, smallest.X, smallest.Y, largest.X, largest.Y, 0, 0]) => _resized = resized;

    public override ClickPriority Priority => ClickPriority.High;

    /// <summary>The text entry with the size the player let go at, such as "1100x700", or null when there is none</summary>
    public Tuple<ushort, string>? Entry { get; private set; }

    private uint GumpID => (RootParent as Gump)?.ServerSerial ?? 0;

    private bool IsDragged => _drag != null && _drag.GumpID == GumpID;

    /// <summary>Reads "resizable width height minwidth minheight maxwidth maxheight button entry"</summary>
    /// <param name="parts">The command and its values</param>
    /// <returns>The resizer, or null when a value is missing or wrong</returns>
    public static GumpResizer? Create(List<string> parts)
    {
        if (parts.Count < PARTS)
            return null;

        int[] values = new int[PARTS - 1];

        for (int i = 0; i < values.Length; i++)
        {
            if (!int.TryParse(parts[i + 1], out values[i]) || values[i] < 0)
                return null;
        }

        bool isPossible = values[0] > 0 && values[1] > 0 && values[2] <= values[4] && values[3] <= values[5] && values[7] <= ushort.MaxValue;

        return isPossible ? new GumpResizer(values) : null;
    }

    /// <summary>Sets what follows the mouse. Call this once the gump is complete and scaled.</summary>
    /// <param name="controls">The gump's controls that stretch</param>
    public void Follow(StretchingControls controls)
    {
        _controls = controls;
        controls.Measure();

        // The server may have replaced the gump while the player is dragging
        if (IsDragged)
            Show(_drag!.Size);
    }

    /// <summary>The size a drag leads to</summary>
    /// <param name="size">The size it started from</param>
    /// <param name="moved">How far the mouse went</param>
    /// <param name="edges">1 for each direction that is being dragged, otherwise 0</param>
    /// <param name="scale">How much larger than the server's numbers the gump is drawn</param>
    /// <param name="smallest">The smallest size</param>
    /// <param name="largest">The largest size</param>
    /// <returns>The size in the server's numbers</returns>
    internal static Point Resize(Point size, Point moved, Point edges, double scale, Point smallest, Point largest) => new(
        Math.Clamp(size.X + (int)(moved.X * edges.X / scale), smallest.X, largest.X),
        Math.Clamp(size.Y + (int)(moved.Y * edges.Y / scale), smallest.Y, largest.Y)
    );

    /// <summary>The size that fits in the game window</summary>
    /// <param name="size">The size now</param>
    /// <param name="window">The game window's size</param>
    /// <param name="scale">How much larger than the server's numbers the gump is drawn</param>
    /// <param name="smallest">The smallest size</param>
    /// <returns>The same size, or a smaller one</returns>
    internal static Point Fit(Point size, Point window, double scale, Point smallest) => new(
        Math.Max(smallest.X, Math.Min(size.X, (int)(window.X / scale))),
        Math.Max(smallest.Y, Math.Min(size.Y, (int)(window.Y / scale)))
    );

    public override bool Contains(int x, int y) => EdgesAt(x, y) != Point.Zero;

    public override void OnMouseDown(int x, int y, MouseButtonType button)
    {
        if (button != MouseButtonType.Left || RootParent is Gump { IsLocked: true })
            return;

        _drag = new Drag(GumpID, Mouse.Position, _shown, EdgesAt(x, y));
    }

    public override void Update()
    {
        base.Update();

        if (IsDisposed)
            return;

        if (!IsDragged)
        {
            FitOnScreen();
            return;
        }

        Drag drag = _drag!;

        if (Time.Ticks > drag.LastSeen + KEPT_FOR)
        {
            _drag = null;
            return;
        }

        drag.LastSeen = Time.Ticks;

        if (!drag.IsReleased)
        {
            Point moved = Mouse.Position - drag.Start;
            drag.Size = Resize(drag.StartSize, moved, drag.Edges, InternalScale, _smallest, _largest);
            drag.IsReleased = !Mouse.LButtonPressed;
        }

        Show(drag.Size);

        // A gump that waits for its replacement ignores clicks, so the replacement sends the size instead
        if (!drag.IsReleased || RootParent is Gump { IsWaiting: true })
            return;

        _drag = null;
        Send(drag.Size);
    }

    public override bool Draw(UltimaBatcher2D batcher, int x, int y)
    {
        ref readonly SpriteInfo grip = ref Client.Game.UO.Gumps.GetGump(GRIP);

        if (grip.Texture != null)
            batcher.Draw(
                grip.Texture,
                new Vector2(x + Width - grip.UV.Width, y + Height - grip.UV.Height),
                grip.UV,
                ShaderHueTranslator.GetHueVector(0)
            );

        if (IsDragged)
            DrawEdges(batcher, x, y, _drag!.Edges);
        else if (MouseIsOver)
            DrawEdges(batcher, x, y, EdgesAt(Mouse.Position.X - ScreenCoordinateX, Mouse.Position.Y - ScreenCoordinateY));

        return base.Draw(batcher, x, y);
    }

    /// <summary>A size chosen on a larger screen could leave every edge to drag out of reach</summary>
    private void FitOnScreen()
    {
        if (_isFitted)
            return;

        _isFitted = true;
        Send(Fit(_size, new Point(ScaleHelper.LogicalWindowWidth, ScaleHelper.LogicalWindowHeight), InternalScale, _smallest));
    }

    private void Send(Point size)
    {
        Show(size);

        if (size == _size || _resized != null)
            return;

        Entry = new Tuple<ushort, string>(_entryID, $"{size.X}x{size.Y}");
        OnButtonClick(_buttonID);
    }

    private void Show(Point size)
    {
        if (size == _shown || (_controls == null && _resized == null))
            return;

        _shown = size;
        _controls?.Apply(_size - _smallest, size - _smallest, InternalScale);

        if (_resized != null)
        {
            Width = size.X;
            Height = size.Y;
            _resized(size);
        }

        if (Parent is { } gump)
        {
            gump.Width = Width;
            gump.Height = Height;
        }

        UIManager.InvalidateMouseOver();
    }

    private void DrawEdges(UltimaBatcher2D batcher, int x, int y, Point edges)
    {
        if (edges.X != 0)
            DrawBar(batcher, x + Width - LINE, y, LINE, Height);

        if (edges.Y != 0)
            DrawBar(batcher, x, y + Height - LINE, Width, LINE);
    }

    private static void DrawBar(UltimaBatcher2D batcher, int x, int y, int width, int height) => batcher.Draw(
        SolidColorTextureCache.GetTexture(_gold),
        new Rectangle(x, y, width, height),
        ShaderHueTranslator.GetHueVector(0)
    );

    private Point EdgesAt(int x, int y)
    {
        if (x < 0 || y < 0 || x >= Width || y >= Height)
            return Point.Zero;

        if (x >= Width - CORNER && y >= Height - CORNER)
            return new Point(1, 1);

        return new Point(x >= Width - EDGE ? 1 : 0, y >= Height - EDGE ? 1 : 0);
    }

    /// <summary>A size being dragged, or let go and not sent yet</summary>
    private sealed class Drag(uint gumpID, Point start, Point startSize, Point edges)
    {
        public uint GumpID { get; } = gumpID;
        public Point Start { get; } = start;
        public Point StartSize { get; } = startSize;
        public Point Edges { get; } = edges;
        public Point Size { get; set; } = startSize;
        public bool IsReleased { get; set; }
        public uint LastSeen { get; set; } = Time.Ticks;
    }
}
