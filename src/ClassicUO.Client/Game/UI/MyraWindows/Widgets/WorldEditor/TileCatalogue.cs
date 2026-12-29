#nullable enable
using System;
using System.Collections.Generic;
using ClassicUO.Assets;
using ClassicUO.Configuration;
using ClassicUO.Game.Managers.MapEditing;
using ClassicUO.Game.UI.MyraWindows.Widgets.ArtTexture;
using Myra.Graphics2D.UI;

namespace ClassicUO.Game.UI.MyraWindows.Widgets.WorldEditor;

/// <summary>What a <see cref="TilePicker"/> offers: the tiles for objects, or those for the ground</summary>
public abstract class TileCatalogue
{
    /// <summary>The kinds the list can be narrowed to, the first of which holds every tile</summary>
    public abstract IReadOnlyList<TileCategory> Categories { get; }

    /// <summary>One more than the highest number</summary>
    public abstract int Count { get; }

    /// <summary>Whether there is a picture for a tile</summary>
    /// <param name="graphic">The tile</param>
    /// <returns>Whether to list it</returns>
    public abstract bool HasPicture(ushort graphic);

    /// <summary>A tile's name</summary>
    /// <param name="graphic">The tile</param>
    /// <returns>The name in the tile data, which may be empty</returns>
    public abstract string? NameOf(ushort graphic);

    /// <summary>Makes a tile's picture</summary>
    /// <param name="graphic">The tile</param>
    /// <param name="maxSize">The most it may measure in either direction</param>
    /// <returns>A new widget</returns>
    public abstract Widget Picture(ushort graphic, int maxSize);

    /// <summary>A tile's name and number, for the player</summary>
    /// <param name="graphic">The tile</param>
    /// <returns>For example "wooden chair (0x0B57)"</returns>
    public string Describe(ushort graphic)
    {
        string? name = NameOf(graphic);

        return $"{(string.IsNullOrWhiteSpace(name) ? TazLang.Get("worldeditor_noname", "no name") : name)} (0x{graphic:X4})";
    }

    /// <summary>What a tool puts down, for the player</summary>
    /// <param name="choice">A tile or a set</param>
    /// <returns>The tile's name and number, or the set's name and size</returns>
    public string Describe(TileChoice choice) => choice.Set is { } set
        ? TazLang.GetEx("worldeditor_set_describe", "Set \"{0}\", {1} tiles mixed", [set.Name, set.Tiles.Count.ToString()])
        : Describe(choice.Graphic);
}

/// <summary>The tiles for objects</summary>
public sealed class ObjectTiles : TileCatalogue
{
    private const int ART_OFFSET = 0x4000;

    private readonly StaticTiles[] _tiles = Client.Game.UO.FileManager.TileData.StaticData;

    /// <summary>Reads the names of the kinds in the language in use</summary>
    public ObjectTiles() => Categories =
    [
        new(TazLang.Get("worldeditor_kind_all", "Everything"), _ => true),
        new(TazLang.Get("worldeditor_kind_walls", "Walls"), tile => _tiles[tile].IsWall && !_tiles[tile].IsDoor),
        new(TazLang.Get("worldeditor_kind_floors", "Floors and tops"), tile => _tiles[tile].IsSurface && !_tiles[tile].IsBridge && !_tiles[tile].IsRoof),
        new(TazLang.Get("worldeditor_kind_stairs", "Stairs"), tile => _tiles[tile].IsBridge),
        new(TazLang.Get("worldeditor_kind_roofs", "Roofs"), tile => _tiles[tile].IsRoof),
        new(TazLang.Get("worldeditor_kind_doors", "Doors"), tile => _tiles[tile].IsDoor),
        new(TazLang.Get("worldeditor_kind_plants", "Trees and leaves"), tile => _tiles[tile].IsFoliage),
        new(TazLang.Get("worldeditor_kind_lights", "Lights"), tile => _tiles[tile].IsLight),
        new(TazLang.Get("worldeditor_kind_water", "Water"), tile => _tiles[tile].IsWet)
    ];

    /// <inheritdoc />
    public override IReadOnlyList<TileCategory> Categories { get; }

    /// <inheritdoc />
    public override int Count => Math.Min(_tiles.Length, ushort.MaxValue);

    /// <inheritdoc />
    public override bool HasPicture(ushort graphic) => Client.Game.UO.FileManager.Arts.File.GetValidRefEntry(graphic + ART_OFFSET).Length > 0;

    /// <inheritdoc />
    public override string? NameOf(ushort graphic) => graphic < _tiles.Length ? _tiles[graphic].Name : null;

    /// <inheritdoc />
    public override Widget Picture(ushort graphic, int maxSize) => new MyraArtTexture(graphic, maxSize: maxSize);
}

/// <summary>The tiles for the ground</summary>
public sealed class GroundTiles : TileCatalogue
{
    private readonly LandTiles[] _tiles = Client.Game.UO.FileManager.TileData.LandData;

    /// <summary>Reads the names of the kinds in the language in use</summary>
    public GroundTiles() => Categories =
    [
        new(TazLang.Get("worldeditor_kind_all", "Everything"), _ => true),
        new(TazLang.Get("worldeditor_kind_walkable", "Can be walked on"), tile => !_tiles[tile].IsImpassable && !_tiles[tile].IsWet),
        new(TazLang.Get("worldeditor_kind_blocked", "Blocks the way"), tile => _tiles[tile].IsImpassable && !_tiles[tile].IsWet),
        new(TazLang.Get("worldeditor_kind_water", "Water"), tile => _tiles[tile].IsWet)
    ];

    /// <inheritdoc />
    public override IReadOnlyList<TileCategory> Categories { get; }

    /// <inheritdoc />
    public override int Count => _tiles.Length;

    /// <inheritdoc />
    public override bool HasPicture(ushort graphic) => Client.Game.UO.FileManager.Arts.File.GetValidRefEntry(graphic).Length > 0;

    /// <inheritdoc />
    public override string? NameOf(ushort graphic) => graphic < _tiles.Length ? _tiles[graphic].Name : null;

    /// <inheritdoc />
    public override Widget Picture(ushort graphic, int maxSize) => new MyraLandTexture(graphic, maxSize);
}
