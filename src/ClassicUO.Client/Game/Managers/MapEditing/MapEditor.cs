// SPDX-License-Identifier: BSD-2-Clause

using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using ClassicUO.Assets;
using ClassicUO.Game.GameObjects;
using ClassicUO.Game.UI.MyraWindows;
using ClassicUO.IO;
using ClassicUO.Network;
using Microsoft.Xna.Framework;

namespace ClassicUO.Game.Managers.MapEditing;

/// <summary>What a click on the world does while the world editor is open</summary>
public enum MapEditorTool
{
    /// <summary>The editor leaves the mouse alone</summary>
    None,
    Place,
    Replace,
    Move,
    Height,
    Colour,
    Delete,
    Pick,

    /// <summary>Paints a kind of ground, with a border around it</summary>
    Ground,

    /// <summary>Paints one tile of ground</summary>
    GroundTile,
    Raise,
    Lower,
    Level,
    Smooth,

    /// <summary>Chooses an area, to copy, move or empty it</summary>
    Select,

    /// <summary>Puts down a copied piece of the map</summary>
    Paste,

    /// <summary>Chooses an area to fill</summary>
    Fill,

    /// <summary>Chooses an area to swap one tile for another in</summary>
    Swap,

    /// <summary>Chooses an area to scatter objects over</summary>
    Scatter,

    /// <summary>Chooses an area to keep, and lists those that were kept</summary>
    Templates,

    /// <summary>Chooses an area to shape after a picture</summary>
    HeightMap
}

/// <summary>What the world editor works on</summary>
public enum MapEditorLayer
{
    Objects,
    Ground,
    Areas
}

/// <summary>At which height a new object goes</summary>
public enum PlaceHeight
{
    /// <summary>On top of what the mouse points at</summary>
    OnTop,

    /// <summary>At the same height as what the mouse points at</summary>
    Level,

    /// <summary>At a set height, on the tile that lies under the mouse at that height</summary>
    Fixed
}

/// <summary>
/// The client's side of our server's world editor: turns the mouse into changes to the map. The server makes every change
/// and sends the map back (<see cref="MapEdits"/>), so nothing here touches the map itself. Does nothing until the server
/// opens it. Main thread only.
/// </summary>
public sealed partial class MapEditor
{
    private const int DRAG_THRESHOLD = 8;
    private const int WHEEL_GROUP_MS = 1000;
    private const int MAX_CHANGES = 2048;

    private const string FAVOURITES_FILE = "worldeditor.json";

    private readonly World _world;
    private readonly Random _random = new();
    private readonly HashSet<Point> _strokeTiles = [];

    private TileFavourites _favourites;
    private Static _ghost;
    private MapStatic? _ghostShows;
    private MapStatic? _carried;
    private Point _grabbedAt;
    private int _map = -1;
    private int _group = Environment.TickCount;
    private int _strokeZ;
    private Point _strokeOffset;
    private Point _strokeMouse;
    private bool _strokeActs;
    private bool _strokePaused;
    private bool _cornerChosenBefore;

    private MapStatic? _wheeled;
    private uint _wheeledAt;
    private Point _wheelMouse;

    private Point? _brushAt;
    private Point _groundAt;
    private Point _groundPlayer;
    private int _unanswered;

    /// <summary>Made once for each world</summary>
    /// <param name="world">The world whose map is edited</param>
    public MapEditor(World world)
    {
        _world = world;
        Ground = new GroundEditor(tile => ReadLand(tile.X, tile.Y), SendLand, _random);
        Area = new AreaEditor(this, _random);
        _areaPreview = new AreaPreview(world);
        Area.Settings.Take.View = View;
        View.Changed += () => Changed?.Invoke();
    }

    /// <summary>Raised when anything the window shows has changed</summary>
    public event Action Changed;

    /// <summary>Whether the server opened the editor and its window is still there</summary>
    public bool IsOpen { get; private set; }

    /// <summary>The tool in use</summary>
    public MapEditorTool Tool { get; private set; }

    /// <summary>Whether the tools are those for objects or for the ground</summary>
    public MapEditorLayer Layer { get; private set; }

    /// <summary>The settings and the work of the tools for the ground</summary>
    public GroundEditor Ground { get; }

    /// <summary>Which heights are shown while the editor is open</summary>
    public HeightView View { get; } = new();

