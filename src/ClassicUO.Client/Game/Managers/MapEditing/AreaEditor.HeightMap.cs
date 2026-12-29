#nullable enable
using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;

namespace ClassicUO.Game.Managers.MapEditing;

// Shapes an area after a picture, and makes a picture of an area
public sealed partial class AreaEditor
{
    /// <summary>Gives the area the heights of a picture, as <see cref="AreaSettings.HeightMap"/> says</summary>
    /// <returns>What went wrong</returns>
    public AreaProblem ApplyHeightMap()
    {
        if (Selection is not { } area)
            return AreaProblem.NoArea;

        HeightMapSettings settings = Settings.HeightMap;

        if (settings.Picture is not { } picture)
            return AreaProblem.NoPicture;

        List<GroundBand> bands = settings.Paints ? [.. settings.Bands] : [];
        bands.RemoveAll(band => band.Ground == null);
        bands.Sort((one, other) => one.Top.CompareTo(other.Top));
        var painted = new List<Point>[bands.Count];

        for (int i = 0; i < painted.Length; i++)
            painted[i] = [];

        Dictionary<Point, LandCell> shaped = Shape(area, picture, bands, painted);

        for (int i = 0; i < painted.Length; i++)
        {
            foreach ((Point tile, ushort graphic) in _blender.Paint(painted[i], bands[i].Ground!.Value, tile => Shaped(shaped, tile)?.Graphic))
                shaped[tile] = Shaped(shaped, tile)!.Value with { Graphic = graphic };
        }

        var ground = new List<MapLandChange>();

        foreach (Point tile in new List<Point>(shaped.Keys))
        {
            if (shaped[tile] == map.ReadLand(tile))
                shaped.Remove(tile);
            else if (IsHiddenGround(tile))
                shaped.Remove(tile);
            else
                ground.Add(new MapLandChange((ushort)tile.X, (ushort)tile.Y, shaped[tile]));
        }

        var objects = new List<MapStaticChange>();

        if (ground.Count == 0)
            return AreaProblem.NothingThere;

        if (settings.MovesObjects && !MoveAlong(area, shaped, objects))
            return AreaProblem.TooHighOrLow;

        // Objects may follow their ground out of the heights that are shown, as they do with the tools for the ground
        map.Send(objects, ground);

        return AreaProblem.None;
    }

    /// <summary>Reads the heights in the area, dark for the lowest and light for the highest</summary>
    /// <param name="light">The lightness from 0 to 255, one row after another</param>
    /// <param name="low">The lowest height</param>
    /// <param name="high">The highest</param>
    /// <returns>What went wrong</returns>
    public AreaProblem ReadHeights(out float[] light, out int low, out int high)
    {
        light = [];
        low = high = 0;

        if (Selection is not { } area)
            return AreaProblem.NoArea;

        light = new float[area.Width * area.Height];
        (low, high) = (sbyte.MaxValue, sbyte.MinValue);
        int at = 0;

        foreach (Point tile in Tiles(area))
        {
            int z = map.ReadLand(tile)?.Z ?? 0;
            light[at++] = z;
            (low, high) = (Math.Min(low, z), Math.Max(high, z));
        }

        for (int i = 0; i < light.Length; i++)
            light[i] = high == low ? 0 : (light[i] - low) * byte.MaxValue / (high - low);

        return AreaProblem.None;
    }

    // Also sorts the tiles by the band they fall in. That goes by the picture's height and not the slope's, which would put a
    // ring of the lowest ground around every hill.
    private Dictionary<Point, LandCell> Shape(Rectangle area, HeightMap picture, List<GroundBand> bands, List<Point>[] painted)
    {
        HeightMapSettings settings = Settings.HeightMap;
        var shaped = new Dictionary<Point, LandCell>(area.Width * area.Height);
        float[] light = picture.Fit(area.Width, area.Height);
        int at = 0;

        foreach (Point tile in Tiles(area))
        {
            float wanted = settings.Black + light[at++] / byte.MaxValue * (settings.White - settings.Black);

            if (map.ReadLand(tile) is not { } cell)
                continue;

            int band = bands.FindIndex(one => MathF.Round(wanted) <= one.Top);

            if (band >= 0)
            {
                painted[band].Add(tile);

                if (GroundBorders.Default.Grounds[bands[band].Ground!.Value].LiesFlat)
                    wanted = bands[band].Top;
            }

            // The outermost tiles stay close to the land outside, for a slope instead of a cliff around the area
            int inside = 1 + Math.Min(Math.Min(tile.X - area.Left, area.Right - 1 - tile.X), Math.Min(tile.Y - area.Top, area.Bottom - 1 - tile.Y));
            float share = inside / (settings.Edge + 1f);

            if (share < 1 && HeightAround(area, tile) is { } around)
                wanted = around + (wanted - around) * share;

            int z = (int)MathF.Round(wanted);

            shaped[tile] = cell with { Z = (sbyte)Math.Clamp(z, sbyte.MinValue, sbyte.MaxValue) };
        }

        return shaped;
    }

    // The height of the land just outside the area, straight out from the tile on each side; the nearest side counts most.
    // Blending with the area's own land instead would make the slope steeper each time the same area is shaped.
    private float? HeightAround(Rectangle area, Point tile)
    {
        float sum = 0, weights = 0;
        Add(new Point(area.Left - 1, tile.Y), tile.X - area.Left + 1);
        Add(new Point(area.Right, tile.Y), area.Right - tile.X);
        Add(new Point(tile.X, area.Top - 1), tile.Y - area.Top + 1);
        Add(new Point(tile.X, area.Bottom), area.Bottom - tile.Y);

        return weights > 0 ? sum / weights : null;

        void Add(Point outside, int distance)
        {
            if (map.ReadLand(outside) is not { } cell)
                return;

            float weight = 1f / (distance * distance);
            sum += cell.Z * weight;
            weights += weight;
        }
    }

    // What stands on a tile follows its middle, which also hangs on the tiles below it on screen. So the row before the area
    // moves too. Water keeps its level.
    private bool MoveAlong(Rectangle area, Dictionary<Point, LandCell> shaped, List<MapStaticChange> changes)
    {
        foreach (MapStatic item in ObjectsIn(new Rectangle(area.X - 1, area.Y - 1, area.Width + 1, area.Height + 1)))
        {
            var tile = new Point(item.X, item.Y);
            int z = item.Z + AverageZ(tile, at => Shaped(shaped, at)) - AverageZ(tile);

            if (z == item.Z || map.IsWater(item.Graphic))
                continue;

            if (z is < sbyte.MinValue or > sbyte.MaxValue)
                return false;

            changes.Add(new MapStaticChange(item, item with { Z = (sbyte)z }));
        }

        return true;
    }

    private LandCell? Shaped(Dictionary<Point, LandCell> shaped, Point tile) => shaped.TryGetValue(tile, out LandCell cell) ? cell : map.ReadLand(tile);
}
