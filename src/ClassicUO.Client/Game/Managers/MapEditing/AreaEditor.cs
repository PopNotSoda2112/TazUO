#nullable enable
using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;

namespace ClassicUO.Game.Managers.MapEditing;

/// <summary>Why an area tool did nothing</summary>
public enum AreaProblem
{
    None,
    NoArea,
    NothingChosen,
    NothingThere,
    NothingCopied,
    OutsideMap,
    TooHighOrLow,

    /// <summary>Everything it puts there would be hidden</summary>
    OutOfView,
    NoPicture
}

/// <summary>What the area tools need from the map as it is shown</summary>
public interface IAreaMap
{
    /// <summary>A tile of the ground</summary>
    /// <param name="tile">Which</param>
    /// <returns>The tile, or null outside the map</returns>
    LandCell? ReadLand(Point tile);

    /// <summary>The objects in an area</summary>
    /// <param name="area">The area, which may reach outside the map</param>
    /// <returns>A new list, in the order the map files hold them</returns>
    List<MapStatic> ReadObjects(Rectangle area);

    /// <summary>Whether ground is water or blocks the way</summary>
    /// <param name="graphic">The tile</param>
    /// <returns>Whether nothing should be scattered there</returns>
    bool IsBlocked(ushort graphic);

    /// <summary>Whether an object is water, which keeps its level when the ground changes</summary>
    /// <param name="graphic">The object's tile</param>
    /// <returns>Whether to leave it where it is</returns>
    bool IsWater(ushort graphic);

    /// <summary>Asks the server for changes, all or none and as one step to undo</summary>
    /// <param name="objects">Changes to objects</param>
    /// <param name="ground">Changes to the ground</param>
    void Send(List<MapStaticChange> objects, List<MapLandChange> ground);
}

/// <summary>
/// The world editor's tools for areas: keeps the chosen area and the copied piece, and works out what a tool changes. The
/// server makes the changes, so nothing here touches the map.
/// </summary>
/// <param name="map">The map</param>
/// <param name="random">For scattering, and between ground tiles that look alike</param>
public sealed partial class AreaEditor(IAreaMap map, Random random)
{
    /// <summary>The most tiles an area can be wide or high</summary>
    public const int MAX_SIZE = 256;

    private readonly GroundBlender _blender = new(GroundBorders.Default, random);

    // What a move takes away once it is put down, or null for a copy
    private List<MapStatic>? _moving;

    /// <summary>What the player has set</summary>
    public AreaSettings Settings { get; } = new();

    /// <summary>The chosen area, or null</summary>
    public Rectangle? Selection { get; private set; }

    /// <summary>The copied piece, or null</summary>
    public MapTemplate? Copied { get; private set; }

    /// <summary>Whether putting the piece down takes it away from where it was</summary>
    public bool IsMoving => _moving != null;

    /// <summary>Chooses the area between two corners. One that is too large stops short of the second.</summary>
    /// <param name="from">The first corner</param>
    /// <param name="to">The opposite one</param>
    public void Select(Point from, Point to)
    {
        int x = Math.Clamp(to.X, from.X - MAX_SIZE + 1, from.X + MAX_SIZE - 1), y = Math.Clamp(to.Y, from.Y - MAX_SIZE + 1, from.Y + MAX_SIZE - 1);
        int left = Math.Min(from.X, x), top = Math.Min(from.Y, y);

        Selection = new Rectangle(left, top, Math.Abs(from.X - x) + 1, Math.Abs(from.Y - y) + 1);
    }

    /// <summary>Lets go of the area</summary>
    public void ClearSelection() => Selection = null;

    /// <summary>Forgets the area and what is being moved, since both belong to a map. The copied piece stays.</summary>
    public void LeaveMap()
    {
        Selection = null;
        CancelMove();
    }

    /// <summary>The objects in the area that count</summary>
    /// <returns>A new list</returns>
    public List<MapStatic> Objects() => Selection is { } area ? ObjectsIn(area) : [];

    /// <summary>Copies the area</summary>
    /// <returns>What went wrong</returns>
    public AreaProblem Copy()
    {
        if (Selection is not { } area)
            return AreaProblem.NoArea;

        List<MapStatic> objects = Settings.Take.Objects ? ObjectsIn(area) : [];

        if (objects.Count == 0 && !Settings.Take.Ground)
            return AreaProblem.NothingThere;

        _moving = null;
        Copied = Take(area, objects, Settings.Take.Ground);

        return AreaProblem.None;
    }

