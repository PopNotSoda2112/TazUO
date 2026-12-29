#nullable enable
using System.Collections.Generic;
using System.Text.Json.Serialization;
using Microsoft.Xna.Framework;

namespace ClassicUO.Game.Managers.MapEditing;

/// <summary>An object of a <see cref="MapTemplate"/></summary>
/// <param name="X">Its place in the piece, from 0</param>
/// <param name="Y">Its place in the piece, from 0</param>
/// <param name="Z">Its height above the ground at the piece's middle</param>
/// <param name="Above">Its height above the ground it stood on</param>
/// <param name="Graphic">Its tile</param>
/// <param name="Hue">Its colour</param>
public readonly record struct TemplateObject(int X, int Y, int Z, int Above, ushort Graphic, ushort Hue);

/// <summary>A copied piece of the map, to be put down elsewhere or kept on disk</summary>
public sealed class MapTemplate
{
    /// <summary>How many tiles wide it is</summary>
    public int Width { get; set; }

    /// <summary>How many tiles high it is</summary>
    public int Height { get; set; }

    /// <summary>How high the ground at its middle was</summary>
    public int BaseZ { get; set; }

    /// <summary>The objects, in the order they are drawn in</summary>
    public List<TemplateObject> Objects { get; set; } = [];

    /// <summary>The tiles of its ground, one row after another, or null without ground</summary>
    public ushort[]? Ground { get; set; }

    /// <summary>The heights of its ground above that at its middle, or null without ground</summary>
    public int[]? GroundZ { get; set; }

    /// <summary>The tile that goes where the mouse is</summary>
    [JsonIgnore]
    public Point Middle => new(Width / 2, Height / 2);

    /// <summary>Whether it can be used. A file may have been changed by hand.</summary>
    /// <returns>Whether everything fits together</returns>
    public bool IsValid()
    {
        if (Width < 1 || Height < 1 || Width > AreaEditor.MAX_SIZE || Height > AreaEditor.MAX_SIZE || Objects == null)
            return false;

        if (Ground?.Length != GroundZ?.Length || Ground != null && Ground.Length != Width * Height || Ground == null && Objects.Count == 0)
            return false;

        foreach (TemplateObject item in Objects)
        {
            if (item.X < 0 || item.Y < 0 || item.X >= Width || item.Y >= Height)
                return false;
        }

        return true;
    }
}

[JsonSerializable(typeof(MapTemplate))]
internal sealed partial class MapTemplateJsonContext : JsonSerializerContext;
