#nullable enable
using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using ClassicUO.Configuration;
using ClassicUO.Game.Data;
using ClassicUO.Game.Managers;
using ClassicUO.Game.UI.MyraWindows;
using ClassicUO.Input;
using ClassicUO.Renderer;
using Microsoft.Xna.Framework;

namespace ClassicUO.Game.UI.Gumps;

/// <summary>What can be clicked on the world map: selecting it, going to it and heading for it</summary>
public partial class WorldMapGump
{
    // A press that moved further than this was a drag
    private const int CLICK_REACH = 4;

    // The icons of the last frame, in the order they were drawn
    private readonly List<MapHit> _hits = [];
    private MapDetailsCard? _card;

    /// <summary>Selects a place or marker, which shows its details</summary>
    /// <param name="target">The target, or null to select nothing</param>
    internal void Select(MapTarget? target)
    {
        _card?.Dispose();
        _card = null;

        if (target != null)
            Add(_card = new MapDetailsCard(this, target, ButtonsFor(target)));

        LayOutTools();
    }

    /// <summary>Shows a target in the middle of the map, on whichever map it is, and selects it</summary>
    /// <param name="target">The target</param>
    internal void GoTo(MapTarget target)
    {
        // It may have moved since it was listed
        if (target.Mark != null && World.MapMarks.Find(target.Mark) is { } mark)
            target = MapTarget.Of(mark);

        FreeView = true;

        if (target.Map != _map.Index)
            ChangeMap(target.Map);

        _center = new Point(target.X, target.Y);
        Select(target);
    }

    /// <summary>Everything the search may find: known places, the server's marks and the player's own markers</summary>
    /// <param name="isOnlyMarkers">Whether to leave the places out</param>
    /// <returns>The targets, on all maps.</returns>
    internal IEnumerable<MapTarget> FindableTargets(bool isOnlyMarkers)
    {
        foreach (WMapMarker marker in UserMarkerFile?.Markers ?? [])
            yield return MapTarget.Of(marker);

        foreach (MapMark mark in World.MapMarks.Marks)
            yield return MapTarget.Of(mark);

        if (isOnlyMarkers)
            yield break;

        foreach (MapPlace place in World.MapPlaces.Places)
        {
            if (place.Kind == MapPlaceKind.Unknown)
                continue;

            foreach (MapPlaceSpot spot in place.Spots)
                yield return MapTarget.Of(place, spot);
        }
    }

    /// <summary>Reads coordinates, plain or from a sextant, as a spot on the map that is shown</summary>
    /// <param name="text">The text</param>
    /// <param name="target">The spot</param>
    /// <returns>False when the text isn't a spot on this map.</returns>
    internal bool TryParseLocation(string text, [NotNullWhen(true)] out MapTarget? target)
    {
        target = null;

        if (!LocationGoWindow.TryParseLocation(_map, text, out Point at))
            return false;

        int[,] sizes = Client.Game.UO.FileManager.Maps.MapsDefaultSize;

        if (at.X < 0 || at.Y < 0 || at.X >= sizes[_map.Index, 0] || at.Y >= sizes[_map.Index, 1])
            return false;

        target = new MapTarget(string.Format(TazLang.Get("map_spot"), at.X, at.Y), _map.Index, at.X, at.Y);

        return true;
    }

    /// <summary>The coordinates of a target</summary>
    /// <param name="target">The target</param>
    /// <returns>The sextant's reading is added when the map shows those.</returns>
    internal string DescribePosition(MapTarget target)
    {
        string position = $"{target.X}, {target.Y}";

        return _showSextantCoordinates && target.Map == _map.Index
            && Sextant.FormatString(new Point(target.X, target.Y), _map, out string sextant)
                ? $"{position}  ({sextant})"
                : position;
    }

    /// <summary>The way from the player to a target</summary>
    /// <param name="target">The target</param>
    /// <returns>Distance and direction, or that it is on another map.</returns>
    internal string DescribeWayTo(MapTarget target) => World.Player == null || target.Map != World.MapIndex
        ? TazLang.Get("map_way_elsewhere")
        : MapTarget.DescribeWay(target.X - World.Player.X, target.Y - World.Player.Y);

    private IEnumerable<(string Text, Action OnClick)> ButtonsFor(MapTarget target)
    {
        yield return World.Waypoint.IsAt(target.Map, target.X, target.Y)
            ? (TazLang.Get("map_waypoint_clear"), () => ChangeWaypoint(null, target))
            : (TazLang.Get("map_waypoint_set"), () => ChangeWaypoint(target, target));

        foreach ((string, Action) button in PartyButtonsFor(target))
            yield return button;

        if (target.Marker is not { } marker)
            yield break;

        yield return (TazLang.Get("map_marker_edit"), () => EditUserMarker(marker));
        yield return (TazLang.Get("map_marker_remove"), () => AskToRemoveUserMarker(marker));
    }