    /// <summary>The same, or null while everything is shown as the game always does</summary>
    public HeightView ActiveView => IsOpen && View.IsOn ? View : null;

    /// <summary>The favourites, the last used tiles and the sets. Read from disk when first asked for.</summary>
    public TileFavourites Favourites => _favourites ??= new TileFavourites(Path.Combine(CUOEnviroment.ExecutablePath, "Data", FAVOURITES_FILE));

    /// <summary>The tile or the set to place</summary>
    public TileChoice Tile { get; private set; }

    /// <summary>The next tile to place: that one, or one of the set</summary>
    public ushort Graphic { get; private set; }

    /// <summary>The colour to place it in, or to give with <see cref="MapEditorTool.Colour"/></summary>
    public ushort Hue { get; private set; }

    /// <summary>How the height of a new object is chosen</summary>
    public PlaceHeight HeightMode { get; private set; }

    /// <summary>The height for <see cref="PlaceHeight.Fixed"/></summary>
    public int FixedZ { get; private set; }

    /// <summary>How far above that height it goes, set with the mouse wheel</summary>
    public int Lift { get; private set; }

    /// <summary>How many pieces of the map have unsaved changes</summary>
    public int Unsaved { get; private set; }

    /// <summary>How many steps can be undone</summary>
    public int UndoCount { get; private set; }

    /// <summary>How many steps can be redone</summary>
    public int RedoCount { get; private set; }

    /// <summary>What the server last said, or an empty string</summary>
    public string Message { get; private set; } = string.Empty;

    /// <summary>Whether the mouse button that is down belongs to the editor</summary>
    public bool IsStroking { get; private set; }

    /// <summary>Whether clicks on the world go to the editor. A target cursor comes first.</summary>
    public bool OwnsMouse => IsOpen && Tool != MapEditorTool.None && !_world.TargetManager.IsTargeting;

    /// <summary>Whether a click on the world goes to the editor</summary>
    /// <param name="copies">Whether the key is held that copies a tile, which works without a tool too</param>
    /// <returns>Whether to call <see cref="BeginStroke"/></returns>
    public bool WantsClick(bool copies) => OwnsMouse || copies && IsOpen && !_world.TargetManager.IsTargeting;

    /// <summary>Whether the object under the mouse is what a click would act on, so that it should stand out</summary>
    public bool MarksObjects => OwnsMouse && !EditsGround && Tool != MapEditorTool.Place && _carried == null;

    /// <summary>Whether the mouse should find the ground and pass through everything that stands on it</summary>
    public bool EditsGround => OwnsMouse && (Layer == MapEditorLayer.Ground || Layer == MapEditorLayer.Areas && !PicksObject);

    /// <summary>Whether floors count as ground for that, since those of the floor shown may lie far above the real ground</summary>
    public bool FindsFloors => Layer == MapEditorLayer.Areas && ActiveView != null;

    /// <summary>What the mouse points at, as the map files hold it, or null when it isn't part of the map</summary>
    public MapStatic? Hovered => SelectedObject.Object is Static { IsDestroyed: false } item ? ReadStatic(item) : null;

    /// <summary>The tile of ground under the mouse, or null when that isn't over the world</summary>
    public MapLandChange? HoveredGround => GroundUnderMouse() is { } at && ReadLand(at.X, at.Y) is { } cell
        ? new MapLandChange((ushort)at.X, (ushort)at.Y, cell)
        : null;

    /// <summary>Whether a tile of ground is on the edge of the brush, so that it should stand out. Called for every tile drawn.</summary>
    /// <param name="x">Its X</param>
    /// <param name="y">Its Y</param>
    /// <returns>Whether to mark it</returns>
    public bool MarksGround(int x, int y) => IsOnOutline(x, y) || _brushAt is { } at && Ground.Brush.IsOutline(new Point(x - at.X, y - at.Y));

    /// <summary>Reads the server's answer, and opens the window when it asks for that</summary>
    /// <param name="p">The packet, after its version</param>
    public void ReadState(ref StackDataReader p)
    {
        const int FIXED_LENGTH = 7;

        if (p.Remaining < FIXED_LENGTH)
            return;

        bool open = p.ReadBool();
        Unsaved = p.ReadUInt16BE();
        UndoCount = p.ReadUInt16BE();
        RedoCount = p.ReadUInt16BE();
        Message = p.ReadASCII();

        // What the wheel was raising may not be where it was thought to be
        if (Message.Length > 0)
        {
            _wheeled = null;

            // The rest of a drag builds on what the server has just refused
            if (Layer == MapEditorLayer.Ground)
                _strokeActs = false;
        }

        if (open)
        {
            IsOpen = true;
            WorldEditorWindow.Show(_world);
        }
        else if (_unanswered > 0 && --_unanswered == 0)
            Ground.OnAllAnswered();

        _answers++;

        Changed?.Invoke();
    }

