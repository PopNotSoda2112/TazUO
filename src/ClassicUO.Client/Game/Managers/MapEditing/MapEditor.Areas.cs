#nullable enable
using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using ClassicUO.Assets;
using ClassicUO.Configuration;
using ClassicUO.Input;
using ClassicUO.IO;
using ClassicUO.Network;
using Microsoft.Xna.Framework;

namespace ClassicUO.Game.Managers.MapEditing;

// The tools for areas: choosing one with the mouse, and putting down a copied piece
public sealed partial class MapEditor : IAreaMap
{
    // Far below the server's limit for one request, whatever the kinds of changes in it
    private const int AREA_PART = 1000;

    private readonly AreaPreview _areaPreview;

    // The corner an area is drawn from, until the opposite one is chosen
    private Point? _corner;
    private bool _cornerWaits;
    private Rectangle? _outline;
    private (Point At, int Lift, PasteHeight Height, MapTemplate? Piece, int Answers, int ViewVersion) _previewed;
    private int _answers;

    /// <summary>The chosen area, the copied piece, and the work of the tools for areas</summary>
    public AreaEditor Area { get; }

    /// <summary>Whether the first corner of an area is chosen and the next click chooses the other</summary>
    public bool WaitsForCorner => _cornerWaits;

    /// <summary>Raised when Alt+click takes over a tile: an object, or a tile of ground (true), whichever the tool works on</summary>
    public event Action<ushort, bool>? AreaTilePicked;

    private bool PicksObject => Layer == MapEditorLayer.Areas && Keyboard.Alt && Tool switch
    {
        MapEditorTool.Fill => Area.Settings.Fill.Kind == AreaFill.Object,
        MapEditorTool.Swap => !Area.Settings.Swap.Ground,
        MapEditorTool.Scatter => true,
        _ => false
    };

    /// <summary>Does what a button of the area tools says, and tells the player when it can't</summary>
    /// <param name="work">One of <see cref="AreaEditor"/>'s tools</param>
    /// <returns>Whether it was done</returns>
    public bool Do(Func<AreaProblem> work)
    {
        _group++;

        if (_cornerWaits)
        {
            Say(TazLang.Get("worldeditor_problem_corner", "Click the opposite corner first."));

            return false;
        }

        // The map here is still as it was before the last change, and working from that would bring some of it back
        if (_unanswered > 0)
        {
            Say(TazLang.Get("worldeditor_problem_busy", "The last change isn't finished yet. Try again in a moment."));

            return false;
        }

        AreaProblem problem = work();
        Say(Describe(problem));

        return problem == AreaProblem.None;
    }

    /// <summary>Copies the chosen area and takes it to the mouse</summary>
    public void CopyArea()
    {
        if (Do(Area.Copy))
            SetTool(MapEditorTool.Paste);
    }

    /// <summary>Picks up the objects in the chosen area</summary>
    public void MoveArea()
    {
        if (Do(Area.Move))
            SetTool(MapEditorTool.Paste);
    }

    /// <summary>Takes a saved piece to the mouse</summary>
    /// <param name="template">A valid piece</param>
    public void UseTemplate(MapTemplate template)
    {
        Area.Use(template);
        SetTool(MapEditorTool.Paste);
    }

    /// <summary>Shows a line in the window, until the server says something</summary>
    /// <param name="message">The line</param>
    public void Say(string message)
    {
        Message = message;
        Changed?.Invoke();
    }

    /// <summary>Whether an object is among those the tool in use works on, so that it should stand out. Called for every one drawn.</summary>
    /// <param name="x">Its X</param>
    /// <param name="y">Its Y</param>
    /// <param name="z">Its height</param>
    /// <param name="graphic">Its tile in the map files</param>
    /// <returns>Whether to mark it</returns>
    public bool MarksInArea(int x, int y, int z, ushort graphic)
    {
        if (Layer != MapEditorLayer.Areas || !IsOpen)
            return false;

        // Upstairs the ground that shows the edge may be hidden
        if (ActiveView != null && IsOnOutline(x, y))
            return true;

        if (Area.Selection is not { } area || !area.Contains(x, y))
            return false;

        SwapSettings swap = Area.Settings.Swap;

        return Area.Settings.Take.Includes(z)
            && (Tool is MapEditorTool.Select or MapEditorTool.Templates || Tool == MapEditorTool.Swap && !swap.Ground && swap.FromObject.Contains(graphic));
    }