    /// <summary>Moves or removes the waypoint</summary>
    /// <param name="target">Where it goes, or null to remove it</param>
    /// <param name="selected">What to select afterwards, so that its button is up to date</param>
    private void ChangeWaypoint(MapTarget? target, MapTarget? selected)
    {
        if (target == null)
            World.Waypoint.Clear();
        else
            World.Waypoint.Set(target.Name, target.Map, target.X, target.Y);

        Select(selected);
    }

    private void GoBackToPlayer()
    {
        following = null;
        FreeView = false;
    }

    // While shown, the border covers the whole map and takes the mouse in its place
    private bool IsMouseOnMap => UIManager.MouseOverControl is { } over && (over == this || over == BorderControl);

    private MapTarget? TargetAt(Point mouse)
    {
        if (!IsMouseOnMap)
            return null;

        for (int i = _hits.Count - 1; i >= 0; i--)
        {
            MapHit hit = _hits[i];

            if (mouse.X >= hit.Corner.X && mouse.X < hit.Corner.X + MapPlaceIcons.SIZE
                && mouse.Y >= hit.Corner.Y && mouse.Y < hit.Corner.Y + MapPlaceIcons.SIZE)
                return hit.Mark != null ? MapTarget.Of(hit.Mark)
                    : hit.Marker != null ? MapTarget.Of(hit.Marker)
                    : MapTarget.Of(hit.Place!, hit.Place!.Spots[hit.Spot]);
        }

        return null;
    }

    /// <summary>Selects what was clicked, and nothing after a click beside every icon</summary>
    private void SelectClicked()
    {
        Point moved = Mouse.Position - Mouse.LClickPosition;

        if (IsMouseOnMap && Math.Abs(moved.X) <= CLICK_REACH && Math.Abs(moved.Y) <= CLICK_REACH)
            Select(TargetAt(Mouse.Position));
    }

    private void DrawWaypoint(UltimaBatcher2D batcher, MapArea area)
    {
        MapWaypoint waypoint = World.Waypoint;

        if (!waypoint.IsSet || waypoint.Map != _map.Index)
            return;

        const int REACH = MapPlaceIcons.SIZE >> 1;
        Vector2 at = WorldPointToGumpPoint(waypoint.X, waypoint.Y, area.X, area.Y, area.HalfWidth, area.HalfHeight, Zoom);

        if (waypoint.Map == World.MapIndex)
        {
            Vector2 player = WorldPointToGumpPoint(World.Player.X, World.Player.Y, area.X, area.Y, area.HalfWidth, area.HalfHeight, Zoom);
            batcher.DrawLine(SolidColorTextureCache.GetTexture(Color.Gold), player, at, ShaderHueTranslator.GetHueVector(0, false, 0.6f), 1, 0f);
        }

        // Outside the view it stays at the edge, to show which way it is
        at.X = Math.Clamp(at.X, area.X + REACH, Math.Max(area.X + REACH, area.X + Width - 8 - REACH));
        at.Y = Math.Clamp(at.Y, area.Y + REACH, Math.Max(area.Y + REACH, area.Y + Height - 8 - REACH));
        var corner = new Vector2(at.X - REACH, at.Y - REACH);
        batcher.Draw(MapPlaceIcons.Waypoint, corner, ShaderHueTranslator.GetHueVector(0));
        AddName(waypoint.Name, corner, !IsNamePending(waypoint.Name));
    }

    // A waypoint on an icon that shows the same name already
    private bool IsNamePending(string name)
    {
        foreach ((string pending, _) in _pendingLabels)
            if (pending == name)
                return true;

        return false;
    }

    private void DrawSelection(UltimaBatcher2D batcher, MapArea area)
    {
        if (_card is not { IsDisposed: false } || _card.Target.Map != _map.Index
            || !TryPlaceIcon(_card.Target.X, _card.Target.Y, area, out Vector2 corner))
            return;

        const int OVERHANG = (MapPlaceIcons.RING_SIZE - MapPlaceIcons.SIZE) >> 1;
        corner += OffsetOf(_card.Target.Mark);
        batcher.Draw(MapPlaceIcons.Ring, corner - new Vector2(OVERHANG, OVERHANG), ShaderHueTranslator.GetHueVector(0));
    }

    /// <summary>An icon that was drawn: a spot of a place, a marker or a mark</summary>
    private readonly record struct MapHit(Vector2 Corner, MapPlace? Place, int Spot, WMapMarker? Marker, MapMark? Mark);
}
