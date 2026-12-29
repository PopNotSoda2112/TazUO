#nullable enable
using System.Collections.Generic;

namespace ClassicUO.Game.Managers.MapEditing;

/// <summary>At which height a copied piece of the map is put down</summary>
public enum PasteHeight
{
    /// <summary>In one piece, its middle level with the ground there, or with the floor that is shown</summary>
    Level,

    /// <summary>Every object as high above the ground as it was. Ground that is pasted along goes in one piece all the same.</summary>
    Follow,

    /// <summary>At the heights it was copied from</summary>
    Same
}

/// <summary>What the world editor fills an area with</summary>
public enum AreaFill
{
    /// <summary>A kind of ground, blended into what is around it</summary>
    Ground,

    /// <summary>One tile of ground</summary>
    GroundTile,

    /// <summary>One object on every tile</summary>
    Object
}

/// <summary>What the player has set for the area tools. Changed by the window, read by <see cref="AreaEditor"/>.</summary>
public sealed class AreaSettings
{
    /// <summary>Which part of an area counts</summary>
    public TakeSettings Take { get; } = new();

    /// <summary>For putting down a copy</summary>
    public PasteSettings Paste { get; } = new();

    /// <summary>For filling an area</summary>
    public FillSettings Fill { get; } = new();

    /// <summary>For swapping one tile for another</summary>
    public SwapSettings Swap { get; } = new();

    /// <summary>For scattering objects</summary>
    public ScatterSettings Scatter { get; } = new();

    /// <summary>For shaping an area after a picture</summary>
    public HeightMapSettings HeightMap { get; } = new();
}

/// <summary>Which part of an area counts</summary>
public sealed class TakeSettings
{
    /// <summary>Whether objects are copied</summary>
    public bool Objects { get; set; } = true;

    /// <summary>Whether the ground is copied</summary>
    public bool Ground { get; set; }

    /// <summary>Whether only the objects between two heights count, for every tool</summary>
    public bool LimitsHeight { get; set; }

    /// <summary>The lowest that counts</summary>
    public int MinZ { get; set; } = sbyte.MinValue;

    /// <summary>The highest that counts</summary>
    public int MaxZ { get; set; } = sbyte.MaxValue;

    /// <summary>The heights that are shown, since what can't be seen never counts. Null for all.</summary>
    public HeightView? View { get; set; }

    /// <summary>Whether an object at some height counts</summary>
    /// <param name="z">Its height</param>
    /// <returns>Whether the tools work on it</returns>
    public bool Includes(int z) => (!LimitsHeight || z >= MinZ && z <= MaxZ) && (View == null || View.Includes(z));
}

/// <summary>For putting down a copy</summary>
public sealed class PasteSettings
{
    /// <summary>How its height is found</summary>
    public PasteHeight Height { get; set; }

    /// <summary>Whether the objects that are there already are removed</summary>
    public bool ClearsFirst { get; set; }
}

/// <summary>For filling an area</summary>
public sealed class FillSettings
{
    /// <summary>With what</summary>
    public AreaFill Kind { get; set; }

    /// <summary>The kind of ground, by its number in <see cref="GroundBorders.Grounds"/></summary>
    public int Ground { get; set; }

    /// <summary>The tile of ground, or a set of them</summary>
    public TileChoice Tile { get; set; }

    /// <summary>The object, or a set of them</summary>
    public TileChoice Graphic { get; set; }

    /// <summary>The object's colour</summary>
    public ushort Hue { get; set; }

    /// <summary>The object's height, or null to stand on the ground</summary>
    public int? Z { get; set; }
}

/// <summary>For swapping one tile for another</summary>
public sealed class SwapSettings
{
    /// <summary>Whether it swaps ground rather than objects</summary>
    public bool Ground { get; set; }

    /// <summary>The object to look for, or a set of which each counts</summary>
    public TileChoice FromObject { get; set; }

    /// <summary>The object to put there, or a set to mix</summary>
    public TileChoice ToObject { get; set; }

    /// <summary>The tile of ground to look for, or a set of which each counts</summary>
    public TileChoice FromGround { get; set; }

    /// <summary>The tile of ground to put there, or a set to mix</summary>
    public TileChoice ToGround { get; set; }

    /// <summary>The colour the objects get, or null to keep their own</summary>
    public ushort? Hue { get; set; }
}

/// <summary>For scattering objects</summary>
public sealed class ScatterSettings
{
    /// <summary>What to choose from. A set comes up as often as a single object does.</summary>
    public List<TileChoice> Graphics { get; } = [];

    /// <summary>On how many of every hundred tiles</summary>
    public int Percent { get; set; } = 5;

    /// <summary>How many tiles stay free between one and the next</summary>
    public int Spacing { get; set; }

    /// <summary>Whether tiles with an object on them, water and ground that blocks the way are left out</summary>
    public bool OnlyFree { get; set; } = true;
}

/// <summary>For shaping an area after a picture</summary>
public sealed class HeightMapSettings
{
    /// <summary>The widest <see cref="Edge"/></summary>
    public const int MAX_EDGE = 64;

    /// <summary>The picture, or null for none</summary>
    public HeightMap? Picture { get; set; }

    /// <summary>What its file is called</summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>The height for black. It may be above that for white, which turns the picture inside out.</summary>
    public int Black { get; set; }

    /// <summary>The height for white</summary>
    public int White { get; set; } = 40;

    /// <summary>Over how many tiles the area slopes into the land around it</summary>
    public int Edge { get; set; } = 5;

    /// <summary>Whether what stands on the ground goes up and down with it</summary>
    public bool MovesObjects { get; set; } = true;

    /// <summary>Whether <see cref="Bands"/> are painted</summary>
    public bool Paints { get; set; }

    /// <summary>The grounds to paint by height. A tile gets the lowest one that reaches up to it.</summary>
    public GroundBand[] Bands { get; } = [new("sand", 2), new("grass", 25), new("rock", sbyte.MaxValue), new(null, 0)];
}

/// <summary>A kind of ground for all land up to some height</summary>
/// <param name="key">The ground's name in <see cref="GroundBorders"/>, or null for none</param>
/// <param name="top">The height it goes up to</param>
public sealed class GroundBand(string? key, int top)
{
    /// <summary>Its number in <see cref="GroundBorders.Grounds"/>, or null for none</summary>
    public int? Ground { get; set; } = key == null ? null : GroundBorders.Default.NumberOf(key);

    /// <summary>The height it goes up to</summary>
    public int Top { get; set; } = top;
}
