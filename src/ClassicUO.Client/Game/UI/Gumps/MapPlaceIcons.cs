#nullable enable
using ClassicUO.Assets;
using ClassicUO.Game.Managers;
using ClassicUO.Renderer;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace ClassicUO.Game.UI.Gumps;

/// <summary>The world map's pictures. Every one is a shared texture; don't dispose it.</summary>
internal static class MapPlaceIcons
{
    /// <summary>Their width and height</summary>
    public const int SIZE = 20;

    /// <summary>Width and height of <see cref="Ring"/></summary>
    public const int RING_SIZE = 28;

    // Marker files hold these names, so they can't change. The prefix keeps them apart from the icons in a player's folder.
    private const string PIN_PREFIX = "pin-";

    /// <summary>The symbols for the player's markers, by the name that marker files hold. The first is the usual one.</summary>
    public static readonly string[] Pins =
    [
        "", "pin-star", "pin-house", "pin-chest", "pin-pick", "pin-anvil", "pin-tree", "pin-fish", "pin-sword", "pin-skull",
        "pin-heart", "pin-warning"
    ];

    /// <summary>What goes under a symbol, white so it can be drawn in the marker's colour</summary>
    public static Texture2D MarkerDisc => Load("mapplace-disc.png");

    /// <summary>Where the player is heading</summary>
    public static Texture2D Waypoint => Load("mapplace-waypoint.png");

    /// <summary>Goes around the selected icon</summary>
    public static Texture2D Ring => Load("mapplace-ring.png");

    /// <summary>The button that opens the search</summary>
    public static Texture2D Search => Load("mapplace-search.png");

    /// <summary>The button that goes back to the player</summary>
    public static Texture2D Me => Load("mapplace-me.png");

    /// <summary>The switch for names</summary>
    public static Texture2D Names => Load("mapplace-names.png");

    /// <summary>The button that opens the filters</summary>
    public static Texture2D Filters => Load("mapplace-filters.png");

    /// <summary>The player's own markers</summary>
    public static Texture2D Mine => Load("mapplace-mine.png");

    /// <summary>Whether a marker's icon name is one of <see cref="Pins"/>, and not a file of the player's</summary>
    /// <param name="iconName">The name, which may be missing</param>
    /// <returns>True for a symbol, and for no name at all.</returns>
    public static bool IsPin(string? iconName) => string.IsNullOrWhiteSpace(iconName) || iconName.StartsWith(PIN_PREFIX);

    /// <summary>The symbol of a marker, to draw over <see cref="MarkerDisc"/></summary>
    /// <param name="iconName">One of <see cref="Pins"/>; any other name gets the usual symbol</param>
    /// <returns>A shared texture; don't dispose it.</returns>
    public static Texture2D GetPin(string? iconName) =>
        !string.IsNullOrWhiteSpace(iconName) && iconName.StartsWith(PIN_PREFIX) && Load($"mapplace-{iconName}.png") is { } pin
            ? pin
            : Load("mapplace-flag.png");

    /// <summary>The colour of a marker's disc</summary>
    /// <param name="color">The marker's colour, which is transparent for none</param>
    /// <returns>Gold for none.</returns>
    public static Color DiscColor(Color color) => color == Color.Transparent ? Color.Gold : color;

    /// <summary>Draws a marker the player made</summary>
    /// <param name="batcher">What draws it</param>
    /// <param name="marker">The marker</param>
    /// <param name="corner">The top left corner</param>
    public static void DrawMarker(UltimaBatcher2D batcher, WorldMapGump.WMapMarker marker, Vector2 corner)
    {
        if (marker.MarkerIcon is { IsDisposed: false } chosen)
        {
            var offset = new Vector2((SIZE - chosen.Width) >> 1, (SIZE - chosen.Height) >> 1);
            batcher.Draw(chosen, corner + offset, ShaderHueTranslator.GetHueVector(0));

            return;
        }

        batcher.Draw(MarkerDisc, corner, null, DiscColor(marker.Color), 0f, Vector2.One, 0f);
        batcher.Draw(marker.Pin ??= GetPin(marker.MarkerIconName), corner, ShaderHueTranslator.GetHueVector(0));
    }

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

    /// <summary>The picture for a kind of mark</summary>
    /// <param name="kind">The kind</param>
    /// <returns>A shared texture; don't dispose it.</returns>
    public static Texture2D Get(MapMarkKind kind) => Load(kind switch
    {
        MapMarkKind.House => "mapplace-house.png",
        MapMarkKind.Boat => "mapplace-boat.png",
        MapMarkKind.Body => "mapplace-body.png",
        MapMarkKind.Quest => "mapplace-quest.png",
        MapMarkKind.Treasure => "mapplace-treasure.png",
        MapMarkKind.Wreck => "mapplace-wreck.png",
        _ => "mapplace-party.png"
    });

    private static Texture2D Load(string name)
    {
        ExternalImageLoader.Instance.TryGetEmbeddedTexture(name, out Texture2D texture);

        return texture;
    }
}
