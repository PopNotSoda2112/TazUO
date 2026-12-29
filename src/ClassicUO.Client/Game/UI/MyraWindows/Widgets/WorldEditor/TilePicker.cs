// SPDX-License-Identifier: BSD-2-Clause

#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using ClassicUO.Configuration;
using ClassicUO.Game.Managers.MapEditing;
using Microsoft.Xna.Framework;
using Myra.Graphics2D;
using Myra.Graphics2D.Brushes;
using Myra.Graphics2D.UI;

namespace ClassicUO.Game.UI.MyraWindows.Widgets.WorldEditor;

/// <summary>The world editor's list of tiles with their pictures: all of them by kind and name, the favourites, the last used, or the player's sets</summary>
public sealed class TilePicker : VerticalStackPanel
{
    private const int COLUMNS = 8;
    private const int ROWS = 4;

    // Leaves room for the buttons of the sets, so that the window stays as high
    private const int SET_ROWS = 3;
    private const int CELL = 52;

    private static readonly SolidBrush _selectedBorder = new(Color.Gold);

    private readonly TileCatalogue _tiles;
    private readonly TileList _favourites;
    private readonly VerticalStackPanel _grid = new() { Spacing = 1 };
    private readonly MyraInputBox _search;
    private readonly MyraLabel _pageLabel = new(string.Empty, MyraLabel.TextStyle.P);
    private readonly MyraLabel _name = new(string.Empty, MyraLabel.TextStyle.P);
    private readonly MyraButton _favouriteButton;
    private readonly MyraButton _setButton;
    private readonly TileSetBar _sets;
    private readonly HorizontalStackPanel _searchRow;
    private readonly List<ToggleTextButton> _sourceButtons = [];

    private List<ushort> _shown = [];
    private Source _source = Source.All;
    private TileCategory _category;
    private TileChoice _selected;
    private int _setsVersion;
    private int _page;

    /// <summary>Builds the list</summary>
    /// <param name="tiles">The tiles to choose from</param>
    /// <param name="favourites">Where favourites, the last used tiles and the sets are kept</param>
    /// <param name="selected">The tile or the set chosen at the start</param>
    public TilePicker(TileCatalogue tiles, TileList favourites, TileChoice selected)
    {
        _tiles = tiles;
        _favourites = favourites;
        _category = tiles.Categories[0];
        _selected = selected;
        Spacing = 4;

        _search = new MyraInputBox { Width = 190, HintText = TazLang.Get("worldeditor_search", "Search by name or number") };
        _search.TextChangedByUser += (_, _) => Refill();

        _favouriteButton = new MyraButton(string.Empty, ToggleFavourite);
        _setButton = new MyraButton(string.Empty, ToggleInSet);
        _setsVersion = favourites.SetsVersion;
        _sets = new TileSetBar(favourites) { Visible = false };
        _sets.Changed += OnSetsChanged;
        _sets.Used += set => Pick(new TileChoice(0, set));
        _searchRow = BuildSearchRow();

        Widgets.Add(BuildSourceRow());
        Widgets.Add(_searchRow);
        Widgets.Add(_sets);
        Widgets.Add(_grid);
        Widgets.Add(BuildPageRow());
        Widgets.Add(_name);
        Widgets.Add(new HorizontalStackPanel { Spacing = 6, Widgets = { _favouriteButton, _setButton } });

        Refill();
        ShowSelected();
    }

    /// <summary>Raised when the player clicks a tile, or chooses a whole set</summary>
    public event Action<TileChoice>? Picked;

    /// <summary>Raised when the player changes or deletes a set, which others may be showing</summary>
    public event Action? SetsChanged;

    private enum Source
    {
        All,
        Favourites,
        Recent,
        Sets
    }

    /// <summary>Marks what was chosen elsewhere. The list stays where it is.</summary>
    /// <param name="choice">The tile or the set</param>
    public void Select(TileChoice choice)
    {
        // Another list may have changed the sets
        if (_setsVersion != _favourites.SetsVersion)
        {
            _sets.Refill();
            _selected = choice;
            ShowSets();

            return;
        }

        if (_selected == choice)
            return;

        _selected = choice;
        ShowPage();
        ShowSelected();
    }

