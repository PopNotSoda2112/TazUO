#nullable enable
using System.Collections.Generic;
using ClassicUO.IO;

namespace ClassicUO.Game.Managers;

/// <summary>
/// The marks our server keeps on the world map: the character's houses, boats, bodies, quests and treasure, and what the
/// party shows. Changes on the main thread; <see cref="Marks"/> is replaced rather than changed, so the browser map may
/// read it from its own.
/// </summary>
public sealed class MapMarks
{
    private readonly HashSet<(int Map, int X, int Y)> _shownSpots = [];

    /// <summary>Whether this server sends marks</summary>
    public bool IsSupported { get; private set; }

    /// <summary>Goes up with every change</summary>
    public int Version { get; private set; }

    /// <summary>All marks, in the order to draw them</summary>
    public MapMark[] Marks { get; private set; } = [];

    /// <summary>Reads what the server sent, which replaces everything from before</summary>
    /// <param name="p">The message, after its version</param>
    public void Read(ref StackDataReader p)
    {
        List<MapMark> marks = [];

        for (int left = p.ReadUInt16BE(); left > 0 && p.Remaining > 0; left--)
            marks.Add(new MapMark(
                (MapMarkKind)p.ReadUInt8(),
                p.ReadInt32BE(),
                p.ReadBool(),
                p.ReadUInt8(),
                p.ReadUInt16BE(),
                p.ReadUInt16BE(),
                p.ReadUnicodeBE(),
                p.ReadUnicodeBE(),
                p.ReadUnicodeBE(),
                p.ReadUnicodeBE()
            ));

        _shownSpots.Clear();

        for (int left = p.ReadUInt8(); left > 0 && p.Remaining > 0; left--)
            _shownSpots.Add((p.ReadUInt8(), p.ReadUInt16BE(), p.ReadUInt16BE()));

        Marks = [.. marks];
        IsSupported = true;
        Version++;
    }

    /// <summary>Whether the player shows a spot to the party that isn't a mark: a place, or a marker of their own</summary>
    /// <param name="map">The map's number</param>
    /// <param name="x">The x coordinate</param>
    /// <param name="y">The y coordinate</param>
    /// <returns>True when the server says so.</returns>
    public bool IsSpotShown(int map, int x, int y) => _shownSpots.Contains((map, x, y));

    /// <summary>Finds a mark again after a change</summary>
    /// <param name="mark">The mark as it was</param>
    /// <returns>The mark as it is, or null when it is gone.</returns>
    public MapMark? Find(MapMark mark)
    {
        foreach (MapMark current in Marks)
            if (current.IsSameAs(mark))
                return current;

        return null;
    }

    /// <summary>How many marks a filter covers</summary>
    /// <param name="filter">One filter</param>
    /// <returns>The number, on all maps together.</returns>
    public int Count(MapFilters filter)
    {
        int count = 0;

        foreach (MapMark mark in Marks)
            if (mark.Filter == filter)
                count++;

        return count;
    }

    /// <summary>Forgets everything, the server's support included</summary>
    public void Clear()
    {
        _shownSpots.Clear();
        Marks = [];
        IsSupported = false;
        Version++;
    }
}