    /// <summary>Puts the editor away; the window calls this when it closes</summary>
    public void Close()
    {
        IsOpen = false;
        SetTool(MapEditorTool.None);
    }

    /// <summary>Forgets everything, for the next server</summary>
    public void Clear()
    {
        Close();
        Unsaved = UndoCount = RedoCount = 0;
        Message = string.Empty;
        IsStroking = false;
        _unanswered = 0;
        Ground.OnAllAnswered();
        Area.LeaveMap();
        View.Reset();
    }

    /// <summary>Shows only the floor the player stands on</summary>
    public void ShowOwnFloor()
    {
        if (_world.Player is { } player)
            View.ShowFloor(player.Z);
    }

    /// <summary>Changes what a click does. Puts down whatever the last tool held, where it was.</summary>
    /// <param name="tool">The new tool</param>
    public void SetTool(MapEditorTool tool)
    {
        Tool = tool;
        Message = string.Empty;
        Lift = 0;
        _carried = null;
        _wheeled = null;
        DropCorner();

        if (tool != MapEditorTool.Paste)
            Area.CancelMove();

        // The button still belongs to the editor until it is let go, or the game would take it for a drag of its own
        _strokeActs = false;
        RemoveGhost();
        Changed?.Invoke();
    }

    /// <summary>Changes between the tools for objects, for the ground and for areas, and puts away the one in use</summary>
    /// <param name="layer">What to work on</param>
    public void SetLayer(MapEditorLayer layer)
    {
        Layer = layer;
        SetTool(layer == MapEditorLayer.Areas ? MapEditorTool.Select : MapEditorTool.None);
    }

    /// <summary>Changes the brush for the ground</summary>
    /// <param name="size">How many tiles wide</param>
    /// <param name="round">Round rather than square</param>
    public void SetBrush(int size, bool round)
    {
        Ground.Brush.Set(size, round);
        Changed?.Invoke();
    }

    /// <summary>Chooses the kind of ground to paint, and the tool for it</summary>
    /// <param name="ground">Its number in <see cref="GroundBorders.Grounds"/></param>
    public void SetGround(int ground)
    {
        Ground.Ground = ground;
        SetTool(MapEditorTool.Ground);
    }

    /// <summary>Chooses the tile of ground to paint, or a set of them, and the tool for it</summary>
    /// <param name="tile">The tile or the set</param>
    public void SetGroundTile(TileChoice tile)
    {
        Ground.Tile = tile;
        SetTool(MapEditorTool.GroundTile);
    }

    /// <summary>Chooses the tile to place, or a set of them</summary>
    /// <param name="tile">The tile or the set</param>
    public void SetTile(TileChoice tile)
    {
        Tile = tile;
        PickNext();

        if (Tool is not (MapEditorTool.Place or MapEditorTool.Replace))
            SetTool(MapEditorTool.Place);
        else
            Changed?.Invoke();
    }

    /// <summary>Chooses the colour</summary>
    /// <param name="hue">Its number, 0 for the tile's own</param>
    public void SetHue(ushort hue)
    {
        Hue = hue;
        Changed?.Invoke();
    }

    /// <summary>Chooses how high new objects go</summary>
    /// <param name="mode">How the height is found</param>
    /// <param name="fixedZ">The height for <see cref="PlaceHeight.Fixed"/></param>
    public void SetHeight(PlaceHeight mode, int fixedZ)
    {
        HeightMode = mode;
        FixedZ = Math.Clamp(fixedZ, sbyte.MinValue, sbyte.MaxValue);
        Lift = 0;
        Changed?.Invoke();
    }

    /// <summary>Takes back the last step</summary>
    public void Undo() => Send(MapEditCommand.Undo);

    /// <summary>Makes the last undone step again</summary>
    public void Redo() => Send(MapEditCommand.Redo);

    /// <summary>Writes the changes to the map files</summary>
    public void Save() => Send(MapEditCommand.Save);

