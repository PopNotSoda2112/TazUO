#nullable enable
using System;
using System.Collections.Generic;
using ClassicUO.Configuration;
using ClassicUO.IO;

namespace ClassicUO.Game.Managers;

/// <summary>
/// The places the character has discovered, as our server tells them. Changes on the main thread; <see cref="Places"/> is
/// replaced rather than changed, so the browser map may read it from its own.
/// </summary>
public sealed class MapPlaces
{
    private const int KINDS = 9;
    private const int NO_DIFFICULTY = -100;

    private readonly Dictionary<ushort, MapPlace> _byIndex = new();
    private readonly int[] _totals = new int[KINDS];

    /// <summary>Whether this server has places to discover</summary>
    public bool IsSupported { get; private set; }

    /// <summary>Goes up with every change</summary>
    public int Version { get; private set; }

    /// <summary>All known places, in the order to draw them: towns last, so they end up on top</summary>
    public MapPlace[] Places { get; private set; } = [];

    /// <summary>Reads what the server sent: everything the character knows, or what is new</summary>
    /// <param name="p">The message, after its version</param>
    /// <returns>The places to tell the player about, none of them when the message is everything.</returns>
    public List<MapPlace> Read(ref StackDataReader p)
    {
        bool isEverything = p.ReadBool();

        if (isEverything)
            _byIndex.Clear();

        for (int kind = 0; kind < KINDS; kind++)
            _totals[kind] = p.ReadUInt16BE();

        List<MapPlace> news = [];

        for (int left = p.ReadUInt16BE(); left > 0 && p.Remaining > 0; left--)
        {
            MapPlace place = ReadPlace(ref p, out bool isAnnounced);
            _byIndex[place.Index] = place;

            if (isAnnounced && !isEverything)
                news.Add(place);
        }

        MapPlace[] places = [.. _byIndex.Values];
        Array.Sort(places, static (one, other) =>
            one.Kind != other.Kind ? other.Kind.CompareTo(one.Kind) : one.Index.CompareTo(other.Index));

        Places = places;
        IsSupported = true;
        Version++;

        return news;
    }

    /// <summary>How many known places a filter covers</summary>
    /// <param name="filter">One filter</param>
    /// <returns>The number, on all maps together.</returns>
    public int CountKnown(MapFilters filter)
    {
        int count = 0;

        foreach (MapPlace place in Places)
            if (place.Filter == filter)
                count++;

        return count;
    }

    /// <summary>How many places there are to discover for a filter</summary>
    /// <param name="filter">One filter</param>
    /// <returns>The number, or 0 for hints, whose number is the server's secret.</returns>
    public int CountAll(MapFilters filter)
    {
        int count = 0;

        for (int kind = 0; kind < KINDS; kind++)
            if (MapPlace.FilterOf((MapPlaceKind)kind) == filter)
                count += _totals[kind];

        return count;
    }

    /// <summary>Forgets everything, the server's support included</summary>
    public void Clear()
    {
        _byIndex.Clear();
        Array.Clear(_totals);
        Places = [];
        IsSupported = false;
        Version++;
    }

    private static MapPlace ReadPlace(ref StackDataReader p, out bool isAnnounced)
    {
        ushort index = p.ReadUInt16BE();
        var kind = (MapPlaceKind)p.ReadUInt8();
        int difficulty = p.ReadInt8();
        isAnnounced = p.ReadBool();
        string name = p.ReadASCII(p.ReadUInt8());

        var spots = new MapPlaceSpot[p.ReadUInt8()];

        for (int i = 0; i < spots.Length; i++)
            spots[i] = new MapPlaceSpot(p.ReadUInt8(), p.ReadUInt16BE(), p.ReadUInt16BE(), p.ReadASCII(p.ReadUInt8()));

        string label = kind == MapPlaceKind.Unknown
            ? TazLang.Get("map_place_unknown")
            : difficulty == NO_DIFFICULTY ? name : $"{name} ({DescribeDifficulty(difficulty)})";

        return new MapPlace(index, kind, name, label, spots);
    }

    private static string DescribeDifficulty(int difficulty) => TazLang.Get(difficulty switch
    {
        < 0 => "map_difficulty_easy",
        0 => "map_difficulty_normal",
        1 => "map_difficulty_difficult",
        2 => "map_difficulty_challenging",
        3 => "map_difficulty_hard",
        4 => "map_difficulty_deadly",
        _ => "map_difficulty_epic"
    });
}
