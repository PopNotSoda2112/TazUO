// Finds out which land tiles make the border between two kinds of ground, for the world editor's ground brush, by looking at
// how the maps already use them. Run it again only when the shard gets new border tiles:
//
//   dotnet run tools/GroundBorders/LearnGroundBorders.cs -- <server map folder> <client folder> \
//       src/ClassicUO.Client/Game/Managers/MapEditing/GroundBorders.json
//
// A tile has a ground at each of its four corners, and shares each corner with three other tiles. Plain tiles have the same
// ground at all four, so the tiles beside them vote on their corners; what that settles votes in the next round. The tile's
// picture then has to agree, except for grounds that look alike, where the maps have the last word.

using System.Text;

string mapFolder = args[0], clientFolder = args[1], output = args[2];

const int LAND_TILES = 0x4000, ROUNDS = 6, MIN_USES = 8, MIN_VOTES = 6, MIN_SHAPES = 8;
const double SURE = 0.6, COMMON = 0.1;

(string Key, string Name, int[] Tiles)[] grounds =
[
    ("grass", "grass", [0x3, 0x4, 0x5, 0x6]),
    ("forest", "forest", [0xC4, 0xC5, 0xC6, 0xC7]),
    ("jungle", "jungle", [0xAC, 0xAD, 0xAE, 0xAF]),
    ("dirt", "dirt", [0x71, 0x72, 0x73, 0x74, 0x75, 0x76, 0x77, 0x78]),
    ("sand", "sand", [0x16, 0x17, 0x18, 0x19]),
    ("snow", "snow", [0x11A, 0x11B, 0x11C, 0x11D]),
    ("rock", "rock", [0x22C, 0x22D, 0x22E, 0x22F]),
    ("cobblestones", "cobblestones", [0x3E9, 0x3EA, 0x3EB, 0x3EC]),
    ("cave", "cave", [0x245, 0x246, 0x247, 0x248, 0x249]),
    ("water", "water", [0xA8, 0xA9, 0xAA, 0xAB]),
    ("lava", "lava", [0x1F4, 0x1F5, 0x1F6, 0x1F7]),
    ("black", "", [0x244])
];

// Sand borders that stand beside black areas in the maps, but don't show black
int[] misleading = [0x1E, 0x1F];

// Sand with ripples of wind, which stands out among the plain sand borders: recognised, but not painted with
int[] rippled = [.. Enumerable.Range(0x1A, 0xF), .. Enumerable.Range(0x44, 8)];

// Width follows from the file; only the height has to be known. Corners go top, right, bottom, left as seen on screen.
int[] mapHeights = [4096, 4096, 1600, 2048, 1448, 4096];
int[] cornerX = [0, 1, 1, 0], cornerY = [0, 0, 1, 1];

var pictures = new Pictures(clientFolder);
var corners = new int[LAND_TILES][];
var plain = new bool[LAND_TILES];
var uses = new long[LAND_TILES];
var maps = new List<(ushort[] Tiles, int Width, int Height)>();

for (int ground = 0; ground < grounds.Length; ground++)
{
    foreach (int tile in grounds[ground].Tiles)
    {
        plain[tile] = true;
        corners[tile] = [ground, ground, ground, ground];
    }
}

for (int file = 0; file < mapHeights.Length; file++)
{
    string path = Path.Combine(mapFolder, $"map{file}.mul");

    if (!File.Exists(path))
        continue;

    byte[] data = File.ReadAllBytes(path);
    int height = mapHeights[file], blocksDown = height / 8, blocksAcross = data.Length / 196 / blocksDown;
    var tiles = new ushort[blocksAcross * 8 * height];

    for (int block = 0; block < blocksAcross * blocksDown; block++)
    {
        for (int cell = 0; cell < 64; cell++)
        {
            int at = block * 196 + 4 + cell * 3;
            ushort tile = (ushort)((data[at] | data[at + 1] << 8) & (LAND_TILES - 1));
            tiles[(block / blocksDown * 8 + (cell & 7)) * height + block % blocksDown * 8 + (cell >> 3)] = tile;
            uses[tile]++;
        }
    }

    maps.Add((tiles, blocksAcross * 8, height));
}

