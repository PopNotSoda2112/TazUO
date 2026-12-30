#nullable enable
using System;
using ClassicUO.Configuration;
using ClassicUO.Game.Managers;

namespace ClassicUO.Game.UI.Gumps;

/// <summary>A spot on the world map that can be selected, found or headed for</summary>
/// <param name="Name">What the map calls it</param>
/// <param name="Map">The map's number</param>
/// <param name="X">The x coordinate</param>
/// <param name="Y">The y coordinate</param>
internal sealed record MapTarget(string Name, int Map, int X, int Y)
{
    // In the order of the angle, clockwise from east as y grows to the south
    private static readonly string[] _directions =
    [
        "map_direction_east", "map_direction_southeast", "map_direction_south", "map_direction_southwest",
        "map_direction_west", "map_direction_northwest", "map_direction_north", "map_direction_northeast"
    ];

    /// <summary>The land it is in, or empty when that isn't known</summary>
    public string Land { get; private init; } = string.Empty;

    /// <summary>The discovered place, if it is one</summary>
    public MapPlace? Place { get; private init; }

    /// <summary>The player's own marker, if it is one</summary>
    public WorldMapGump.WMapMarker? Marker { get; private init; }

    /// <summary>The server's mark, if it is one</summary>
    public MapMark? Mark { get; private init; }

    /// <summary>One spot of a place</summary>
    /// <param name="place">The place</param>
    /// <param name="spot">The spot</param>
    /// <returns>The target.</returns>
    public static MapTarget Of(MapPlace place, MapPlaceSpot spot) =>
        new(place.Label, spot.Map, spot.X, spot.Y) { Place = place, Land = spot.Land };

    /// <summary>A marker the player made</summary>
    /// <param name="marker">The marker</param>
    /// <returns>The target.</returns>
    public static MapTarget Of(WorldMapGump.WMapMarker marker) =>
        new(marker.Name ?? string.Empty, marker.MapId, marker.X, marker.Y) { Marker = marker };

    /// <summary>Something the server marks</summary>
    /// <param name="mark">The mark</param>
    /// <returns>The target.</returns>
    public static MapTarget Of(MapMark mark) => new(mark.Name, mark.Map, mark.X, mark.Y) { Mark = mark, Land = mark.Land };

    /// <summary>What it is: a kind of place, a marker or a mark</summary>
    /// <returns>A few words, with the land if that is known.</returns>
    public string DescribeKind()
    {
        string kind = Marker != null
            ? TazLang.Get("map_kind_marker")
            : Mark != null
            ? string.Format(TazLang.Get(KeyOf(Mark.Kind)), Mark.From)
            : Place is { Kind: not MapPlaceKind.Unknown } place ? TazLang.Get(KeyOf(place.Kind)) : string.Empty;

        return kind.Length > 0 && Land.Length > 0 ? $"{kind}, {Land}" : kind + Land;
    }

    /// <summary>How far away a spot is, and in which direction</summary>
    /// <param name="offsetX">How far east it is</param>
    /// <param name="offsetY">How far south it is</param>
    /// <returns>A few words.</returns>
    public static string DescribeWay(int offsetX, int offsetY)
    {
        if (MapWaypoint.HasArrived(offsetX, offsetY))
            return TazLang.Get("map_way_here");

        int steps = Math.Max(Math.Abs(offsetX), Math.Abs(offsetY));

        return string.Format(TazLang.Get("map_way"), steps, TazLang.Get(_directions[DirectionOf(offsetX, offsetY)]));
    }

    /// <summary>The nearest of the eight directions</summary>
    /// <param name="offsetX">How far east it is</param>
    /// <param name="offsetY">How far south it is</param>
    /// <returns>0 for east, then clockwise to 7 for northeast.</returns>
    internal static int DirectionOf(int offsetX, int offsetY) =>
        ((int)Math.Round(Math.Atan2(offsetY, offsetX) / (Math.PI / 4)) + _directions.Length) % _directions.Length;

    private static string KeyOf(MapMarkKind kind) => kind switch
    {
        MapMarkKind.House => "map_kind_house",
        MapMarkKind.Boat => "map_kind_boat",
        MapMarkKind.Body => "map_kind_body",
        MapMarkKind.Quest => "map_kind_quest",
        MapMarkKind.Treasure => "map_kind_treasure",
        MapMarkKind.Wreck => "map_kind_wreck",
        _ => "map_kind_party"
    };

    private static string KeyOf(MapPlaceKind kind) => kind switch
    {
        MapPlaceKind.Town => "map_kind_town",
        MapPlaceKind.Dungeon => "map_kind_dungeon",
        MapPlaceKind.Cave => "map_kind_cave",
        MapPlaceKind.Bank => "map_kind_bank",
        MapPlaceKind.Healer => "map_kind_healer",
        MapPlaceKind.Stable => "map_kind_stable",
        MapPlaceKind.Moongate => "map_kind_moongate",
        MapPlaceKind.Docks => "map_kind_docks",
        _ => "map_kind_sight"
    };
}
