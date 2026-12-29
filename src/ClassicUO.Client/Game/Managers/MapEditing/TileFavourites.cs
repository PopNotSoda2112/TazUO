// SPDX-License-Identifier: BSD-2-Clause

#nullable enable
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
    /// <summary>How many of the tiles used last are remembered</summary>
    public const int MAX_RECENT = 60;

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
    }

    /// <summary>The favourites, in the order they were added</summary>
    public IReadOnlyList<ushort> Favourites => _file.Favourites;

    /// <summary>The tiles used last, the newest first</summary>
    public IReadOnlyList<ushort> Recent => _file.Recent;

    /// <summary>Marks a tile as a favourite, or no longer</summary>
    /// <param name="graphic">The tile</param>
    /// <returns>Whether it is one now</returns>
    public bool Toggle(ushort graphic)
    {
        bool added = !_file.Favourites.Remove(graphic);

        if (added)
            _file.Favourites.Add(graphic);

        Save();

        return added;
    }

    /// <summary>Notes that a tile was chosen</summary>
    /// <param name="graphic">The tile</param>
    public void Use(ushort graphic)
    {
        if (_file.Recent.Count > 0 && _file.Recent[0] == graphic)
            return;

        _file.Recent.Remove(graphic);
        _file.Recent.Insert(0, graphic);

        if (_file.Recent.Count > MAX_RECENT)
            _file.Recent.RemoveRange(MAX_RECENT, _file.Recent.Count - MAX_RECENT);

        Save();
    }

    private void Save() => ConfigurationResolver.Save(_file, _path, TileFavouritesJsonContext.Default.TileFavouritesFile);
}

/// <summary>What <see cref="TileFavourites"/> keeps on disk</summary>
public sealed class TileFavouritesFile
{
    /// <summary>The favourites, in the order they were added</summary>
    public List<ushort> Favourites { get; set; } = [];

    /// <summary>The tiles used last, the newest first</summary>
    public List<ushort> Recent { get; set; } = [];
}

[JsonSerializable(typeof(TileFavouritesFile))]
internal sealed partial class TileFavouritesJsonContext : JsonSerializerContext;
