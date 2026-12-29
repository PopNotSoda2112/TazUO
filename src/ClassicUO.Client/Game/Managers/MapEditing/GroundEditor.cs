#nullable enable
using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;

namespace ClassicUO.Game.Managers.MapEditing;

/// <summary>
/// The world editor's tools for the ground: works out what a drag of the brush changes. It reads and sends through
/// <see cref="MapEditor"/>, and remembers what was sent until the server has answered, since a drag builds on itself.
/// </summary>
public sealed class GroundEditor
{
    /// <summary>The most a drag can raise or lower the ground, or make it uneven</summary>
    public const int MAX_AMOUNT = 100;

    private const int SMOOTH_INTERVAL_MS = 120;

    private readonly Func<Point, LandCell?> _readMap;
    private readonly Action<List<MapLandChange>> _send;
    private readonly Random _random;
    private readonly GroundBlender _blender;
    private readonly int _water = GroundBorders.Default.NumberOf("water");
    private readonly Dictionary<Point, LandCell> _sent = [];
    private readonly Dictionary<Point, LandCell?> _read = [];
    private readonly Dictionary<Point, LandCell> _before = [];
    private readonly Dictionary<Point, int> _raised = [];
    private readonly Dictionary<Point, LandCell> _changes = [];

    private MapEditorTool _tool;
    private Point _last;
    private uint _smoothedAt;
    private int _levelZ;

    /// <summary>Makes the tools, with a brush of one tile</summary>
    /// <param name="readMap">Gives a tile of the map as it is shown, or null outside it</param>
    /// <param name="send">Asks the server for changes. The list is a new one each time.</param>
    /// <param name="random">Chooses between tiles that look alike, and heights for uneven ground</param>
    public GroundEditor(Func<Point, LandCell?> readMap, Action<List<MapLandChange>> send, Random random)
    {
        _readMap = readMap;
        _send = send;
        _random = random;
        _blender = new GroundBlender(GroundBorders.Default, random);
    }

    /// <summary>The brush</summary>
    public GroundBrush Brush { get; } = new();

    /// <summary>The kind of ground to paint, by its number in <see cref="GroundBorders.Grounds"/></summary>
    public int Ground { get; set; }

    /// <summary>Whether painting ground also makes the border around it</summary>
    public bool Blends { get; set; } = true;

    /// <summary>The tile or the set for <see cref="MapEditorTool.GroundTile"/></summary>
    public TileChoice Tile { get; set; }

    /// <summary>How much one drag raises or lowers the ground</summary>
    public int Amount { get; set; } = 5;

    /// <summary>Whether raising makes a rounded hill rather than a flat step</summary>
    public bool Rounded { get; set; } = true;

    /// <summary>How far each tile may differ at random when raising, lowering or levelling</summary>
    public int Uneven { get; set; }

    /// <summary>The height to level the ground to, or null for the height where the drag begins</summary>
    public int? Level { get; set; }

    /// <summary>Whether what stands on the ground goes up and down with it</summary>
    public bool MovesObjects { get; set; } = true;

    /// <summary>A drag begins, and does its first work</summary>
    /// <param name="tool">One of the ground tools</param>
    /// <param name="at">The tile under the mouse</param>
    public void Begin(MapEditorTool tool, Point at)
    {
        _tool = tool;
        _last = at;
        _smoothedAt = Time.Ticks;
        _before.Clear();
        _raised.Clear();
        _levelZ = Level ?? Read(at)?.Z ?? 0;
        Dab(at);
        Send();
    }

    /// <summary>The drag goes on. Fills in the tiles the mouse skipped.</summary>
    /// <param name="at">The tile under the mouse</param>
    public void Continue(Point at)
    {
        if (at == _last)
        {
            // Smoothing goes on for as long as the button is held
            if (_tool != MapEditorTool.Smooth || Time.Ticks - _smoothedAt < SMOOTH_INTERVAL_MS)
                return;

            Dab(at);
        }

        Point from = _last;
        int steps = Math.Max(Math.Abs(at.X - from.X), Math.Abs(at.Y - from.Y));

        for (int i = 1; i <= steps; i++)
        {
            Dab(new Point(
                from.X + (int)MathF.Round((at.X - from.X) * i / (float)steps),
                from.Y + (int)MathF.Round((at.Y - from.Y) * i / (float)steps)
            ));
        }

        _smoothedAt = Time.Ticks;
        _last = at;
        Send();
    }

    /// <summary>Goes on from another tile without filling in what lies between, after the mouse was over a window</summary>
    /// <param name="at">The tile under the mouse</param>
    public void Resume(Point at)
    {
        _last = at;
        Dab(at);
        Send();
    }

