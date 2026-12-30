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

    private readonly MapLabels _labels = new();
    private readonly List<(string Name, Point Foot)> _pendingLabels = [];
    private readonly List<string> _hoveredNames = [];
    private readonly List<string> _describedNames = [];
    private Point _hoverFoot;
    private string _hoverLabel = string.Empty;
    private MapFilterPanel? _filterPanel;
    private bool _replacedFilesDropped;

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

    private void BuildFilterPanel()
    {
        bool isOpen = _filterPanel?.IsOpen ?? false;
        _filterPanel?.Dispose();
        Add(_filterPanel = new MapFilterPanel(this, PANEL_Y, isOpen) { X = PANEL_X, IsVisible = World.MapPlaces.IsSupported });
        LayOutFilterPanel();
    }

    private void LayOutFilterPanel() => _filterPanel?.FitInto(Height - PANEL_BOTTOM, PANEL_X);

    private void UpdatePlaces()
    {
        bool isSupported = World.MapPlaces.IsSupported;

        if (_filterPanel != null)
            _filterPanel.IsVisible = isSupported;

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

        DrawDiscoveredPlaces(batcher, area);
        DrawUserMarkers(batcher, area);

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

            foreach (MapPlaceSpot spot in place.Spots)
            {
                if (spot.Map != _map.Index || !TryPlaceIcon(spot.X, spot.Y, area, out Vector2 corner))
                    continue;

                batcher.Draw(icon, corner, hue);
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

            if (marker.MarkerIcon is { IsDisposed: false } chosen)
            {
                var offset = new Vector2((MapPlaceIcons.SIZE - chosen.Width) >> 1, (MapPlaceIcons.SIZE - chosen.Height) >> 1);
                batcher.Draw(chosen, corner + offset, ShaderHueTranslator.GetHueVector(0));
            }
            else
            {
                Color color = marker.Color == Color.Transparent ? Color.Gold : marker.Color;
                batcher.Draw(MapPlaceIcons.MarkerDisc, corner, null, color, 0f, Vector2.One, 0f);
                batcher.Draw(MapPlaceIcons.MarkerFlag, corner, ShaderHueTranslator.GetHueVector(0));
            }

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

        if (UIManager.MouseOverControl == this && !_hoveredNames.Contains(name)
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
