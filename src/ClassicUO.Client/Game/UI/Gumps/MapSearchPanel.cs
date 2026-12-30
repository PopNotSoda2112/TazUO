#nullable enable
using System;
using System.Collections.Generic;
using ClassicUO.Configuration;
using ClassicUO.Game.Managers;
using ClassicUO.Game.UI.Controls;

namespace ClassicUO.Game.UI.Gumps;

/// <summary>The world map's search: a button that opens a text box, with what it finds below</summary>
internal sealed class MapSearchPanel : MapDropPanel
{
    private const int LIST_WIDTH = 320;
    private const int FIELD_HEIGHT = 24;
    private const int TEXT_SIZE = 16;
    private const int MAX_LENGTH = 40;
    private const int MAX_RESULTS = 50;

    private readonly WorldMapGump _map;
    private readonly TTFTextInputField _field;
    private readonly List<MapSearchRow> _rows = [];
    private List<MapTarget> _results = [];

    /// <inheritdoc/>
    protected override int RowsHeight => _rows.Count * MapFilterRow.HEIGHT;

    /// <summary>Makes the panel, to be placed on the map</summary>
    /// <param name="map">The world map it searches</param>
    /// <param name="buttonTop">Where the button goes, from the top of the map</param>
    public MapSearchPanel(WorldMapGump map, int buttonTop)
        : base(MapPlaceIcons.Search, TazLang.Get("map_search_tooltip"), buttonTop, LIST_WIDTH, FIELD_HEIGHT + PADDING)
    {
        _map = map;
        int width = LIST_WIDTH - PADDING * 2;
        _field = new TTFTextInputField(width, FIELD_HEIGHT, width - 8, MAX_LENGTH, convertHtmlColors: false, fontSize: TEXT_SIZE)
        {
            X = ListX,
            Y = HeaderY,
            IsVisible = false
        };
        _field.SetPlaceholder(TazLang.Get("map_search_hint"));
        _field.TextChanged += (_, _) => ShowResults();
        _field.EnterPressed += (_, _) => GoToFirst();
        Add(_field);
    }

    /// <inheritdoc/>
    protected override void OnOpenChanged()
    {
        _field.IsVisible = IsOpen;

        if (IsOpen)
        {
            ShowResults();
            _field.SetFocus();
        }
        else if (_field.TextBox.HasKeyboardFocus)
        {
            UIManager.KeyboardFocusControl = null;
        }
    }

    /// <summary>Searches again, after the markers changed</summary>
    public void Refresh()
    {
        if (IsOpen)
            ShowResults();
    }

    /// <summary>Reads typed coordinates again, as they are on the map that is shown</summary>
    public void OnMapChanged()
    {
        if (_results is [{ Place: null, Marker: null, Mark: null }, ..])
            Refresh();
    }

    // An empty search lists the player's own markers
    private void ShowResults()
    {
        foreach (MapSearchRow row in _rows)
            row.Dispose();

        _rows.Clear();
        List.ResetScrollbarPosition();

        string text = _field.Text;
        bool isEmpty = string.IsNullOrWhiteSpace(text);
        _results = MapSearch.Find(text, _map.FindableTargets(isEmpty), MAX_RESULTS);

        if (!isEmpty && _map.TryParseLocation(text, out MapTarget? location))
            _results.Insert(0, location);

        foreach (MapTarget target in _results)
        {
            var row = new MapSearchRow(target, _map.GoTo) { Y = RowsHeight, Width = RowWidth };
            _rows.Add(row);
            List.Add(row);
        }

        Refit();
    }

    private void GoToFirst()
    {
        if (_results.Count > 0)
            _map.GoTo(_results[0]);
    }
}