for (int round = 0; round < ROUNDS; round++)
    Vote();

Write();

void Vote()
{
    var votes = new int[LAND_TILES, 4, grounds.Length];

    foreach ((ushort[] tiles, int width, int height) in maps)
    {
        for (int x = 1; x < width - 1; x++)
        {
            for (int y = 1; y < height - 1; y++)
            {
                int tile = tiles[x * height + y];

                if (plain[tile])
                    continue;

                for (int corner = 0; corner < 4; corner++)
                {
                    for (int other = 0; other < 4; other++)
                    {
                        if (other == corner)
                            continue;

                        int beside = tiles[(x + cornerX[corner] - cornerX[other]) * height + y + cornerY[corner] - cornerY[other]];

                        if (corners[beside] is { } known && known[other] >= 0)
                            votes[tile, corner, known[other]]++;
                    }
                }
            }
        }
    }

    for (int tile = 0; tile < LAND_TILES; tile++)
    {
        if (plain[tile] || uses[tile] < MIN_USES)
            continue;

        corners[tile] = new int[4];

        for (int corner = 0; corner < 4; corner++)
        {
            int sum = 0, best = 0;

            for (int ground = 0; ground < grounds.Length; ground++)
            {
                sum += votes[tile, corner, ground];

                if (votes[tile, corner, ground] > votes[tile, corner, best])
                    best = ground;
            }

            corners[tile][corner] = sum >= MIN_VOTES && votes[tile, corner, best] >= SURE * sum ? best : -1;
        }
    }
}

void Write()
{
    double[][] looks = grounds.Select(g => pictures.Average(g.Tiles)).ToArray();
    var also = grounds.Select(_ => new List<int>()).ToArray();
    var borders = new SortedDictionary<(int, int), SortedDictionary<string, List<(int Tile, bool Agrees)>>>();

    for (int tile = 0; tile < LAND_TILES; tile++)
    {
        if (plain[tile] || corners[tile] is not { } at || at.Contains(-1))
            continue;

        int[] kinds = at.Distinct().Order().ToArray();

        if (kinds.Length == 1)
        {
            // Floors stand in the middle of a single ground too, so here the name counts
            if (grounds[kinds[0]].Name.Length > 0 && pictures.NameOf(tile) == grounds[kinds[0]].Name)
                also[kinds[0]].Add(tile);
        }
        else if (kinds.Length == 2 && !kinds.Any(kind => grounds[kind].Key is "water" or "lava" || grounds[kind].Key == "black" && misleading.Contains(tile)) && pictures.Corner(tile, 0) != null)
        {
            string shape = string.Concat(at.Select(kind => kind == kinds[0] ? '0' : '1'));
            bool agrees = Enumerable.Range(0, 4).All(corner =>
            {
                double[] look = pictures.Corner(tile, corner)!;
                int other = at[corner] == kinds[0] ? kinds[1] : kinds[0];

                return Distance(look, looks[at[corner]]) < Distance(look, looks[other]);
            });

            if (!borders.TryGetValue((kinds[0], kinds[1]), out var shapes))
                borders[(kinds[0], kinds[1])] = shapes = [];

            if (!shapes.TryGetValue(shape, out var tiles))
                shapes[shape] = tiles = [];

            tiles.Add((tile, agrees));
        }
    }

    var json = new StringBuilder("{\n  \"Grounds\": [\n");
    json.AppendJoin(",\n", grounds.Select((g, i) => $"    {{ \"Key\": \"{g.Key}\", \"Tiles\": [{string.Join(", ", g.Tiles)}], \"Also\": [{string.Join(", ", also[i])}] }}"));
    json.Append("\n  ],\n  \"Borders\": [\n");
    var pairs = new List<string>();

    foreach (((int first, int second), var shapes) in borders)
    {
        if (shapes.Count < MIN_SHAPES)
            continue;

        var place = new List<string>();
        var read = new List<string>();

        foreach ((string shape, var tiles) in shapes)
        {
            int[] left = tiles.Select(t => t.Tile).Where(tile => rippled.Contains(tile)).ToArray();
            tiles.RemoveAll(t => left.Contains(t.Tile));

            if (tiles.Count == 0)
                continue;

            bool anyAgrees = tiles.Any(t => t.Agrees);
            long most = tiles.Where(t => t.Agrees == anyAgrees).Max(t => uses[t.Tile]);
            int[] good = tiles.Where(t => t.Agrees == anyAgrees && uses[t.Tile] >= COMMON * most).OrderByDescending(t => uses[t.Tile]).Select(t => t.Tile).ToArray();
            int[] rest = tiles.Select(t => t.Tile).Except(good).Concat(left).ToArray();
            place.Add($"\"{shape}\": [{string.Join(", ", good)}]");

            if (rest.Length > 0)
                read.Add($"\"{shape}\": [{string.Join(", ", rest)}]");
        }

        pairs.Add($"    {{\n      \"First\": \"{grounds[first].Key}\", \"Second\": \"{grounds[second].Key}\",\n      \"Place\": {{ {string.Join(", ", place)} }},\n      \"Also\": {{ {string.Join(", ", read)} }}\n    }}");
        Console.WriteLine($"{grounds[first].Key} and {grounds[second].Key}: {shapes.Count} shapes");
    }

    json.AppendJoin(",\n", pairs);
    json.Append("\n  ]\n}\n");
    File.WriteAllText(output, json.ToString());
}