    /// <summary>Lets go of what is being moved or, when nothing is, of the tool</summary>
    /// <returns>Whether there was anything to let go of</returns>
    public bool Cancel()
    {
        if (!IsOpen || Tool == MapEditorTool.None)
            return false;

        if (Layer == MapEditorLayer.Areas && CancelArea())
            return true;

        SetTool(_carried != null ? MapEditorTool.Move : MapEditorTool.None);

        return true;
    }

    /// <summary>The left button went down over the world</summary>
    /// <param name="copies">Whether the key is held that copies a tile, whatever the tool</param>
    public void BeginStroke(bool copies)
    {
        IsStroking = true;
        _strokeActs = _strokePaused = false;
        _strokeTiles.Clear();
        _strokeMouse = MouseInView();
        _group++;

        if (Layer == MapEditorLayer.Areas)
        {
            _cornerChosenBefore = _cornerWaits;
            BeginAreaStroke(copies);

            return;
        }

        if (copies || Tool == MapEditorTool.Pick)
        {
            Copy();

            return;
        }

        if (Layer == MapEditorLayer.Ground)
        {
            if (GroundUnderMouse() is { } at)
            {
                _strokeActs = true;
                RestAt(at);
                Ground.Begin(Tool, at);
            }

            return;
        }

        if (Tool == MapEditorTool.Move)
        {
            PickUpOrPutDown();

            return;
        }

        if (Tool == MapEditorTool.Place)
        {
            if (NextPlace() is not { } place || IsOutOfView(place))
                return;

            // What the mouse points at may stand on another tile than the one that lies under it at that height
            _strokeZ = place.Z;
            _strokeOffset = new Point(place.X, place.Y) - TileAt(_strokeMouse, place.Z);
        }

        _strokeActs = true;
        Act(_strokeMouse, _strokeMouse);
    }

    /// <summary>The left button is still down. Goes on wherever the mouse has moved to.</summary>
    public void ContinueStroke()
    {
        if (!_strokeActs || !OwnsMouse)
            return;

        if (Layer == MapEditorLayer.Areas)
        {
            if (GroundUnderMouse() is { } corner)
                SelectTo(corner);

            return;
        }

        if (Layer == MapEditorLayer.Ground)
        {
            ContinueGroundStroke();

            return;
        }

        // Over a window
        if (SelectedObject.Object == null)
        {
            _strokePaused = true;

            return;
        }

        Point mouse = MouseInView();

        if (_strokePaused)
        {
            _strokePaused = false;
            _strokeMouse = mouse;
            Act(mouse, mouse);

            return;
        }

        // What stood behind a deleted object is under the mouse at once, so a hand that rests must not act again
        if (_strokeTiles.Count > 0 && Math.Abs(mouse.X - _strokeMouse.X) < DRAG_THRESHOLD && Math.Abs(mouse.Y - _strokeMouse.Y) < DRAG_THRESHOLD)
            return;

        Point from = _strokeMouse;
        _strokeMouse = mouse;
        Act(from, mouse);
    }

    private void ContinueGroundStroke()
    {
        if (GroundUnderMouse() is not { } at)
        {
            _strokePaused = true;

            return;
        }

        if (_strokePaused)
        {
            _strokePaused = false;
            RestAt(at);
            Ground.Resume(at);

            return;
        }

        if (!IsResting())
            RestAt(at);

        Ground.Continue(_groundAt);
    }

    private void RestAt(Point at)
    {
        _groundAt = at;
        _strokeMouse = MouseInView();
        _groundPlayer = PlayerTile();
    }

    // The drag's own work puts other ground under a mouse that hasn't moved, and would lead the brush away
    private bool IsResting()
    {
        Point mouse = MouseInView();

        return _groundPlayer == PlayerTile() && Math.Abs(mouse.X - _strokeMouse.X) < DRAG_THRESHOLD && Math.Abs(mouse.Y - _strokeMouse.Y) < DRAG_THRESHOLD;
    }

    private Point PlayerTile() => _world.Player is { } player ? new Point(player.X, player.Y) : Point.Zero;

    /// <summary>The left button came up</summary>
    public void EndStroke()
    {
        ContinueStroke();
        IsStroking = false;

        if (Layer == MapEditorLayer.Areas)
            EndAreaStroke(_cornerChosenBefore);
    }