    /// <summary>Picks up the objects in the area. They stay where they are until they are put down.</summary>
    /// <returns>What went wrong</returns>
    public AreaProblem Move()
    {
        if (Selection is not { } area)
            return AreaProblem.NoArea;

        List<MapStatic> objects = ObjectsIn(area);

        if (objects.Count == 0)
            return AreaProblem.NothingThere;

        Copied = Take(area, objects, false);
        _moving = objects;

        return AreaProblem.None;
    }

    /// <summary>Leaves what was picked up where it is</summary>
    public void CancelMove()
    {
        if (_moving == null)
            return;

        _moving = null;
        Copied = null;
    }

    /// <summary>Takes a saved piece to put down</summary>
    /// <param name="template">A valid piece</param>
    public void Use(MapTemplate template)
    {
        _moving = null;
        Copied = template;
    }

    /// <summary>Where the piece would go</summary>
    /// <param name="at">The tile under the mouse</param>
    /// <returns>The area, which may reach outside the map, or null without a piece</returns>
    public Rectangle? PlaceFor(Point at) => Copied is { } piece
        ? new Rectangle(at.X - piece.Middle.X, at.Y - piece.Middle.Y, piece.Width, piece.Height)
        : null;

    /// <summary>What putting down the piece would place</summary>
    /// <param name="at">The tile under the mouse</param>
    /// <param name="lift">How much higher than usual</param>
    /// <param name="objects">The objects</param>
    /// <param name="ground">The ground</param>
    /// <returns>What stands in the way of it</returns>
    public AreaProblem Preview(Point at, int lift, List<MapStatic> objects, List<MapLandChange> ground)
    {
        if (Copied is not { } piece || PlaceFor(at) is not { } place)
            return AreaProblem.NothingCopied;

        if (map.ReadLand(place.Location) == null || map.ReadLand(new Point(place.Right - 1, place.Bottom - 1)) == null)
            return AreaProblem.OutsideMap;

        PasteHeight mode = Settings.Paste.Height;
        int middle = (mode == PasteHeight.Same ? piece.BaseZ : BaseAt(at)) + lift;
        bool follows = mode == PasteHeight.Follow && piece.Ground == null;

        foreach (TemplateObject item in piece.Objects)
        {
            var tile = new Point(place.X + item.X, place.Y + item.Y);
            int z = follows ? AverageZ(tile) + item.Above + lift : middle + item.Z;

            if (z is < sbyte.MinValue or > sbyte.MaxValue)
                return AreaProblem.TooHighOrLow;

            objects.Add(new MapStatic((ushort)tile.X, (ushort)tile.Y, (sbyte)z, item.Graphic, item.Hue));
        }

        for (int i = 0; i < (piece.Ground?.Length ?? 0); i++)
        {
            int z = middle + piece.GroundZ![i];

            if (z is < sbyte.MinValue or > sbyte.MaxValue)
                return AreaProblem.TooHighOrLow;

            ground.Add(new MapLandChange((ushort)(place.X + i % piece.Width), (ushort)(place.Y + i / piece.Width), new LandCell(piece.Ground![i], (sbyte)z)));
        }

        return AreaProblem.None;
    }

    /// <summary>Puts the piece down. What was moved becomes the new area, and isn't held any more.</summary>
    /// <param name="at">The tile under the mouse</param>
    /// <param name="lift">How much higher than usual</param>
    /// <returns>What went wrong</returns>
    public AreaProblem Put(Point at, int lift)
    {
        var placed = new List<MapStatic>();
        var ground = new List<MapLandChange>();
        AreaProblem problem = Preview(at, lift, placed, ground);

        if (problem != AreaProblem.None)
            return problem;

        Rectangle place = PlaceFor(at)!.Value;
        var changes = new List<MapStaticChange>();

        if (Settings.Paste.ClearsFirst)
        {
            var leaving = new Dictionary<MapStatic, int>();

            // Those are taken away from under it as it is
            foreach (MapStatic item in _moving ?? [])
                leaving[item] = leaving.GetValueOrDefault(item) + 1;

            foreach (MapStatic item in ObjectsIn(place))
            {
                if (leaving.GetValueOrDefault(item) is > 0 and var left)
                    leaving[item] = left - 1;
                else
                    changes.Add(new MapStaticChange(item, null));
            }
        }

        for (int i = 0; i < placed.Count; i++)
        {
            MapStatic? from = _moving?[i];

            if (from != placed[i])
                changes.Add(new MapStaticChange(from, placed[i]));
        }

        ground.RemoveAll(change => map.ReadLand(new Point(change.X, change.Y)) == change.Cell || IsHiddenGround(new Point(change.X, change.Y)));

        if (IsOutOfView(changes))
            return AreaProblem.OutOfView;

        if (_moving != null)
        {
            CancelMove();
            Selection = place;
        }

        return Send(changes, ground);
    }