    /// <summary>Colours a button's text by whether it is pressed, which its frame alone hardly shows</summary>
    /// <param name="button">The button</param>
    internal static void MarkChosen(ToggleTextButton button)
    {
        if (button.Content is MyraLabel label)
            label.TextColor = button.IsToggled ? Color.Gold : Color.White;
    }

    private HorizontalStackPanel BuildSourceRow()
    {
        var row = new HorizontalStackPanel { Spacing = 2 };

        AddSource(row, Source.All, TazLang.Get("worldeditor_all", "All tiles"));
        AddSource(row, Source.Favourites, TazLang.Get("worldeditor_favourites", "Favourites"));
        AddSource(row, Source.Recent, TazLang.Get("worldeditor_recent", "Last used"));
        AddSource(row, Source.Sets, TazLang.Get("worldeditor_sets", "Tile sets"));

        return row;
    }

    private void AddSource(HorizontalStackPanel row, Source source, string text)
    {
        var button = new ToggleTextButton(text, pressed =>
        {
            foreach (ToggleTextButton other in _sourceButtons)
            {
                other.IsToggled = other == pressed;
                MarkChosen(other);
            }

            _source = source;
            _sets.Visible = source == Source.Sets;
            _searchRow.Visible = source != Source.Sets;
            Refill();
        }) { SpringLoaded = true, IsToggled = source == _source };

        MarkChosen(button);
        _sourceButtons.Add(button);
        row.Widgets.Add(button);
    }

    private HorizontalStackPanel BuildSearchRow()
    {
        var kinds = new ComboView { MinWidth = 150, VerticalAlignment = VerticalAlignment.Center };

        foreach (TileCategory category in _tiles.Categories)
            kinds.ListView.Widgets.Add(new Label { Text = category.Name });

        kinds.ListView.SelectedIndex = 0;
        kinds.ListView.SelectedIndexChanged += (_, _) =>
        {
            _category = _tiles.Categories[kinds.ListView.SelectedIndex ?? 0];
            Refill();
        };

        return new HorizontalStackPanel { Spacing = 6, Widgets = { _search, kinds } };
    }

    private HorizontalStackPanel BuildPageRow() => new()
    {
        Spacing = 6,
        Widgets =
        {
            new MyraButton("<<", () => GoTo(_page - 10)),
            new MyraButton("<", () => GoTo(_page - 1)),
            _pageLabel,
            new MyraButton(">", () => GoTo(_page + 1)),
            new MyraButton(">>", () => GoTo(_page + 10))
        }
    };

    private void GoTo(int page)
    {
        _page = page;
        ShowPage();
    }

    private void Refill()
    {
        string search = _search.Text?.Trim() ?? string.Empty;
        _shown = [];

        if (_source == Source.All)
        {
            for (int graphic = 1; graphic < _tiles.Count; graphic++)
                AddIfWanted((ushort)graphic, search);
        }
        else if (_source == Source.Sets)
            _shown.AddRange(_sets.Current?.Tiles ?? []);
        else
        {
            foreach (ushort graphic in _source == Source.Favourites ? _favourites.Favourites : _favourites.Recent)
                AddIfWanted(graphic, search);
        }

        GoTo(0);
    }

    private void AddIfWanted(ushort graphic, string search)
    {
        if (graphic < _tiles.Count && _category.Includes(graphic) && Matches(graphic, _tiles.NameOf(graphic), search) && _tiles.HasPicture(graphic))
            _shown.Add(graphic);
    }

    /// <summary>Whether a search finds a tile: by its number (decimal, or hexadecimal with 0x) or by every word being in its name</summary>
    /// <param name="graphic">The tile's number</param>
    /// <param name="name">Its name</param>
    /// <param name="search">What was typed. Nothing finds everything.</param>
    /// <returns>Whether it is found</returns>
    internal static bool Matches(ushort graphic, string? name, string search)
    {
        if (search.Length == 0)
            return true;

        if (search.StartsWith("0x", StringComparison.OrdinalIgnoreCase))
            return ushort.TryParse(search.AsSpan(2), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out ushort hex) && hex == graphic;

        if (ushort.TryParse(search, NumberStyles.None, CultureInfo.InvariantCulture, out ushort number))
            return number == graphic;

        foreach (string word in search.Split(' ', StringSplitOptions.RemoveEmptyEntries))
        {
            if (name?.Contains(word, StringComparison.OrdinalIgnoreCase) != true)
                return false;
        }

        return true;
    }

