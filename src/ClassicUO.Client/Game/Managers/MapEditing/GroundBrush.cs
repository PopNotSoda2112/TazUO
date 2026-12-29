#nullable enable
using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;

namespace ClassicUO.Game.Managers.MapEditing;

/// <summary>The shape of the ground tools' brush: which tiles around the mouse it covers</summary>
public sealed class GroundBrush
{
    /// <summary>The widest it can be, in tiles</summary>
    public const int MAX_SIZE = 31;

    private readonly List<Point> _cells = [];
    private readonly HashSet<Point> _outline = [];

    /// <summary>Makes a brush of one tile</summary>
    public GroundBrush() => Set(1, true);

    /// <summary>How many tiles wide it is</summary>
    public int Size { get; private set; }

    /// <summary>Whether it is round rather than square</summary>
    public bool Round { get; private set; }

    /// <summary>The tiles it covers, counted from the one under the mouse</summary>
    public IReadOnlyList<Point> Cells => _cells;

    /// <summary>Gives it another shape</summary>
    /// <param name="size">How many tiles wide</param>
    /// <param name="round">Round rather than square</param>
    public void Set(int size, bool round)
    {
        Size = Math.Clamp(size, 1, MAX_SIZE);
        Round = round;
        _cells.Clear();
        _outline.Clear();

        int start = -(Size - 1) / 2;

        for (int x = start; x < start + Size; x++)
        {
            for (int y = start; y < start + Size; y++)
            {
                if (Covers(x, y))
                    _cells.Add(new Point(x, y));
            }
        }

        foreach (Point cell in _cells)
        {
            if (!Covers(cell.X - 1, cell.Y) || !Covers(cell.X + 1, cell.Y) || !Covers(cell.X, cell.Y - 1) || !Covers(cell.X, cell.Y + 1))
                _outline.Add(cell);
        }
    }

    /// <summary>Whether a tile is on the edge of it</summary>
    /// <param name="cell">The tile, counted from the one under the mouse</param>
    /// <returns>Whether to mark it on the screen</returns>
    public bool IsOutline(Point cell) => _outline.Contains(cell);

    /// <summary>How strongly it works on a tile when it is to make a rounded hill</summary>
    /// <param name="cell">The tile, counted from the one under the mouse</param>
    /// <returns>1 in the middle, falling to almost 0 at the edge</returns>
    public float Strength(Point cell) => (1 + MathF.Cos(MathF.PI * Math.Min(1, Distance(cell.X, cell.Y) / (Size / 2f + 0.5f)))) / 2;

    // With an even size the middle lies between two tiles
    private float Distance(int x, int y)
    {
        float middle = Size % 2 == 0 ? 0.5f : 0;

        return MathF.Sqrt((x - middle) * (x - middle) + (y - middle) * (y - middle));
    }

    private bool Covers(int x, int y)
    {
        int start = -(Size - 1) / 2;

        return x >= start && y >= start && x < start + Size && y < start + Size && (!Round || Distance(x, y) <= Size / 2f);
    }
}
