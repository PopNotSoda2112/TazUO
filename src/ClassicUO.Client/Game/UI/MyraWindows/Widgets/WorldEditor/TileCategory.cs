#nullable enable
using System;

namespace ClassicUO.Game.UI.MyraWindows.Widgets.WorldEditor;

/// <summary>A kind of tile the world editor's list can be narrowed to, told by the tile data's flags</summary>
/// <param name="Name">What the player sees</param>
/// <param name="Includes">Whether a tile, given by its number, is of this kind</param>
public sealed record TileCategory(string Name, Predicate<ushort> Includes);
