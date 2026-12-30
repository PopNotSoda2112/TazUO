#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using ClassicUO.Configuration;
using ClassicUO.Game.Managers;
using ClassicUO.Game.UI.Controls;
using ClassicUO.Input;
using ClassicUO.Renderer;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace ClassicUO.Game.UI.Gumps;

/// <summary>The world map's discovered places and their filters</summary>
public partial class WorldMapGump
{
    // Marker files that the server's places replace. Installations from before still have them, and they give places away.
    private const string REPLACED_FILES = "UltimaUnforgotten-";

    // Services crowd a town that is seen from far away
    private const int SERVICES_ZOOM_INDEX = 3;
    private const float HINT_ALPHA = 0.65f;
    private const int PANEL_X = 8;
    private const int PANEL_Y = 42;
    private const int PANEL_BOTTOM = 20;
    private const int BUTTON_STEP = MapDropPanel.BUTTON_SIZE + 4;

    private readonly MapLabels _labels = new();
    private readonly List<(string Name, Point Foot)> _pendingLabels = [];
    private readonly List<string> _hoveredNames = [];
    private readonly List<string> _describedNames = [];
    private Point _hoverFoot;
    private string _hoverLabel = string.Empty;
    private MapFilterPanel? _filterPanel;
    private MapSearchPanel? _searchPanel;
    private MapToolButton? _backButton;
    private bool _replacedFilesDropped;
    private int _placesVersion;
    private int _waypointVersion;

    /// <summary>The filters that are switched off</summary>
    internal static MapFilters HiddenPlaces
    {
        get => ProfileManager.CurrentProfile?.WorldMapHiddenPlaces ?? MapFilters.None;
        set
        {
            if (ProfileManager.CurrentProfile != null)
                ProfileManager.CurrentProfile.WorldMapHiddenPlaces = value;
        }
    }

    /// <summary>How many markers the player has made</summary>
    internal static int UserMarkerCount => UserMarkerFile?.Markers.Count ?? 0;

    /// <summary>Whether the map shows the markers that the player has made</summary>
    internal bool ShowsUserMarkers
    {
        get => _showMarkers && UserMarkerFile is { Hidden: false };
        set
        {
            if (value)
                _showMarkers = true;

            if (UserMarkerFile is { } file)
                SetMarkerFileHidden(file, !value);

            SaveSettings();
        }
    }

    /// <summary>Whether the map shows names beside its icons</summary>
    internal bool ShowsNames
    {
        get => _showMarkerNames;
        set
        {
            _showMarkerNames = value;
            SaveSettings();
        }
    }

    private static WMapMarkerFile? UserMarkerFile
    {
        get
        {
            foreach (WMapMarkerFile file in _markerFiles)
                if (file.Name == USER_MARKERS_FILE)
                    return file;

            return null;
        }
    }

    private void SetMarkerFileHidden(WMapMarkerFile file, bool isHidden)
    {
        file.Hidden = isHidden;
        _hiddenMarkerFiles.Remove(file.Name);

        if (isHidden)
            _hiddenMarkerFiles.Add(file.Name);
    }

    private static void DropReplacedFiles() =>
        _markerFiles.RemoveAll(static file => file.Name.StartsWith(REPLACED_FILES, StringComparison.OrdinalIgnoreCase));

    private void BuildTools()
    {
        bool hadFilters = _filterPanel?.IsOpen ?? false;
        _filterPanel?.Dispose();
        _searchPanel?.Dispose();
        _backButton?.Dispose();

        // The search and the way back stay clickable beside an open list, as each panel's list is beside its button
        Add(_filterPanel = new MapFilterPanel(this, PANEL_Y) { X = PANEL_X, IsVisible = World.MapPlaces.IsSupported });
        Add(_searchPanel = new MapSearchPanel(this, PANEL_Y + BUTTON_STEP) { X = PANEL_X });
        Add(_backButton = new MapToolButton(MapDropPanel.BUTTON_SIZE, MapPlaceIcons.Me, GoBackToPlayer)
        {
            X = PANEL_X,
            Y = PANEL_Y + BUTTON_STEP * 2,
            IsVisible = false
        });
        _backButton.SetTooltip(TazLang.Get("map_back_tooltip"));

        _filterPanel.Opened += () => _searchPanel?.SetOpen(false);
        _searchPanel.Opened += () => _filterPanel?.SetOpen(false);
        _filterPanel.SetOpen(hadFilters);
        LayOutTools();
    }

    private void LayOutTools()
    {
        int bottom = Height - PANEL_BOTTOM;

        if (_card is { IsDisposed: false })
        {
            _card.X = Math.Max(PANEL_X, Width - MapDetailsCard.WIDTH - PANEL_X);
            _card.Y = Math.Max(PANEL_X, bottom - _card.Height);

            if (_card.X < PANEL_X + MapDropPanel.BUTTON_SIZE + _searchPanel?.OpenWidth)
                bottom = _card.Y - PANEL_X;
        }

        _filterPanel?.FitInto(bottom, PANEL_X);
        _searchPanel?.FitInto(bottom, PANEL_X);
    }