    /// <summary>The wheel was turned over the world</summary>
    /// <param name="up">Which way</param>
    /// <returns>Whether the tool uses it</returns>
    public bool Wheel(bool up)
    {
        int step = up ? 1 : -1;

        if (Layer == MapEditorLayer.Ground)
        {
            SetBrush(Ground.Brush.Size + step, Ground.Brush.Round);

            return true;
        }

        switch (Tool)
        {
            case MapEditorTool.Paste:
                Lift = Math.Clamp(Lift + step, sbyte.MinValue, sbyte.MaxValue);
                Changed?.Invoke();

                return true;

            case MapEditorTool.Place when HeightMode == PlaceHeight.Fixed:
                SetHeight(PlaceHeight.Fixed, FixedZ + step);

                return true;

            case MapEditorTool.Place:
            case MapEditorTool.Move when _carried != null:
                Lift = Math.Clamp(Lift + step, sbyte.MinValue, sbyte.MaxValue);
                Changed?.Invoke();

                return true;

            case MapEditorTool.Height:
                Raise(step);

                return true;

            default:
                return false;
        }
    }

    /// <summary>Shows what a click would put where the mouse is. Called for every frame.</summary>
    public void Update()
    {
        if (_map != (_world.Map?.Index ?? -1))
        {
            _map = _world.Map?.Index ?? -1;
            Area.LeaveMap();
            View.Reset();
            SetTool(Tool);
        }

        // The set may have lost it
        if (Tile.Set != null && !Tile.Contains(Graphic))
            PickNext();

        UpdateArea();

        _brushAt = Layer != MapEditorLayer.Ground || !EditsGround || Tool == MapEditorTool.Pick ? null
            : IsStroking && _strokeActs && !_strokePaused ? _groundAt
            : GroundUnderMouse();

        MapStatic? next = !OwnsMouse || SelectedObject.Object == null ? null
            : Tool == MapEditorTool.Place ? NextPlace()
            : Tool == MapEditorTool.Move ? NextMove() : null;

        if (next is not { } shown)
        {
            RemoveGhost();

            return;
        }

        // It is destroyed with everything else there when that piece of the map changes
        if (_ghost is not { IsDestroyed: false } || _ghostShows?.Graphic != shown.Graphic || _ghostShows?.Hue != shown.Hue)
        {
            RemoveGhost();
            _ghost = Static.Create(_world, shown.Graphic, shown.Hue, 0);
            _ghost.IsEditorPreview = true;
        }
        else if (_ghostShows == shown)
            return;

        _ghostShows = shown;
        _ghost.AlphaHue = byte.MaxValue;
        _ghost.SetInWorldTile(shown.X, shown.Y, shown.Z);
    }

    // The mouse may cross several tiles between two frames
    private void PlaceAlong(Point from, Point to)
    {
        int steps = Math.Max(1, Math.Max(Math.Abs(to.X - from.X), Math.Abs(to.Y - from.Y)) / DRAG_THRESHOLD);
        var changes = new List<MapStaticChange>();

        for (int i = 1; i <= steps; i++)
        {
            var point = new Point(from.X + (to.X - from.X) * i / steps, from.Y + (to.Y - from.Y) * i / steps);

            if (StrokePlace(point) is not { } place || !_strokeTiles.Add(new Point(place.X, place.Y)))
                continue;

            changes.Add(new MapStaticChange(null, place));
            PickNext();
        }

        if (changes.Count > 0)
            Send(changes);
    }

    // A drag stays at the height it began at, or it would climb onto the things it has just placed
    private MapStatic? StrokePlace(Point point)
    {
        Point tile = TileAt(point, _strokeZ) + _strokeOffset;

        return OnMap(tile.X, tile.Y, _strokeZ, Graphic, Hue);
    }

    private void Act(Point from, Point to)
    {
        if (Tool == MapEditorTool.Place)
        {
            PlaceAlong(from, to);

            return;
        }

        if (Hovered is not { } old || !_strokeTiles.Add(new Point(old.X, old.Y)))
            return;

        switch (Tool)
        {
            case MapEditorTool.Replace when Graphic != 0:
                SendIfDifferent(old, old with { Graphic = Graphic, Hue = Hue });
                PickNext();

                break;

            case MapEditorTool.Colour:
                SendIfDifferent(old, old with { Hue = Hue });

                break;

            case MapEditorTool.Delete:
                Send(new MapStaticChange(old, null));

                break;
        }
    }

