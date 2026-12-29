// SPDX-License-Identifier: BSD-2-Clause

#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json.Serialization;
using ClassicUO.Configuration;

namespace ClassicUO.Game.Managers.MapEditing;

/// <summary>
/// The tiles marked as favourites in the world editor, and those used last. Kept in one file for every character, and
/// saved with each change.
/// </summary>
public sealed class TileFavourites
{
    private readonly string _path;
    private readonly TileFavouritesFile _file;

    /// <summary>Reads the file, if there is one</summary>
    /// <param name="path">Where it is kept</param>
    public TileFavourites(string path)
    {
        _path = path;
        _file = File.Exists(path)
            ? ConfigurationResolver.Load(path, TileFavouritesJsonContext.Default.TileFavouritesFile) ?? new TileFavouritesFile()
            : new TileFavouritesFile();
        Objects = new TileList(_file.Favourites, _file.Recent, Save);
        Ground = new TileList(_file.GroundFavourites, _file.GroundRecent, Save);
    }

    /// <summary>Those for objects</summary>
    public TileList Objects { get; }

    /// <summary>Those for the ground</summary>
    public TileList Ground { get; }

    private void Save() => ConfigurationResolver.Save(_file, _path, TileFavouritesJsonContext.Default.TileFavouritesFile);
}

/// <summary>The favourites and the last used tiles of one kind. Made by <see cref="TileFavourites"/>, which keeps them.</summary>
/// <param name="favourites">The favourites, in the order they were added</param>
/// <param name="recent">The tiles used last, the newest first</param>
/// <param name="save">Called after every change</param>
public sealed class TileList(List<ushort> favourites, List<ushort> recent, Action save)
{
    /// <summary>How many of the tiles used last are remembered</summary>
    public const int MAX_RECENT = 60;

    /// <summary>The favourites, in the order they were added</summary>
    public IReadOnlyList<ushort> Favourites => favourites;

    /// <summary>The tiles used last, the newest first</summary>
    public IReadOnlyList<ushort> Recent => recent;

    /// <summary>Marks a tile as a favourite, or no longer</summary>
    /// <param name="graphic">The tile</param>
    /// <returns>Whether it is one now</returns>
    public bool Toggle(ushort graphic)
    {
        bool added = !favourites.Remove(graphic);

        if (added)
            favourites.Add(graphic);

        save();

        return added;
    }

    /// <summary>Notes that a tile was chosen</summary>
    /// <param name="graphic">The tile</param>
    public void Use(ushort graphic)
    {
        if (recent.Count > 0 && recent[0] == graphic)
            return;

        recent.Remove(graphic);
        recent.Insert(0, graphic);

        if (recent.Count > MAX_RECENT)
            recent.RemoveRange(MAX_RECENT, recent.Count - MAX_RECENT);

        save();
    }
}

/// <summary>What <see cref="TileFavourites"/> keeps on disk</summary>
public sealed class TileFavouritesFile
{
    /// <summary>The favourites, in the order they were added</summary>
    public List<ushort> Favourites { get; set; } = [];

    /// <summary>The tiles used last, the newest first</summary>
    public List<ushort> Recent { get; set; } = [];

    /// <summary>The favourites for the ground</summary>
    public List<ushort> GroundFavourites { get; set; } = [];

    /// <summary>The ground tiles used last</summary>
    public List<ushort> GroundRecent { get; set; } = [];
}

[JsonSerializable(typeof(TileFavouritesFile))]
internal sealed partial class TileFavouritesJsonContext : JsonSerializerContext;