    /// <summary>Removes the objects in the area</summary>
    /// <returns>What went wrong</returns>
    public AreaProblem Delete()
    {
        if (Selection is not { } area)
            return AreaProblem.NoArea;

        var changes = new List<MapStaticChange>();

        foreach (MapStatic item in ObjectsIn(area))
            changes.Add(new MapStaticChange(item, null));

        return Send(changes, []);
    }

    /// <summary>Fills the area as <see cref="AreaSettings.Fill"/> says</summary>
    /// <returns>What went wrong</returns>
    public AreaProblem Fill()
    {
        if (Selection is not { } area)
            return AreaProblem.NoArea;

        FillSettings fill = Settings.Fill;
        var objects = new List<MapStaticChange>();
        var ground = new List<MapLandChange>();

        switch (fill.Kind)
        {
            case AreaFill.Ground:
                foreach ((Point tile, ushort graphic) in _blender.Paint(Tiles(area), fill.Ground, tile => map.ReadLand(tile)?.Graphic))
                    ChangeGround(tile, graphic, ground);

                break;

            case AreaFill.GroundTile when !fill.Tile.IsEmpty:
                foreach (Point tile in Tiles(area))
                    ChangeGround(tile, fill.Tile.Pick(random), ground);

                break;

            case AreaFill.Object when !fill.Graphic.IsEmpty:
                foreach (Point tile in Tiles(area))
                {
                    if (map.ReadLand(tile) != null)
                        objects.Add(Placed(tile, fill.Z ?? AverageZ(tile), fill.Graphic.Pick(random), fill.Hue));
                }

                break;

            default:
                return AreaProblem.NothingChosen;
        }

        return Send(objects, ground);
    }

    /// <summary>Swaps one tile for another all over the area, as <see cref="AreaSettings.Swap"/> says</summary>
    /// <returns>What went wrong</returns>
    public AreaProblem Swap()
    {
        if (Selection is not { } area)
            return AreaProblem.NoArea;

        SwapSettings swap = Settings.Swap;
        var objects = new List<MapStaticChange>();
        var ground = new List<MapLandChange>();

        if (swap.Ground ? swap.FromGround.IsEmpty || swap.ToGround.IsEmpty : swap.FromObject.IsEmpty || swap.ToObject.IsEmpty)
            return AreaProblem.NothingChosen;

        if (swap.Ground)
        {
            foreach (Point tile in Tiles(area))
            {
                if (map.ReadLand(tile) is { } cell && swap.FromGround.Contains(cell.Graphic))
                    ChangeGround(tile, swap.ToGround.Pick(random), ground);
            }
        }
        else
        {
            foreach (MapStatic item in ObjectsIn(area))
            {
                if (!swap.FromObject.Contains(item.Graphic))
                    continue;

                MapStatic changed = item with { Graphic = swap.ToObject.Pick(random), Hue = swap.Hue ?? item.Hue };

                if (changed != item)
                    objects.Add(new MapStaticChange(item, changed));
            }
        }

        return Send(objects, ground);
    }

    /// <summary>Scatters objects over the area, as <see cref="AreaSettings.Scatter"/> says</summary>
    /// <returns>What went wrong</returns>
    public AreaProblem Scatter()
    {
        if (Selection is not { } area)
            return AreaProblem.NoArea;

        ScatterSettings scatter = Settings.Scatter;

        List<TileChoice> choices = scatter.Graphics.FindAll(choice => !choice.IsEmpty);

        if (choices.Count == 0)
            return AreaProblem.NothingChosen;

        List<Point> tiles = FreeTiles(area, scatter.OnlyFree);
        int wanted = Math.Max(1, (int)MathF.Round(tiles.Count * scatter.Percent / 100f));
        var taken = new HashSet<Point>();
        var changes = new List<MapStaticChange>();

        // Shuffled, so that stopping at the number wanted favours no corner
        for (int i = 0; i < tiles.Count && changes.Count < wanted; i++)
        {
            int other = random.Next(i, tiles.Count);
            (tiles[i], tiles[other]) = (tiles[other], tiles[i]);

            if (IsNear(tiles[i], taken, scatter.Spacing))
                continue;

            taken.Add(tiles[i]);
            changes.Add(Placed(tiles[i], AverageZ(tiles[i]), choices[random.Next(choices.Count)].Pick(random), 0));
        }

        return Send(changes, []);
    }