    private void Copy()
    {
        if (Layer == MapEditorLayer.Ground)
        {
            if (HoveredGround is { } ground)
            {
                // Also the height, for whoever wants to level to it
                if (Ground.Level != null)
                    Ground.Level = ground.Cell.Z;

                SetGroundTile(ground.Cell.Graphic);
            }

            return;
        }

        if (Hovered is not { } item)
            return;

        Hue = item.Hue;
        Tile = Graphic = item.Graphic;
        SetTool(MapEditorTool.Place);
    }

    private void PickNext() => Graphic = Tile.Pick(_random);

    private void PickUpOrPutDown()
    {
        if (_carried == null)
        {
            _carried = Hovered;
            Lift = 0;

            // A tall object is seldom grabbed by its foot; without this it would jump to the mouse
            if (_carried is { } item)
                _grabbedAt = TileAt(MouseInView(), item.Z) - new Point(item.X, item.Y);
        }
        else if (NextMove() is { } place && !IsOutOfView(place))
        {
            SendIfDifferent(_carried.Value, place);

            _carried = null;
            Lift = 0;
        }

        Changed?.Invoke();
    }

    // It would seem to have failed, and be tried again and again
    private bool IsOutOfView(MapStatic place)
    {
        if (View.Includes(place.Z))
            return false;

        Say(Describe(AreaProblem.OutOfView));

        return true;
    }

    // Keeps to the same object while the mouse rests, even once that has been lifted out from under it. The server handles
    // requests in order, so the next one can count on the height this one asks for.
    private void Raise(int step)
    {
        Point mouse = MouseInView();
        bool moved = Math.Abs(mouse.X - _wheelMouse.X) >= DRAG_THRESHOLD || Math.Abs(mouse.Y - _wheelMouse.Y) >= DRAG_THRESHOLD;

        if (_wheeled == null || moved || Time.Ticks - _wheeledAt > WHEEL_GROUP_MS)
        {
            _wheeled = Hovered;
            _wheelMouse = mouse;
            _group++;
        }

        if (_wheeled is not { } item)
            return;

        MapStatic raised = item with { Z = (sbyte)Math.Clamp(item.Z + step, sbyte.MinValue, sbyte.MaxValue) };

        if (IsOutOfView(raised))
            return;

        _wheeledAt = Time.Ticks;
        _wheeled = raised;
        SendIfDifferent(item, raised);
    }

    // What changes nothing would still take up a step of the undo list
    private void SendIfDifferent(MapStatic from, MapStatic to)
    {
        if (from != to)
            Send(new MapStaticChange(from, to));
    }

    private void Send(MapStaticChange change) => Send([change]);

    private void Send(IReadOnlyList<MapStaticChange> changes)
    {
        if (_world.Map == null)
            return;

        _unanswered++;
        AsyncNetClient.Socket.Send_MapEdit((byte)_world.Map.Index, _group, changes);
    }

    private void Send(MapEditCommand command)
    {
        _unanswered++;
        AsyncNetClient.Socket.Send_MapEditCommand(command);
    }

    private void SendLand(List<MapLandChange> changes)
    {
        if (_world.Map == null)
            return;

        for (int start = 0; start < changes.Count; start += MAX_CHANGES)
        {
            ReadOnlySpan<MapLandChange> part = CollectionsMarshal.AsSpan(changes).Slice(start, Math.Min(MAX_CHANGES, changes.Count - start));
            _unanswered++;
            AsyncNetClient.Socket.Send_MapLandEdit((byte)_world.Map.Index, _group, Ground.MovesObjects, part);
        }
    }

    // Black, empty ground isn't drawn and so can't be found by the mouse; the tile there at the player's height, or that of the
    // floor shown, will do
    private Point? GroundUnderMouse() => SelectedObject.Object switch
    {
        // Seen through a gap in the floor that is shown; the mouse means the place on that floor
        Land land when FindsFloors && !View.Includes(land.AverageZ) => TileAt(MouseInView(), View.FloorZ),
        GameObject item => new Point(item.X, item.Y),
        null when UIManager.IsMouseOverWorld && _world.Player is { } player => TileAt(MouseInView(), ActiveView?.FloorZ ?? player.Z),
        _ => null
    };

