#nullable enable
using System;
using System.Collections.Generic;

namespace ClassicUO.Game.Managers.MapEditing;

/// <summary>
/// Tiles the player has put together under a name, to be used mixed. Changed only through the <see cref="TileList"/> that
/// keeps it. Tools hold on to the set itself, so that they follow every change to it.
/// </summary>
public sealed class TileSet
{
    /// <summary>The longest a name can be</summary>
    public const int MAX_NAME = 30;

    /// <summary>What the player calls it</summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>The tiles, in the order they were added, each once</summary>
    public List<ushort> Tiles { get; set; } = [];

    /// <summary>Whether a name can be kept: the file it goes in can't hold what JSON has to escape</summary>
    /// <param name="name">What was typed</param>
    /// <returns>Whether a set can have it</returns>
    public static bool IsValidName(string name)
    {
        if (name.Length is 0 or > MAX_NAME)
            return false;

        foreach (char letter in name)
        {
            if (letter is '"' or '\\' || !char.IsLetterOrDigit(letter) && !char.IsPunctuation(letter) && !char.IsSymbol(letter) && letter != ' ')
                return false;
        }

        return true;
    }
}

/// <summary>What a tool puts down: one tile, or each time another one of a set. The default is nothing.</summary>
/// <param name="Graphic">The one tile, or 0</param>
/// <param name="Set">The set, or null for one tile</param>
public readonly record struct TileChoice(ushort Graphic, TileSet? Set)
{
    /// <summary>Whether there is nothing to put down</summary>
    public bool IsEmpty => Set == null ? Graphic == 0 : Set.Tiles.Count == 0;

    /// <summary>The tile that stands for it in a picture, or 0</summary>
    public ushort First => Set == null ? Graphic : Set.Tiles.Count == 0 ? (ushort)0 : Set.Tiles[0];

    /// <summary>One tile</summary>
    /// <param name="graphic">The tile, or 0 for nothing</param>
    public static implicit operator TileChoice(ushort graphic) => new(graphic, null);

    /// <summary>Whether a tile is the one, or in the set</summary>
    /// <param name="graphic">The tile</param>
    /// <returns>Whether it is</returns>
    public bool Contains(ushort graphic) => Set == null ? Graphic == graphic && graphic != 0 : Set.Tiles.Contains(graphic);

    /// <summary>Chooses the next tile to put down</summary>
    /// <param name="random">Chooses from a set</param>
    /// <returns>The tile, or 0 when there is nothing</returns>
    public ushort Pick(Random random) => Set == null || Set.Tiles.Count == 0 ? First : Set.Tiles[random.Next(Set.Tiles.Count)];
}
