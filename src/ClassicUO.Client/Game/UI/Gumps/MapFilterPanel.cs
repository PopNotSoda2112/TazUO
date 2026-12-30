#nullable enable
using System;
using ClassicUO.Assets;
using ClassicUO.Configuration;
using ClassicUO.Game.Managers;
using ClassicUO.Game.UI.Controls;
using ClassicUO.Input;
using ClassicUO.Renderer;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace ClassicUO.Game.UI.Gumps;

/// <summary>The world map's filters: a button that opens a list of what the map can show, with a switch for each</summary>
internal sealed class MapFilterPanel : Control
{
    private const int BUTTON_SIZE = 24;
    private const int GAP = 4;
    private const int LIST_WIDTH = 236;
    private const int PADDING = 5;

    private static readonly (MapFilters Filter, MapPlaceKind Icon, string Text)[] _filters =
    [
        (MapFilters.Towns, MapPlaceKind.Town, "map_filter_towns"),
        (MapFilters.Dungeons, MapPlaceKind.Dungeon, "map_filter_dungeons"),
        (MapFilters.Caves, MapPlaceKind.Cave, "map_filter_caves"),
        (MapFilters.Sights, MapPlaceKind.Sight, "map_filter_sights"),
        (MapFilters.Services, MapPlaceKind.Bank, "map_filter_services"),
        (MapFilters.Travel, MapPlaceKind.Moongate, "map_filter_travel"),
        (MapFilters.Unexplored, MapPlaceKind.Unknown, "map_filter_unexplored")
    ];

    private readonly WorldMapGump _map;
    private readonly int _buttonTop;
    private readonly MapFilterButton _button;
    private readonly AlphaBlendControl _background = new(0.75f);
    private readonly ScrollArea _list;
    private readonly int _fullHeight;

    /// <summary>Whether the list is open</summary>
    public bool IsOpen { get; private set; }

    /// <summary>Makes the panel, to be placed on the map</summary>
    /// <param name="map">The world map it filters</param>
    /// <param name="buttonTop">Where the button goes, from the top of the map</param>
    /// <param name="isOpen">Whether the list starts open</param>
    public MapFilterPanel(WorldMapGump map, int buttonTop, bool isOpen)
    {
        _map = map;
        _buttonTop = buttonTop;
        IsOpen = isOpen;
        AcceptMouseInput = false;
        WantUpdateSize = false;

        _button = new MapFilterButton(BUTTON_SIZE, Toggle);
        _button.SetTooltip(TazLang.Get("map_filter_tooltip"));
        Add(_button);

        _background.X = BUTTON_SIZE + GAP;
        _background.Width = LIST_WIDTH;
        Add(_background);

        _list = new ScrollArea(_background.X + PADDING, 0, LIST_WIDTH - PADDING, 0, true)
        {
            ScrollStep = MapFilterRow.HEIGHT
        };
        Add(_list);

        int rows = 0;
        AddRow(ref rows, CreateEverythingRow());

        foreach ((MapFilters filter, MapPlaceKind icon, string text) in _filters)
            AddRow(ref rows, CreateFilterRow(filter, icon, text));

        AddRow(ref rows, new MapFilterRow(
            MapPlaceIcons.Mine,
            TazLang.Get("map_filter_mine"),
            () => _map.ShowsUserMarkers,
            () => _map.ShowsUserMarkers = !_map.ShowsUserMarkers,
            static () => WorldMapGump.UserMarkerCount.ToString()
        ));

        AddRow(ref rows, new MapFilterRow(
            MapPlaceIcons.Names,
            TazLang.Get("map_filter_names"),
            () => _map.ShowsNames,
            () => _map.ShowsNames = !_map.ShowsNames,
            static () => string.Empty
        ));
        AddRow(ref rows, new MapFilterStepper(TazLang.Get("map_filter_font"), static () => MapLabels.Font, MapLabels.StepFont));
        AddRow(ref rows, new MapFilterStepper(
            TazLang.Get("map_filter_font_size"),
            static () => MapLabels.Size.ToString(),
            static step => MapLabels.Size += step
        ));

        _fullHeight = rows * MapFilterRow.HEIGHT + PADDING * 2;
        ShowList();
    }

    /// <summary>Fits the panel to the map; a list that doesn't fit beside the button moves up, then scrolls</summary>
    /// <param name="bottom">The lowest it may reach, from the top of the map</param>
    /// <param name="top">The highest it may reach</param>
    public void FitInto(int bottom, int top)
    {
        int height = Math.Clamp(bottom - top, MapFilterRow.HEIGHT + PADDING * 2, _fullHeight);

        // Clicks only reach children inside this control, so it moves and the button stays where it was
        Y = Math.Clamp(bottom - height, Math.Min(top, _buttonTop), _buttonTop);
        _button.Y = _buttonTop - Y;
        _background.Height = height;
        _list.Y = PADDING;
        _list.SetHeight(height - PADDING * 2);
        Width = BUTTON_SIZE + GAP + LIST_WIDTH;
        Height = Math.Max(_button.Y + BUTTON_SIZE, height);
    }

    /// <summary>Keeps clicks on the panel from reaching the map, which would drag or lock</summary>
    public override void OnMouseDown(int x, int y, MouseButtonType button)
    {
        if (button != MouseButtonType.Left)
            base.OnMouseDown(x, y, button);
    }

    /// <inheritdoc cref="OnMouseDown"/>
    public override void OnMouseUp(int x, int y, MouseButtonType button)
    {
        if (button != MouseButtonType.Left)
            base.OnMouseUp(x, y, button);
    }

    /// <inheritdoc cref="OnMouseDown"/>
    public override bool OnMouseDoubleClick(int x, int y, MouseButtonType button) => true;

    private void Toggle()
    {
        IsOpen = !IsOpen;
        ShowList();
    }

    private void ShowList() => _background.IsVisible = _list.IsVisible = IsOpen;

    private void AddRow(ref int rows, Control row)
    {
        row.Y = rows++ * MapFilterRow.HEIGHT;
        row.Width = LIST_WIDTH - PADDING - ScrollArea.SCROLLBAR_WIDTH;
        _list.Add(row);
    }

    private MapFilterRow CreateEverythingRow() => new(
        MapPlaceIcons.Filters,
        TazLang.Get("map_filter_everything"),
        () => WorldMapGump.HiddenPlaces == MapFilters.None && _map.ShowsUserMarkers,
        () =>
        {
            bool isEverythingShown = WorldMapGump.HiddenPlaces == MapFilters.None && _map.ShowsUserMarkers;
            WorldMapGump.HiddenPlaces = isEverythingShown ? MapFilters.All : MapFilters.None;
            _map.ShowsUserMarkers = !isEverythingShown;
        },
        static () => string.Empty
    );

    private MapFilterRow CreateFilterRow(MapFilters filter, MapPlaceKind icon, string text) => new(
        MapPlaceIcons.Get(icon),
        TazLang.Get(text),
        () => (WorldMapGump.HiddenPlaces & filter) == 0,
        () => WorldMapGump.HiddenPlaces ^= filter,
        () =>
        {
            MapPlaces places = _map.World.MapPlaces;
            int all = places.CountAll(filter);

            return all > 0 ? $"{places.CountKnown(filter)}/{all}" : places.CountKnown(filter).ToString();
        }
    );
}