    private LandCell? ReadLand(int x, int y)
    {
        if (_world.Map == null || OnMap(x, y, 0, 0, 0) == null)
            return null;

        ref IndexMap block = ref Client.Game.UO.FileManager.Maps.GetIndex(_world.Map.Index, x >> 3, y >> 3);

        if (!block.IsValid())
            return null;

        MapCells cell = block.MapFile.ReadAt<MapBlock>((long)block.MapAddress).Cells[(y & 7) * 8 + (x & 7)];

        return new LandCell(cell.TileID, cell.Z);
    }

    private MapStatic? NextPlace()
    {
        if (Graphic == 0)
            return null;

        if (IsStroking && _strokeActs)
        {
            // The next one of a set would show on top of the one just placed
            return StrokePlace(MouseInView()) is { } next && (Tile.Set == null || !_strokeTiles.Contains(new Point(next.X, next.Y))) ? next : null;
        }

        if (HeightMode == PlaceHeight.Fixed)
        {
            Point tile = TileAt(MouseInView(), FixedZ);

            return OnMap(tile.X, tile.Y, FixedZ, Graphic, Hue);
        }

        if (SelectedObject.Object is not GameObject target)
            return null;

        int z = target is Land land ? land.AverageZ : target.Z;

        if (HeightMode == PlaceHeight.OnTop)
            z += HeightOf(target);

        return OnMap(target.X, target.Y, z + Lift, Graphic, Hue);
    }

    // The place is found at the height it had, so that the wheel lifts it straight up
    private MapStatic? NextMove()
    {
        if (_carried is not { } item)
            return null;

        Point tile = TileAt(MouseInView(), item.Z) - _grabbedAt;

        return OnMap(tile.X, tile.Y, item.Z + Lift, item.Graphic, item.Hue);
    }

    private Point TileAt(Point point, int z) => _world.Player is { } player
        ? IsometricPlane.TileAt(point, player.X, player.Y, PlayerTileInView(), z)
        : new Point(-1, -1);

    private MapStatic? OnMap(int x, int y, int z, ushort graphic, ushort hue)
    {
        MapLoader maps = Client.Game.UO.FileManager.Maps;
        int map = _world.Map?.Index ?? -1;

        if (map < 0 || x < 0 || y < 0 || x >= maps.MapsDefaultSize[map, 0] || y >= maps.MapsDefaultSize[map, 1])
            return null;

        return new MapStatic((ushort)x, (ushort)y, (sbyte)Math.Clamp(z, sbyte.MinValue, sbyte.MaxValue), graphic, hue);
    }

    // As walking onto it would count it: a stair is half as high
    private static int HeightOf(GameObject target)
    {
        if (target is not (Static or Item or Multi))
            return 0;

        ref StaticTiles data = ref Client.Game.UO.FileManager.TileData.GetStaticTile(target.Graphic);

        return data.IsBridge ? data.Height / 2 : data.Height;
    }

    // The client may show another tile or colour than the map has (seasons, replaced graphics, marked tiles)
    private MapStatic? ReadStatic(Static item)
    {
        ref IndexMap block = ref Client.Game.UO.FileManager.Maps.GetIndex(_world.Map.Index, item.X >> 3, item.Y >> 3);

        if (!block.IsValid())
            return null;

        MapStatic? found = null;

        for (int i = 0; i < block.StaticCount; i++)
        {
            StaticsBlock entry = block.StaticFile.ReadAt<StaticsBlock>((long)block.StaticAddress + i * MapBlockOverrides.STATIC_LENGTH);

            // The last one when several are alike, as the server does
            if (entry.Color == item.OriginalGraphic && entry.Z == item.Z && entry.X == (item.X & 7) && entry.Y == (item.Y & 7))
                found = new MapStatic(item.X, item.Y, item.Z, entry.Color, entry.Hue);
        }

        return found;
    }

    private Point PlayerTileInView()
    {
        const int HALF_TILE = 22;
        Point offset = Client.Game.GetScene<Scenes.GameScene>()?.DrawOffset ?? Point.Zero;

        return new Point(
            (_world.Player.X - _world.Player.Y) * HALF_TILE - offset.X,
            (_world.Player.X + _world.Player.Y) * HALF_TILE - offset.Y
        );
    }

    private static Point MouseInView() => SelectedObject.TranslatedMousePositionByViewport;

    private void RemoveGhost()
    {
        _ghost?.Destroy();
        _ghost = null;
        _ghostShows = null;
    }
}
