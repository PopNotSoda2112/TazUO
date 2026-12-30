#nullable enable
using ClassicUO.Assets;
using ClassicUO.Game.Managers;
using Microsoft.Xna.Framework.Graphics;

namespace ClassicUO.Game.UI.Gumps;

/// <summary>The world map's pictures. Every one is a shared texture; don't dispose it.</summary>
internal static class MapPlaceIcons
{
    /// <summary>Their width and height</summary>
    public const int SIZE = 20;

    /// <summary>What goes under <see cref="MarkerFlag"/>, white so it can be drawn in the marker's colour</summary>
    public static Texture2D MarkerDisc => Load("mapplace-disc.png");

    /// <summary>The rim and flag of a marker the player made</summary>
    public static Texture2D MarkerFlag => Load("mapplace-flag.png");

    /// <summary>The switch for names</summary>
    public static Texture2D Names => Load("mapplace-names.png");

    /// <summary>The button that opens the filters</summary>
    public static Texture2D Filters => Load("mapplace-filters.png");

    /// <summary>The player's own markers</summary>
    public static Texture2D Mine => Load("mapplace-mine.png");

    /// <summary>The picture for a kind of place</summary>
    /// <param name="kind">The kind</param>
    /// <returns>A shared texture; don't dispose it.</returns>
    public static Texture2D Get(MapPlaceKind kind) => Load(kind switch
    {
        MapPlaceKind.Town => "mapplace-town.png",
        MapPlaceKind.Dungeon => "mapplace-dungeon.png",
        MapPlaceKind.Cave => "mapplace-cave.png",
        MapPlaceKind.Sight => "mapplace-sight.png",
        MapPlaceKind.Bank => "mapplace-bank.png",
        MapPlaceKind.Healer => "mapplace-healer.png",
        MapPlaceKind.Stable => "mapplace-stable.png",
        MapPlaceKind.Moongate => "mapplace-moongate.png",
        MapPlaceKind.Docks => "mapplace-docks.png",
        _ => "mapplace-unknown.png"
    });

    private static Texture2D Load(string name)
    {
        ExternalImageLoader.Instance.TryGetEmbeddedTexture(name, out Texture2D texture);

        return texture;
    }
}