    private void UpdatePlaces()
    {
        bool isSupported = World.MapPlaces.IsSupported;

        if (_filterPanel != null)
            _filterPanel.IsVisible = isSupported;

        if (_backButton != null)
            _backButton.IsVisible = _freeView || (following != null && following != World.Player);

        // A hint that was selected may be a place by now
        if (_placesVersion != World.MapPlaces.Version)
        {
            _placesVersion = World.MapPlaces.Version;

            if (_card?.Target.Place != null)
                Select(null);
        }

        UpdateMarks();

        // The card has a button for the waypoint, which can also change without it
        if (_waypointVersion != World.Waypoint.Version)
        {
            _waypointVersion = World.Waypoint.Version;

            if (_card != null)
                Select(_card.Target);
        }

        // The server's answer may come after the files were read
        if (isSupported && !_replacedFilesDropped && _mapMarkersLoaded)
        {
            DropReplacedFiles();
            _replacedFilesDropped = true;
        }
    }

    private void DrawPlaces(UltimaBatcher2D batcher, int x, int y, int halfWidth, int halfHeight)
    {
        var area = new MapArea(x, y, halfWidth, halfHeight);
        _labels.Begin();
        _hoveredNames.Clear();
        _pendingLabels.Clear();
        _hits.Clear();

        DrawDiscoveredPlaces(batcher, area);
        DrawUserMarkers(batcher, area);
        DrawMarks(batcher, area);
        DrawWaypoint(batcher, area);
        DrawSelection(batcher, area);

        // What was drawn last lies on top, so its name goes first
        for (int i = _pendingLabels.Count - 1; i >= 0; i--)
            _labels.Draw(batcher, _pendingLabels[i].Name, _pendingLabels[i].Foot);

        if (_hoveredNames.Count > 0)
            _labels.DrawHovered(batcher, DescribeHovered(), _hoverFoot, new Rectangle(x, y, Width - 8, Height - 8));
    }

    private void DrawDiscoveredPlaces(UltimaBatcher2D batcher, MapArea area)
    {
        MapFilters hidden = HiddenPlaces;
        bool showsServices = _zoomIndex >= SERVICES_ZOOM_INDEX || _alwaysShowMarkers;

        foreach (MapPlace place in World.MapPlaces.Places)
        {
            MapFilters filter = place.Filter;

            if ((hidden & filter) != 0 || (filter == MapFilters.Services && !showsServices))
                continue;

            Texture2D icon = MapPlaceIcons.Get(place.Kind);
            bool isKnown = place.Kind != MapPlaceKind.Unknown;
            Vector3 hue = ShaderHueTranslator.GetHueVector(0, false, isKnown ? 1f : HINT_ALPHA);

            for (int i = 0; i < place.Spots.Length; i++)
            {
                MapPlaceSpot spot = place.Spots[i];

                if (spot.Map != _map.Index || !TryPlaceIcon(spot.X, spot.Y, area, out Vector2 corner))
                    continue;

                batcher.Draw(icon, corner, hue);
                _hits.Add(new MapHit(corner, place, i, null, null));
                AddName(place.Label, corner, isKnown);
            }
        }
    }

    private void DrawUserMarkers(UltimaBatcher2D batcher, MapArea area)
    {
        if (!ShowsUserMarkers || !_mapMarkersLoaded)
            return;

        foreach (WMapMarker marker in UserMarkerFile!.Markers)
        {
            if (marker.MapId != _map.Index || !TryPlaceIcon(marker.X, marker.Y, area, out Vector2 corner))
                continue;

            MapPlaceIcons.DrawMarker(batcher, marker, corner);
            _hits.Add(new MapHit(corner, null, 0, marker, null));

            if (!string.IsNullOrEmpty(marker.Name))
                AddName(marker.Name, corner, true);
        }
    }

    private bool TryPlaceIcon(int worldX, int worldY, MapArea area, out Vector2 corner)
    {
        const int REACH = MapPlaceIcons.SIZE >> 1;
        Vector2 at = WorldPointToGumpPoint(worldX, worldY, area.X, area.Y, area.HalfWidth, area.HalfHeight, Zoom);
        corner = new Vector2(at.X - REACH, at.Y - REACH);

        return at.X >= area.X - REACH && at.X <= area.X + Width + REACH
            && at.Y >= area.Y - REACH && at.Y <= area.Y + Height + REACH;
    }

    private void AddName(string name, Vector2 corner, bool isShownAlways)
    {
        var foot = new Point((int)corner.X + (MapPlaceIcons.SIZE >> 1), (int)corner.Y);

        if (_showMarkerNames && isShownAlways)
            _pendingLabels.Add((name, foot));

        Point mouse = Mouse.Position;

        if (IsMouseOnMap && !_hoveredNames.Contains(name)
            && mouse.X >= corner.X && mouse.X < corner.X + MapPlaceIcons.SIZE
            && mouse.Y >= corner.Y && mouse.Y < corner.Y + MapPlaceIcons.SIZE)
        {
            _hoveredNames.Add(name);
            _hoverFoot = foot;
        }
    }

    // Icons can share a spot, so this names them all, the one on top first
    private string DescribeHovered()
    {
        bool isSame = _hoveredNames.Count == _describedNames.Count;

        for (int i = 0; isSame && i < _hoveredNames.Count; i++)
            isSame = _hoveredNames[i] == _describedNames[i];

        if (!isSame)
        {
            _describedNames.Clear();
            _describedNames.AddRange(_hoveredNames);
            _hoverLabel = string.Join('\n', Enumerable.Reverse(_hoveredNames));
        }

        return _hoverLabel;
    }

    /// <summary>Where the map is drawn in the window</summary>
    private readonly record struct MapArea(int X, int Y, int HalfWidth, int HalfHeight);
}
