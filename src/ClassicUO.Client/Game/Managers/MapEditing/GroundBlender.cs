#nullable enable
using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;

namespace ClassicUO.Game.Managers.MapEditing;

/// <summary>
/// Paints a kind of ground and turns the tiles around it into the border with what was there. The painting is done on the
/// corners where tiles meet: a tile's picture follows from the grounds at its four corners.
/// </summary>
/// <param name="borders">The tiles to paint with</param>
/// <param name="random">Chooses between tiles that look alike</param>
public sealed class GroundBlender(GroundBorders borders, Random random)
{
    // Settling one tile can upset the next. That ends within a few tiles; this makes sure of it.
    private const int MAX_ROUNDS = 8;

    private static readonly Point[] _corners = [new(0, 0), new(1, 0), new(1, 1), new(0, 1)];

    /// <summary>Finds what has to change</summary>
    /// <param name="cells">The tiles to paint</param>
    /// <param name="ground">The ground's number in <see cref="GroundBorders.Grounds"/></param>
    /// <param name="read">Gives a tile's present picture, or null outside the map</param>
    /// <returns>The new pictures, of the tiles that need another one only</returns>
    public Dictionary<Point, ushort> Paint(IEnumerable<Point> cells, int ground, Func<Point, ushort?> read)
    {
        var painted = new Dictionary<Point, int>();

        foreach (Point cell in cells)
        {
            foreach (Point corner in _corners)
                painted[cell + corner] = ground;
        }

        Span<int> at = stackalloc int[4];
        bool settled = false;

        for (int round = 0; round < MAX_ROUNDS && !settled; round++)
        {
            settled = true;

            foreach (Point tile in Touched(painted))
            {
                if (read(tile) is { } graphic && Corners(tile, graphic, painted, at) && Settle(tile, ground, at, painted))
                    settled = false;
            }
        }

        var changes = new Dictionary<Point, ushort>();

        foreach (Point tile in Touched(painted))
        {
            if (read(tile) is not { } graphic || !Corners(tile, graphic, painted, at) || Fits(graphic, at))
                continue;

            IReadOnlyList<ushort> choices = Choices(at, ground);

            if (choices.Count > 0)
                changes[tile] = choices[random.Next(choices.Count)];
        }

        return changes;
    }

    /// <summary>One of a ground's plain tiles</summary>
    /// <param name="ground">The ground's number</param>
    /// <returns>Any of them</returns>
    public ushort Plain(int ground)
    {
        ushort[] tiles = borders.Grounds[ground].Tiles;

        return tiles[random.Next(tiles.Length)];
    }

    /// <summary>Whether a tile is plain ground of a kind already</summary>
    /// <param name="graphic">The tile</param>
    /// <param name="ground">The ground's number</param>
    /// <returns>Whether painting it would only swap one plain tile for another</returns>
    public bool IsPlain(ushort graphic, int ground) => Fits(graphic, [ground, ground, ground, ground]);

    private static HashSet<Point> Touched(Dictionary<Point, int> painted)
    {
        var tiles = new HashSet<Point>();

        foreach (Point vertex in painted.Keys)
        {
            foreach (Point corner in _corners)
                tiles.Add(vertex - corner);
        }

        return tiles;
    }

    // Fails for a tile of an unknown ground at the edge, which then stays as it is
    private bool Corners(Point tile, ushort graphic, Dictionary<Point, int> painted, Span<int> at)
    {
        int[]? known = borders.CornersOf(graphic);

        for (int corner = 0; corner < 4; corner++)
        {
            if (painted.TryGetValue(tile + _corners[corner], out int ground))
                at[corner] = ground;
            else if (known != null)
                at[corner] = known[corner];
            else
                return false;
        }

        return true;
    }

    private bool Fits(ushort graphic, ReadOnlySpan<int> at) => borders.CornersOf(graphic) is { } known && at.SequenceEqual(known);

    // Two grounds can meet in a shape that has no picture, mostly across from each other. Then the brush's takes the whole tile.
    // Not for a single corner of it: growing over that would only move it one tile on, for ever.
    private bool Settle(Point tile, int brush, ReadOnlySpan<int> at, Dictionary<Point, int> painted)
    {
        if (at.Count(brush) < 2 || at.Count(brush) == 4 || borders.TilesFor(at).Count > 0 || Other(at, brush) is not { } other
            || at.Count(other) + at.Count(brush) < 4)
            return false;

        foreach (Point corner in _corners)
            painted[tile + corner] = brush;

        return true;
    }

    // Where three grounds meet there is always one tile that would have to show them all, and there are no such tiles. It gets
    // the picture that is right at the most corners.
    private IReadOnlyList<ushort> Choices(Span<int> at, int brush)
    {
        IReadOnlyList<ushort> tiles = borders.TilesFor(at);

        if (tiles.Count > 0 || Other(at, brush) is not { } other)
            return tiles;

        for (int corner = 0; corner < 4; corner++)
        {
            if (at[corner] != brush)
                at[corner] = other;
        }

        return borders.TilesFor(at);
    }

    // The ground at most of the corners, of those that have a border with the brush's
    private int? Other(ReadOnlySpan<int> at, int brush)
    {
        int? other = null;

        foreach (int ground in at)
        {
            if (ground != brush && borders.Meet(ground, brush) && (other == null || at.Count(ground) > at.Count(other.Value)))
                other = ground;
        }

        return other;
    }
}
