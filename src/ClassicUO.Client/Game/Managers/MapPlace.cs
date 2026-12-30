#nullable enable
using System;

namespace ClassicUO.Game.Managers;

/// <summary>What a place on the world map is, by the server's numbers</summary>
public enum MapPlaceKind : byte
{
    Town,
    Dungeon,
    Cave,
    Sight,
    Bank,
    Healer,
    Stable,
    Moongate,
    Docks,

    /// <summary>A place the player has only come near, so all that is known is where</summary>
    Unknown = 255
}

/// <summary>The groups of places and marks that the world map's filters switch. Saved in profiles by number.</summary>
[Flags]
public enum MapFilters
{
    None = 0,
    Towns = 1,
    Dungeons = 2,
    Caves = 4,
    Sights = 8,
    Services = 16,
    Travel = 32,
    Unexplored = 64,
    Homes = 128,
    Bodies = 256,
    Quests = 512,
    Treasure = 1024,
    Party = 2048,
    All = Towns | Dungeons | Caves | Sights | Services | Travel | Unexplored | Homes | Bodies | Quests | Treasure | Party
}

/// <summary>One spot of a place</summary>
/// <param name="Map">The map's number</param>
/// <param name="X">The x coordinate</param>
/// <param name="Y">The y coordinate</param>
/// <param name="Land">What players call the land it is in; several lands can share a map</param>
public readonly record struct MapPlaceSpot(byte Map, ushort X, ushort Y, string Land);

/// <summary>A place the player's character has discovered, or a hint of one</summary>
/// <param name="Index">The server's number for it</param>
/// <param name="Kind">What it is</param>
/// <param name="Name">Its name, empty for a hint</param>
/// <param name="Label">What the map shows for it: the name, with a dungeon's difficulty</param>
/// <param name="Spots">Where it is; a dungeon may have several entrances</param>
public sealed record MapPlace(ushort Index, MapPlaceKind Kind, string Name, string Label, MapPlaceSpot[] Spots)
{
    /// <summary>The filter that shows and hides it</summary>
    public MapFilters Filter => FilterOf(Kind);

    /// <summary>The filter that shows and hides a kind of place</summary>
    /// <param name="kind">The kind</param>
    /// <returns>One filter.</returns>
    public static MapFilters FilterOf(MapPlaceKind kind) => kind switch
    {
        MapPlaceKind.Town => MapFilters.Towns,
        MapPlaceKind.Dungeon => MapFilters.Dungeons,
        MapPlaceKind.Cave => MapFilters.Caves,
        MapPlaceKind.Sight => MapFilters.Sights,
        MapPlaceKind.Bank or MapPlaceKind.Healer or MapPlaceKind.Stable => MapFilters.Services,
        MapPlaceKind.Moongate or MapPlaceKind.Docks => MapFilters.Travel,
        _ => MapFilters.Unexplored
    };
}