    LandCell? IAreaMap.ReadLand(Point tile) => ReadLand(tile.X, tile.Y);

    bool IAreaMap.IsBlocked(ushort graphic)
    {
        LandTiles[] tiles = Client.Game.UO.FileManager.TileData.LandData;

        // Up to 2 isn't drawn: the black outside of dungeons
        return graphic <= 2 || graphic >= tiles.Length || tiles[graphic].IsImpassable || tiles[graphic].IsWet;
    }

    bool IAreaMap.IsWater(ushort graphic)
    {
        StaticTiles[] tiles = Client.Game.UO.FileManager.TileData.StaticData;

        return graphic < tiles.Length && tiles[graphic].IsWet;
    }

    List<MapStatic> IAreaMap.ReadObjects(Rectangle area)
    {
        var found = new List<MapStatic>();
        MapLoader maps = Client.Game.UO.FileManager.Maps;

        if (_world.Map == null)
            return found;

        int map = _world.Map.Index;
        int right = Math.Min(area.Right, maps.MapsDefaultSize[map, 0]), bottom = Math.Min(area.Bottom, maps.MapsDefaultSize[map, 1]);

        for (int blockX = Math.Max(area.Left, 0) >> 3; blockX << 3 < right; blockX++)
        {
            for (int blockY = Math.Max(area.Top, 0) >> 3; blockY << 3 < bottom; blockY++)
                ReadBlock(ref maps.GetIndex(map, blockX, blockY), blockX << 3, blockY << 3, area, found);
        }

        return found;
    }

    private static void ReadBlock(ref IndexMap block, int startX, int startY, Rectangle area, List<MapStatic> found)
    {
        if (!block.IsValid())
            return;

        for (int i = 0; i < block.StaticCount; i++)
        {
            StaticsBlock entry = block.StaticFile.ReadAt<StaticsBlock>((long)block.StaticAddress + i * MapBlockOverrides.STATIC_LENGTH);
            int x = startX + (entry.X & 7), y = startY + (entry.Y & 7);

            if (area.Contains(x, y))
                found.Add(new MapStatic((ushort)x, (ushort)y, entry.Z, entry.Color, entry.Hue));
        }
    }

    void IAreaMap.Send(List<MapStaticChange> objects, List<MapLandChange> ground)
    {
        if (_world.Map == null)
            return;

        _unanswered++;
        int objectsSent = 0, groundSent = 0;

        while (objectsSent < objects.Count || groundSent < ground.Count)
        {
            ReadOnlySpan<MapStaticChange> someObjects = Part(objects, objectsSent, AREA_PART);
            ReadOnlySpan<MapLandChange> someGround = Part(ground, groundSent, AREA_PART - someObjects.Length);
            objectsSent += someObjects.Length;
            groundSent += someGround.Length;

            bool isLast = objectsSent == objects.Count && groundSent == ground.Count;
            AsyncNetClient.Socket.Send_MapAreaEdit((byte)_world.Map.Index, _group, isLast, someObjects, someGround);
        }
    }

    private static ReadOnlySpan<T> Part<T>(List<T> all, int start, int most) =>
        CollectionsMarshal.AsSpan(all).Slice(start, Math.Min(most, all.Count - start));

    private static string Describe(AreaProblem problem) => problem switch
    {
        AreaProblem.NoArea => TazLang.Get("worldeditor_problem_noarea", "Drag a box around part of the map first."),
        AreaProblem.NothingChosen => TazLang.Get("worldeditor_problem_nothingchosen", "Choose the tiles first."),
        AreaProblem.NothingThere => TazLang.Get("worldeditor_problem_nothingthere", "There is nothing here to change."),
        AreaProblem.NothingCopied => TazLang.Get("worldeditor_problem_nothingcopied", "Copy an area or choose a template first."),
        AreaProblem.OutsideMap => TazLang.Get("worldeditor_problem_outside", "Part of it would be outside the map."),
        AreaProblem.TooHighOrLow => TazLang.Get("worldeditor_problem_height", "Part of it would be too high or too low for the map."),
        AreaProblem.OutOfView => TazLang.Get("worldeditor_problem_outofview", "That would be outside the heights that are shown."),
        AreaProblem.NoPicture => TazLang.Get("worldeditor_problem_nopicture"),
        _ => string.Empty
    };