    private void ShowPage()
    {
        int rows = _source == Source.Sets ? SET_ROWS : ROWS, pageSize = rows * COLUMNS;
        int pages = Math.Max(1, (_shown.Count + pageSize - 1) / pageSize);
        _page = Math.Clamp(_page, 0, pages - 1);
        _pageLabel.Text = TazLang.GetEx("worldeditor_page", "Page {0} of {1}", [(_page + 1).ToString(), pages.ToString()]);
        _grid.Widgets.Clear();

        for (int row = 0; row < rows; row++)
        {
            var cells = new HorizontalStackPanel { Spacing = 1 };

            for (int column = 0; column < COLUMNS; column++)
            {
                int index = _page * pageSize + row * COLUMNS + column;
                cells.Widgets.Add(index < _shown.Count ? BuildCell(_shown[index]) : new Panel { Width = CELL, Height = CELL });
            }

            _grid.Widgets.Add(cells);
        }
    }

    private Panel BuildCell(ushort graphic)
    {
        var cell = new Panel { Width = CELL, Height = CELL, BorderThickness = new Thickness(1), Tooltip = _tiles.Describe(graphic) };

        if (graphic == _selected)
            cell.Border = _selectedBorder;

        Widget picture = _tiles.Picture(graphic, CELL - 4);
        picture.HorizontalAlignment = HorizontalAlignment.Center;
        picture.VerticalAlignment = VerticalAlignment.Center;
        cell.Widgets.Add(picture);

        cell.TouchDown += (_, _) => Pick(graphic);

        return cell;
    }

    private void Pick(TileChoice choice)
    {
        Select(choice);
        Picked?.Invoke(choice);
    }

    private void ToggleInSet()
    {
        if (_sets.Current is not { } set || _selected.Graphic == 0)
            return;

        _favourites.ToggleInSet(set, _selected.Graphic);
        _sets.Refill();
        OnSetsChanged();
    }

    private void OnSetsChanged()
    {
        ShowSets();
        SetsChanged?.Invoke();
    }

    // Stays on the page, so that several tiles can be taken out one after another
    private void ShowSets()
    {
        _setsVersion = _favourites.SetsVersion;

        if (_source == Source.Sets)
        {
            int page = _page;
            Refill();
            GoTo(page);
        }

        ShowSelected();
    }

    private void ToggleFavourite()
    {
        if (_selected.Graphic == 0)
            return;

        _favourites.Toggle(_selected.Graphic);
        ShowSelected();

        if (_source == Source.Favourites)
            Refill();
    }

    private void ShowSelected()
    {
        bool isFavourite = false;

        foreach (ushort graphic in _favourites.Favourites)
            isFavourite |= graphic == _selected.Graphic;

        _favouriteButton.Text = isFavourite
            ? TazLang.Get("worldeditor_unfavourite", "Remove from favourites")
            : TazLang.Get("worldeditor_favourite", "Add to favourites");
        // A new text would make it look usable again
        _favouriteButton.Enabled = _selected.Graphic != 0;
        _name.Text = _selected.IsEmpty ? TazLang.Get("worldeditor_notile", "No tile chosen") : _tiles.Describe(_selected);

        _setButton.Visible = _sets.Current != null;
        _setButton.Text = _sets.Current is not { } set ? string.Empty
            : set.Tiles.Contains(_selected.Graphic)
                ? TazLang.GetEx("worldeditor_set_takeout", "Take out of \"{0}\"", [set.Name])
                : TazLang.GetEx("worldeditor_set_add", "Add to \"{0}\"", [set.Name]);
        _setButton.Enabled = _selected.Graphic != 0;
        _sets.Mark(_selected);
    }
}