    private List<Point> FreeTiles(Rectangle area, bool onlyFree)
    {
        var occupied = new HashSet<Point>();
        var tiles = new List<Point>();

        if (onlyFree)
        {
            foreach (MapStatic item in map.ReadObjects(area))
                occupied.Add(new Point(item.X, item.Y));
        }

        foreach (Point tile in Tiles(area))
        {
            if (map.ReadLand(tile) is { } cell && (!onlyFree || !occupied.Contains(tile) && !map.IsBlocked(cell.Graphic)))
                tiles.Add(tile);
        }

        return tiles;
    }

    private static bool IsNear(Point tile, HashSet<Point> taken, int spacing)
    {
        for (int x = -spacing; x <= spacing; x++)
        {
            for (int y = -spacing; y <= spacing; y++)
            {
                if (taken.Contains(new Point(tile.X + x, tile.Y + y)))
                    return true;
            }
        }

        return false;
    }

    private static MapStaticChange Placed(Point tile, int z, ushort graphic, ushort hue) =>
        new(null, new MapStatic((ushort)tile.X, (ushort)tile.Y, (sbyte)Math.Clamp(z, sbyte.MinValue, sbyte.MaxValue), graphic, hue));

    private void ChangeGround(Point tile, ushort graphic, List<MapLandChange> changes)
    {
        if (map.ReadLand(tile) is { } cell && cell.Graphic != graphic && !IsHiddenGround(tile))
            changes.Add(new MapLandChange((ushort)tile.X, (ushort)tile.Y, cell with { Graphic = graphic }));
    }

    private bool IsHiddenGround(Point tile) => Settings.Take.View is { } view && !view.IncludesGround(AverageZ(tile));

    private AreaProblem Send(List<MapStaticChange> objects, List<MapLandChange> ground)
    {
        if (objects.Count == 0 && ground.Count == 0)
            return AreaProblem.NothingThere;

        if (IsOutOfView(objects))
            return AreaProblem.OutOfView;

        map.Send(objects, ground);

        return AreaProblem.None;
    }

    // Whoever sees nothing happen does it again
    private bool IsOutOfView(List<MapStaticChange> objects)
    {
        if (Settings.Take.View is not { } view)
            return false;

        bool places = false;

        foreach (MapStaticChange change in objects)
        {
            if (change.To is not { } placed)
                continue;

            if (view.Includes(placed.Z))
                return false;

            places = true;
        }

        return places;
    }

    private List<MapStatic> ObjectsIn(Rectangle area)
    {
        List<MapStatic> objects = map.ReadObjects(area);
        objects.RemoveAll(item => !Settings.Take.Includes(item.Z));

        return objects;
    }

    private MapTemplate Take(Rectangle area, List<MapStatic> objects, bool withGround)
    {
        var piece = new MapTemplate { Width = area.Width, Height = area.Height };
        piece.BaseZ = BaseAt(area.Location + piece.Middle);

        foreach (MapStatic item in objects)
        {
            int above = item.Z - AverageZ(new Point(item.X, item.Y));
            piece.Objects.Add(new TemplateObject(item.X - area.X, item.Y - area.Y, item.Z - piece.BaseZ, above, item.Graphic, item.Hue));
        }

        if (!withGround)
            return piece;

        piece.Ground = new ushort[area.Width * area.Height];
        piece.GroundZ = new int[piece.Ground.Length];
        int at = 0;

        foreach (Point tile in Tiles(area))
        {
            LandCell cell = map.ReadLand(tile) ?? default;
            piece.Ground[at] = cell.Graphic;
            piece.GroundZ[at++] = cell.Z - piece.BaseZ;
        }

        return piece;
    }

    // What a piece is measured from. The ground may lie several floors below the one that is shown.
    private int BaseAt(Point tile) => Settings.Take.View is { IsOn: true } view ? view.FloorZ : AverageZ(tile);

    // The middle of a tile, as the game has it for whoever stands there
    private int AverageZ(Point tile) => AverageZ(tile, map.ReadLand);

    private static int AverageZ(Point tile, Func<Point, LandCell?> read)
    {
        if (read(tile) is not { } cell)
            return 0;

        int top = cell.Z, right = Z(1, 0), left = Z(0, 1), bottom = Z(1, 1);

        return (Math.Abs(top - bottom) > Math.Abs(left - right) ? left + right : top + bottom) >> 1;

        int Z(int x, int y) => read(new Point(tile.X + x, tile.Y + y))?.Z ?? top;
    }

    // Row by row, as a template keeps its ground
    private static IEnumerable<Point> Tiles(Rectangle area)
    {
        for (int y = area.Top; y < area.Bottom; y++)
        {
            for (int x = area.Left; x < area.Right; x++)
                yield return new Point(x, y);
        }
    }
}
