#nullable enable
using ClassicUO.Configuration;
using ClassicUO.Game.Managers;
using ClassicUO.Game.UI.Controls;

namespace ClassicUO.Game.UI.Gumps;

/// <summary>The world map's filters: a button that opens a list of what the map can show, with a switch for each</summary>
internal sealed class MapFilterPanel : MapDropPanel
{
    private const int LIST_WIDTH = 236;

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

    private static readonly (MapFilters Filter, MapMarkKind Icon, string Text)[] _markFilters =
    [
        (MapFilters.Homes, MapMarkKind.House, "map_filter_homes"),
        (MapFilters.Bodies, MapMarkKind.Body, "map_filter_bodies"),
        (MapFilters.Quests, MapMarkKind.Quest, "map_filter_quests"),
        (MapFilters.Treasure, MapMarkKind.Treasure, "map_filter_treasure"),
        (MapFilters.Party, MapMarkKind.Party, "map_filter_party")
    ];

    private readonly WorldMapGump _map;
    private readonly int _rows;

    /// <inheritdoc/>
    protected override int RowsHeight => _rows * MapFilterRow.HEIGHT;

    /// <summary>Makes the panel, to be placed on the map</summary>
    /// <param name="map">The world map it filters</param>
    /// <param name="buttonTop">Where the button goes, from the top of the map</param>
    public MapFilterPanel(WorldMapGump map, int buttonTop)
        : base(MapPlaceIcons.Filters, TazLang.Get("map_filter_tooltip"), buttonTop, LIST_WIDTH)
    {
        _map = map;

        int rows = 0;
        AddRow(ref rows, CreateEverythingRow());

        foreach ((MapFilters filter, MapPlaceKind icon, string text) in _filters)
            AddRow(ref rows, CreateFilterRow(filter, icon, text));

        foreach ((MapFilters filter, MapMarkKind icon, string text) in _markFilters)
            AddRow(ref rows, CreateMarkRow(filter, icon, text));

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

        _rows = rows;
    }

    private void AddRow(ref int rows, Control row)
    {
        row.Y = rows++ * MapFilterRow.HEIGHT;
        row.Width = RowWidth;
        List.Add(row);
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

    private MapFilterRow CreateMarkRow(MapFilters filter, MapMarkKind icon, string text) => new(
        MapPlaceIcons.Get(icon),
        TazLang.Get(text),
        () => (WorldMapGump.HiddenPlaces & filter) == 0,
        () => WorldMapGump.HiddenPlaces ^= filter,
        () => _map.World.MapMarks.Count(filter).ToString()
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
