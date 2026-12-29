// SPDX-License-Identifier: BSD-2-Clause

#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;
using ClassicUO.Configuration;

namespace ClassicUO.Game.Managers.MapEditing;

/// <summary>
/// The tiles marked as favourites in the world editor, those used last, and the player's sets. Kept in one file for every
/// character, and saved with each change.
/// </summary>
public sealed class TileFavourites
{
    // ConfigurationResolver takes the usual escapes for lone backslashes, which would spoil a name with an accent
    private static readonly TileFavouritesJsonContext _json = new(new JsonSerializerOptions { Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping });

    private readonly string _path;
    private readonly TileFavouritesFile _file = new();

    /// <summary>Reads the file, if there is one</summary>
    /// <param name="path">Where it is kept</param>
    public TileFavourites(string path)
    {
        _path = path;
        Objects = new TileList(_file.Favourites, _file.Recent, _file.Sets, Save);
        Ground = new TileList(_file.GroundFavourites, _file.GroundRecent, _file.GroundSets, Save);
        Reload();
    }

    /// <summary>Those for objects</summary>
    public TileList Objects { get; }

    /// <summary>Those for the ground</summary>
    public TileList Ground { get; }

    /// <summary>
    /// Takes over what another client has saved since, which the next change here would undo. Sets of the same name stay
    /// the same object, for the tools that hold them.
    /// </summary>
    public void Reload()
    {
        if (!File.Exists(_path) || ConfigurationResolver.Load(_path, _json.TileFavouritesFile) is not { } saved)
            return;

        Objects.Replace(saved.Favourites, saved.Recent, saved.Sets);
        Ground.Replace(saved.GroundFavourites, saved.GroundRecent, saved.GroundSets);
    }

    private void Save() => ConfigurationResolver.Save(_file, _path, _json.TileFavouritesFile);
}

/// <summary>The favourites, the last used tiles and the sets of one kind. Made by <see cref="TileFavourites"/>, which keeps them.</summary>
/// <param name="favourites">The favourites, in the order they were added</param>
/// <param name="recent">The tiles used last, the newest first</param>
/// <param name="sets">The sets, in the order they were made</param>
/// <param name="save">Called after every change</param>
public sealed class TileList(List<ushort> favourites, List<ushort> recent, List<TileSet> sets, Action save)
{
    /// <summary>How many of the tiles used last are remembered</summary>
    public const int MAX_RECENT = 60;

    /// <summary>The favourites, in the order they were added</summary>
    public IReadOnlyList<ushort> Favourites => favourites;

    /// <summary>The tiles used last, the newest first</summary>
    public IReadOnlyList<ushort> Recent => recent;

    /// <summary>The sets, in the order they were made</summary>
    public IReadOnlyList<TileSet> Sets => sets;

    /// <summary>Goes up when a set changes, for the lists that show them</summary>
    public int SetsVersion { get; private set; }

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

    /// <summary>Makes an empty set</summary>
    /// <param name="name">Its name</param>
    /// <returns>The set, or null when the name isn't valid or is in use</returns>
    public TileSet? AddSet(string name)
    {
        if (!IsFree(name, null))
            return null;

        var set = new TileSet { Name = name };
        sets.Add(set);
        SaveSets();

        return set;
    }

    /// <summary>Gives a set another name</summary>
    /// <param name="set">One of <see cref="Sets"/></param>
    /// <param name="name">The name</param>
    /// <returns>False when the name isn't valid or is in use</returns>
    public bool RenameSet(TileSet set, string name)
    {
        if (!IsFree(name, set))
            return false;

        set.Name = name;
        SaveSets();

        return true;
    }

    /// <summary>Removes a set for good. Tools that still hold it have nothing to put down.</summary>
    /// <param name="set">One of <see cref="Sets"/></param>
    public void RemoveSet(TileSet set)
    {
        sets.Remove(set);
        set.Tiles.Clear();
        SaveSets();
    }

    /// <summary>Puts a tile in a set, or takes it out</summary>
    /// <param name="set">One of <see cref="Sets"/></param>
    /// <param name="graphic">The tile</param>
    public void ToggleInSet(TileSet set, ushort graphic)
    {
        if (!set.Tiles.Remove(graphic))
            set.Tiles.Add(graphic);

        SaveSets();
    }

    /// <summary>Whether a set is still kept here</summary>
    /// <param name="set">The set</param>
    /// <returns>False once it was removed</returns>
    public bool HasSet(TileSet set) => sets.Contains(set);

    /// <summary>Takes over everything from another list, without saving</summary>
    /// <param name="newFavourites">The favourites</param>
    /// <param name="newRecent">The tiles used last</param>
    /// <param name="newSets">The sets. One that has a name in use here only gives its tiles.</param>
    internal void Replace(List<ushort> newFavourites, List<ushort> newRecent, List<TileSet> newSets)
    {
        favourites.Clear();
        favourites.AddRange(newFavourites);
        recent.Clear();
        recent.AddRange(newRecent);

        TileSet[] old = [.. sets];
        sets.Clear();

        foreach (TileSet set in newSets)
        {
            TileSet kept = Array.Find(old, other => other.Name.Equals(set.Name, StringComparison.OrdinalIgnoreCase)) ?? set;
            (kept.Name, kept.Tiles) = (set.Name, set.Tiles);
            sets.Add(kept);
        }

        foreach (TileSet set in old)
        {
            if (!sets.Contains(set))
                set.Tiles.Clear();
        }

        SetsVersion++;
    }

    private bool IsFree(string name, TileSet? except) => TileSet.IsValidName(name)
        && !sets.Exists(set => set != except && set.Name.Equals(name, StringComparison.OrdinalIgnoreCase));

    private void SaveSets()
    {
        SetsVersion++;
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

    /// <summary>The sets of objects</summary>
    public List<TileSet> Sets { get; set; } = [];

    /// <summary>The sets of ground tiles</summary>
    public List<TileSet> GroundSets { get; set; } = [];
}

[JsonSerializable(typeof(TileFavouritesFile))]
internal sealed partial class TileFavouritesJsonContext : JsonSerializerContext;
