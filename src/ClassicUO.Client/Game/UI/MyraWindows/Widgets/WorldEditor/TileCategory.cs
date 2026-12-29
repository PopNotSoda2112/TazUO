// SPDX-License-Identifier: BSD-2-Clause

#nullable enable
using System;
using System.Collections.Generic;
using ClassicUO.Assets;
using ClassicUO.Configuration;

namespace ClassicUO.Game.UI.MyraWindows.Widgets.WorldEditor;

/// <summary>A kind of tile the world editor's list can be narrowed to, told by the tile data's flags</summary>
/// <param name="Name">What the player sees</param>
/// <param name="Includes">Whether a tile is of this kind</param>
public sealed record TileCategory(string Name, Predicate<StaticTiles> Includes)
{
    /// <summary>Every kind, the first of which holds all tiles</summary>
    /// <returns>A new list, in the language in use</returns>
    public static IReadOnlyList<TileCategory> All() =>
    [
        new(TazLang.Get("worldeditor_kind_all", "Everything"), _ => true),
        new(TazLang.Get("worldeditor_kind_walls", "Walls"), tile => tile.IsWall && !tile.IsDoor),
        new(TazLang.Get("worldeditor_kind_floors", "Floors and tops"), tile => tile.IsSurface && !tile.IsBridge && !tile.IsRoof),
        new(TazLang.Get("worldeditor_kind_stairs", "Stairs"), tile => tile.IsBridge),
        new(TazLang.Get("worldeditor_kind_roofs", "Roofs"), tile => tile.IsRoof),
        new(TazLang.Get("worldeditor_kind_doors", "Doors"), tile => tile.IsDoor),
        new(TazLang.Get("worldeditor_kind_plants", "Trees and leaves"), tile => tile.IsFoliage),
        new(TazLang.Get("worldeditor_kind_lights", "Lights"), tile => tile.IsLight),
        new(TazLang.Get("worldeditor_kind_water", "Water"), tile => tile.IsWet)
    ];
}