static double Distance(double[] a, double[] b) => Math.Sqrt(a.Zip(b, (x, y) => (x - y) * (x - y)).Sum());

/// <summary>What land tiles look like on a slope, from texmaps.mul</summary>
internal sealed class Pictures(string folder)
{
    private readonly byte[] _tileData = File.ReadAllBytes(Path.Combine(folder, "tiledata.mul"));
    private readonly byte[] _index = File.ReadAllBytes(Path.Combine(folder, "texidx.mul"));
    private readonly byte[] _textures = File.ReadAllBytes(Path.Combine(folder, "texmaps.mul"));

    public string NameOf(int tile) => Encoding.ASCII.GetString(_tileData, Entry(tile) + 10, 20).Split('\0')[0];

    public double[] Average(int[] tiles)
    {
        var sum = new double[3];
        int count = 0;

        foreach (int tile in tiles)
        {
            for (int corner = 0; corner < 4 && Corner(tile, corner) is { } look; corner++, count++)
            {
                for (int i = 0; i < 3; i++)
                    sum[i] += look[i];
            }
        }

        return sum.Select(value => value / Math.Max(1, count)).ToArray();
    }

    /// <summary>The average colour of a quarter of the picture's width and height, or null when there is no picture</summary>
    public double[]? Corner(int tile, int corner)
    {
        int texture = BitConverter.ToUInt16(_tileData, Entry(tile) + 8);
        int start = BitConverter.ToInt32(_index, texture * 12), length = BitConverter.ToInt32(_index, texture * 12 + 4);

        if (texture == 0 || start < 0 || length <= 0)
            return null;

        int size = length >= 0x8000 ? 128 : 64, quarter = size / 4;
        int left = corner is 0 or 3 ? 0 : size - quarter, top = corner is 0 or 1 ? 0 : size - quarter;
        var sum = new double[3];

        for (int y = top; y < top + quarter; y++)
        {
            for (int x = left; x < left + quarter; x++)
            {
                int colour = BitConverter.ToUInt16(_textures, start + (y * size + x) * 2);
                sum[0] += colour >> 10 & 31;
                sum[1] += colour >> 5 & 31;
                sum[2] += colour & 31;
            }
        }

        return sum.Select(value => value / (quarter * quarter)).ToArray();
    }

    // Each 32 tiles have 4 bytes of header; a tile has 8 bytes of flags, 2 of texture and 20 of name
    private static int Entry(int tile) => (tile / 32 + 1) * 4 + tile * 30;
}