    private void BeginAreaStroke(bool copies)
    {
        if (copies)
        {
            if (PicksObject && Hovered is { } item)
                AreaTilePicked?.Invoke(item.Graphic, false);
            else if (!PicksObject && HoveredGround is { } ground)
                AreaTilePicked?.Invoke(ground.Cell.Graphic, true);

            return;
        }

        if (GroundUnderMouse() is not { } at)
            return;

        if (Tool == MapEditorTool.Paste)
        {
            bool moved = Area.IsMoving;

            if (Do(() => Area.Put(at, Lift)) && moved)
                SetTool(MapEditorTool.Select);

            return;
        }

        _strokeActs = true;
        at = OntoMap(at);

        if (_cornerWaits)
        {
            _cornerWaits = false;
            SelectTo(at);
        }
        else
        {
            _corner = at;
            SelectTo(at);
        }
    }

    // A click that didn't move leaves the other corner for the next click, so that one can walk in between
    private void EndAreaStroke(bool chosenBefore)
    {
        if (!_strokeActs || _corner is not { } corner)
            return;

        _cornerWaits = !chosenBefore && Area.Selection is { Width: 1, Height: 1 } only && only.Location == corner;

        if (!_cornerWaits)
            _corner = null;

        Changed?.Invoke();
    }

    private void SelectTo(Point at)
    {
        if (_corner is not { } corner)
            return;

        Rectangle? before = Area.Selection;
        Area.Select(corner, OntoMap(at));

        if (Area.Selection != before)
            Changed?.Invoke();
    }

    // Beyond the edge the mouse still finds tiles, which the map doesn't have
    private Point OntoMap(Point at)
    {
        if (_world.Map == null)
            return at;

        int[,] sizes = Client.Game.UO.FileManager.Maps.MapsDefaultSize;
        int map = _world.Map.Index;

        return new Point(Math.Clamp(at.X, 0, sizes[map, 0] - 1), Math.Clamp(at.Y, 0, sizes[map, 1] - 1));
    }

    // Esc: first the corner, then the area, then the tool
    private bool CancelArea()
    {
        if (Tool == MapEditorTool.Paste)
        {
            SetTool(MapEditorTool.Select);

            return true;
        }

        if (Area.Selection == null)
            return false;

        DropCorner();
        Area.ClearSelection();
        _strokeActs = false;
        Changed?.Invoke();

        return true;
    }

    private void DropCorner()
    {
        // It followed the mouse, so where it reaches now is nobody's choice
        if (_cornerWaits)
            Area.ClearSelection();

        _corner = null;
        _cornerWaits = false;
    }

    private void UpdateArea()
    {
        if (Layer != MapEditorLayer.Areas || !IsOpen)
        {
            _outline = null;
            ClearAreaPreview();

            return;
        }

        Point? at = OwnsMouse && !PicksObject ? GroundUnderMouse() : null;

        if (_cornerWaits && at is { } corner)
            SelectTo(corner);

        if (Tool != MapEditorTool.Paste || at is not { } middle)
        {
            _outline = Tool == MapEditorTool.Paste ? null : Area.Selection;
            ClearAreaPreview();

            return;
        }

        _outline = Area.PlaceFor(middle);
        var wanted = (middle, Lift, Area.Settings.Paste.Height, Area.Copied, _answers, View.Version);

        if (_previewed == wanted)
        {
            _areaPreview.Restore();

            return;
        }

        var objects = new List<MapStatic>();
        _previewed = wanted;
        _areaPreview.Show(Area.Preview(middle, Lift, objects, []) == AreaProblem.None ? objects : []);
    }

    private void ClearAreaPreview()
    {
        if (_previewed.Piece == null)
            return;

        _previewed = default;
        _areaPreview.Clear();
    }

    private bool IsOnOutline(int x, int y) => _outline is { } area && area.Contains(x, y)
        && (x == area.Left || y == area.Top || x == area.Right - 1 || y == area.Bottom - 1);
}
