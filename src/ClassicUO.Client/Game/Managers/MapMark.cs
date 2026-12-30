#nullable enable
namespace ClassicUO.Game.Managers;

/// <summary>What the server marks on the world map by itself, by the server's numbers</summary>
public enum MapMarkKind : byte
{
    House,
    Boat,
    Body,
    Quest,
    Treasure,
    Wreck,

    /// <summary>Something that a member of the party is showing</summary>
    Party
}

/// <summary>A mark that the server puts on the world map, and takes away when its cause is gone</summary>
/// <param name="Kind">What it is</param>
/// <param name="Id">The server's number for it, which it keeps when it moves; unique with <paramref name="From"/></param>
/// <param name="IsShown">Whether the player shows it to the party</param>
/// <param name="Map">The map's number</param>
/// <param name="X">The x coordinate</param>
/// <param name="Y">The y coordinate</param>
/// <param name="Name">Its name, which a player may have written</param>
/// <param name="Note">What to do there, or empty; lines are separated by a line feed</param>
/// <param name="Land">What players call the land it is in, or empty</param>
/// <param name="From">Who shows it, for <see cref="MapMarkKind.Party"/></param>
public sealed record MapMark(
    MapMarkKind Kind,
    int Id,
    bool IsShown,
    int Map,
    int X,
    int Y,
    string Name,
    string Note,
    string Land,
    string From
)
{
    /// <summary>The filter that shows and hides it</summary>
    public MapFilters Filter => Kind switch
    {
        MapMarkKind.House or MapMarkKind.Boat => MapFilters.Homes,
        MapMarkKind.Body => MapFilters.Bodies,
        MapMarkKind.Quest => MapFilters.Quests,
        MapMarkKind.Treasure or MapMarkKind.Wreck => MapFilters.Treasure,
        _ => MapFilters.Party
    };

    /// <summary>Whether another mark is this one, perhaps moved or changed</summary>
    /// <param name="other">The other</param>
    /// <returns>True for the same thing, shown by the same player.</returns>
    public bool IsSameAs(MapMark other) => Id == other.Id && From == other.From && Kind == other.Kind;
}