    /// <summary>The server has answered everything, so the map is right again by itself</summary>
    public void OnAllAnswered() => _sent.Clear();

    // A wide brush asks for the same tile many times before anything is sent, and each time costs a read of its whole block
    private LandCell? Read(Point tile)
    {
        if (_sent.TryGetValue(tile, out LandCell cell))
            return cell;

        if (!_read.TryGetValue(tile, out LandCell? there))
            _read[tile] = there = _readMap(tile);

        return there;
    }

    private LandCell? ReadChanged(Point tile) => _changes.TryGetValue(tile, out LandCell cell) ? cell : Read(tile);

    private void Dab(Point at)
    {
        switch (_tool)
        {
            case MapEditorTool.Ground when Blends:
                foreach ((Point tile, ushort graphic) in _blender.Paint(Covered(at), Ground, tile => ReadChanged(tile)?.Graphic))
                    Change(tile, graphic, null);

                break;

            case MapEditorTool.Ground:
                foreach (Point tile in Covered(at))
                {
                    if (ReadChanged(tile) is { } cell && !_blender.IsPlain(cell.Graphic, Ground))
                        Change(tile, _blender.Plain(Ground), null);
                }

                break;

            case MapEditorTool.GroundTile when !Tile.IsEmpty:
                foreach (Point tile in Covered(at))
                {
                    // Once in a drag, or a set would go on changing under the brush
                    if (Read(tile) is { } cell && _before.TryAdd(tile, cell))
                        Change(tile, Tile.Pick(_random), null);
                }

                break;

            case MapEditorTool.Raise:
            case MapEditorTool.Lower:
                Raise(at, _tool == MapEditorTool.Raise ? 1 : -1);

                break;

            case MapEditorTool.Level:
                foreach (Point tile in Covered(at))
                {
                    if (Read(tile) is { } cell && _before.TryAdd(tile, cell))
                        Change(tile, null, _levelZ + Unevenness());
                }

                break;

            case MapEditorTool.Smooth:
                Smooth(at);

                break;
        }
    }

    // Each tile goes up once in a drag, by the most that any place along the way gives it, so a slow hand makes no higher hill
    private void Raise(Point at, int direction)
    {
        foreach (Point offset in Brush.Cells)
        {
            Point tile = at + offset;

            if (Read(tile) is not { } cell)
                continue;

            _before.TryAdd(tile, cell);
            int amount = Rounded ? (int)MathF.Round(Amount * Brush.Strength(offset)) : Amount;
            bool first = !_raised.TryGetValue(tile, out int already);

            if (first || amount > already)
            {
                int uneven = first ? Unevenness() : 0;
                _raised[tile] = amount;
                Change(tile, null, first ? _before[tile].Z + amount * direction + uneven : ReadChanged(tile)!.Value.Z + (amount - already) * direction);
            }
        }
    }

    // Every tile becomes the average of itself and the eight around it, all as they were before this step. Water stays level.
    private void Smooth(Point at)
    {
        var heights = new Dictionary<Point, int>();

        foreach (Point tile in Covered(at))
        {
            if (ReadChanged(tile) is { } old && _blender.IsPlain(old.Graphic, _water))
                continue;

            int sum = 0, count = 0;

            for (int x = -1; x <= 1; x++)
            {
                for (int y = -1; y <= 1; y++)
                {
                    if (ReadChanged(tile + new Point(x, y)) is not { } cell)
                        continue;

                    sum += cell.Z;
                    count++;
                }
            }

            if (count > 0)
                heights[tile] = (int)MathF.Round(sum / (float)count);
        }

        foreach ((Point tile, int z) in heights)
            Change(tile, null, z);
    }

    private IEnumerable<Point> Covered(Point at)
    {
        foreach (Point offset in Brush.Cells)
            yield return at + offset;
    }

    private int Unevenness() => Uneven == 0 ? 0 : _random.Next(-Uneven, Uneven + 1);

    private void Change(Point tile, ushort? graphic, int? z)
    {
        if (ReadChanged(tile) is not { } cell)
            return;

        var changed = new LandCell(graphic ?? cell.Graphic, (sbyte)Math.Clamp(z ?? cell.Z, sbyte.MinValue, sbyte.MaxValue));

        if (changed != cell)
            _changes[tile] = changed;
    }

    private void Send()
    {
        _read.Clear();

        if (_changes.Count == 0)
            return;

        var changes = new List<MapLandChange>(_changes.Count);

        foreach ((Point tile, LandCell cell) in _changes)
        {
            _sent[tile] = cell;
            changes.Add(new MapLandChange((ushort)tile.X, (ushort)tile.Y, cell));
        }

        _changes.Clear();
        _send(changes);
    }
}
