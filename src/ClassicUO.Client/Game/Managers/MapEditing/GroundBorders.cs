#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace ClassicUO.Game.Managers.MapEditing;

/// <summary>
/// Which land tiles are plain ground, and which make the border between two grounds. It was learned from the shard's own maps
/// by tools/GroundBorders. Corners go top, right, bottom, left as seen on screen.
/// </summary>
public sealed class GroundBorders
{
    private const string RESOURCE = "ClassicUO.Game.Managers.MapEditing.GroundBorders.json";

    private static GroundBorders? _default;

    private readonly Dictionary<ushort, int[]> _corners = [];
    private readonly Dictionary<(int first, int second), Dictionary<string, ushort[]>> _borders = [];

    private GroundBorders(GroundBordersFile file)
    {
        var numbers = new Dictionary<string, int>();

        for (int ground = 0; ground < file.Grounds.Count; ground++)
        {
            GroundEntry entry = file.Grounds[ground];
            numbers[entry.Key] = ground;

            foreach (ushort tile in entry.Tiles)
                _corners[tile] = [ground, ground, ground, ground];

            foreach (ushort tile in entry.Also)
                _corners[tile] = [ground, ground, ground, ground];
        }

        foreach (BorderEntry entry in file.Borders)
        {
            (int first, int second) pair = (numbers[entry.First], numbers[entry.Second]);
            _borders[pair] = entry.Place;
            Note(pair, entry.Place);
            Note(pair, entry.Also);
        }

        Grounds = file.Grounds;
    }

    /// <summary>The table that comes with the client</summary>
    public static GroundBorders Default => _default ??= Load();

    /// <summary>Every kind of ground. Its place in this list is its number.</summary>
    public IReadOnlyList<GroundEntry> Grounds { get; }

    /// <summary>Finds a kind of ground</summary>
    /// <param name="key">Its name in the file</param>
    /// <returns>Its number</returns>
    /// <exception cref="ArgumentException">There is none of that name</exception>
    public int NumberOf(string key)
    {
        for (int ground = 0; ground < Grounds.Count; ground++)
        {
            if (Grounds[ground].Key == key)
                return ground;
        }

        throw new ArgumentException($"There is no ground called {key}", nameof(key));
    }

    /// <summary>The grounds at a tile's corners</summary>
    /// <param name="graphic">The tile</param>
    /// <returns>Four numbers, not to be changed, or null for a tile that isn't in the table</returns>
    public int[]? CornersOf(ushort graphic) => _corners.GetValueOrDefault(graphic);

    /// <summary>Whether there are tiles for the border between two grounds</summary>
    /// <param name="a">One ground</param>
    /// <param name="b">The other</param>
    /// <returns>Whether some shapes of it exist, though perhaps not all</returns>
    public bool Meet(int a, int b) => _borders.ContainsKey((Math.Min(a, b), Math.Max(a, b)));

    /// <summary>The tiles that fit four corners</summary>
    /// <param name="corners">The ground at each corner</param>
    /// <returns>Tiles to choose from, or an empty list when none fits</returns>
    public IReadOnlyList<ushort> TilesFor(ReadOnlySpan<int> corners)
    {
        int first = corners[0], second = corners[0];

        foreach (int ground in corners)
        {
            first = Math.Min(first, ground);
            second = Math.Max(second, ground);
        }

        if (first == second)
            return Grounds[first].Tiles;

        if (!_borders.TryGetValue((first, second), out Dictionary<string, ushort[]>? shapes))
            return [];

        Span<char> shape = stackalloc char[4];

        for (int corner = 0; corner < 4; corner++)
        {
            if (corners[corner] != first && corners[corner] != second)
                return [];

            shape[corner] = corners[corner] == first ? '0' : '1';
        }

        return shapes.GetValueOrDefault(shape.ToString()) ?? [];
    }

    private static GroundBorders Load()
    {
        using Stream stream = typeof(GroundBorders).Assembly.GetManifestResourceStream(RESOURCE)
            ?? throw new InvalidOperationException($"{RESOURCE} is missing from the client");

        return new GroundBorders(JsonSerializer.Deserialize(stream, GroundBordersJsonContext.Default.GroundBordersFile)!);
    }

    private void Note((int first, int second) pair, Dictionary<string, ushort[]> shapes)
    {
        foreach ((string shape, ushort[] tiles) in shapes)
        {
            int[] corners = Array.ConvertAll(shape.ToCharArray(), side => side == '0' ? pair.first : pair.second);

            foreach (ushort tile in tiles)
                _corners.TryAdd(tile, corners);
        }
    }
}

/// <summary>A kind of ground</summary>
public sealed class GroundEntry
{
    /// <summary>Its name in the file and in the language keys</summary>
    public string Key { get; set; } = string.Empty;

    /// <summary>The plain tiles to paint it with</summary>
    public ushort[] Tiles { get; set; } = [];

    /// <summary>Other plain tiles of it, which are left as they are</summary>
    public ushort[] Also { get; set; } = [];

    /// <summary>Whether it makes no hills</summary>
    [JsonIgnore]
    public bool LiesFlat => Key is "water" or "lava";
}

/// <summary>The border between two grounds: the tiles for each shape, with a 0 or a 1 at each corner for the first or the second</summary>
public sealed class BorderEntry
{
    /// <summary>The ground with the lower number</summary>
    public string First { get; set; } = string.Empty;

    /// <summary>The other ground</summary>
    public string Second { get; set; } = string.Empty;

    /// <summary>The tiles to paint with</summary>
    public Dictionary<string, ushort[]> Place { get; set; } = [];

    /// <summary>Tiles of the same shape that are only recognised</summary>
    public Dictionary<string, ushort[]> Also { get; set; } = [];
}

/// <summary>What GroundBorders.json holds</summary>
public sealed class GroundBordersFile
{
    /// <summary>Every kind of ground</summary>
    public List<GroundEntry> Grounds { get; set; } = [];

    /// <summary>Every pair of them that has border tiles</summary>
    public List<BorderEntry> Borders { get; set; } = [];
}

[JsonSerializable(typeof(GroundBordersFile))]
internal sealed partial class GroundBordersJsonContext : JsonSerializerContext;
