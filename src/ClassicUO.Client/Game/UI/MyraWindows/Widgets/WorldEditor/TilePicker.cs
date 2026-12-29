// SPDX-License-Identifier: BSD-2-Clause

#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using ClassicUO.Assets;
using ClassicUO.Configuration;
using ClassicUO.Game.Managers.MapEditing;
using ClassicUO.Game.UI.MyraWindows.Widgets.ArtTexture;
using Microsoft.Xna.Framework;
using Myra.Graphics2D;
using Myra.Graphics2D.Brushes;
using Myra.Graphics2D.UI;

namespace ClassicUO.Game.UI.MyraWindows.Widgets.WorldEditor;

/// <summary>The world editor's list of tiles with their pictures: all of them by kind and name, the favourites, or the last used</summary>
public sealed class TilePicker : VerticalStackPanel
{
    private const int COLUMNS = 8;
    private const int ROWS = 4;
    private const int PAGE_SIZE = COLUMNS * ROWS;
    private const int CELL = 52;

    private static readonly SolidBrush _selectedBorder = new(Color.Gold);

    private readonly TileFavourites _favourites;
    private readonly IReadOnlyList<TileCategory> _categories = TileCategory.All();
    private readonly StaticTiles[] _tiles = Client.Game.UO.FileManager.TileData.StaticData;
    private readonly VerticalStackPanel _grid = new() { Spacing = 1 };
    private readonly MyraInputBox _search;
    private readonly MyraLabel _pageLabel = new(string.Empty, MyraLabel.TextStyle.P);
    private readonly MyraLabel _name = new(string.Empty, MyraLabel.TextStyle.P);
    private readonly MyraButton _favouriteButton;
    private readonly List<ToggleTextButton> _sourceButtons = [];

    private List<ushort> _shown = [];
    private Source _source = Source.All;
    private TileCategory _category;
    private ushort _selected;
    private int _page;

    /// <summary>Builds the list</summary>
    /// <param name="favourites">Where favourites and the last used tiles are kept</param>
    /// <param name="selected">The tile chosen at the start, or 0</param>
    public TilePicker(TileFavourites favourites, ushort selected)
    {
        _favourites = favourites;
        _category = _categories[0];
        _selected = selected;
        Spacing = 4;

        _search = new MyraInputBox { Width = 190, HintText = TazLang.Get("worldeditor_search", "Search by name or number") };
        _search.TextChangedByUser += (_, _) => Refill();

        _favouriteButton = new MyraButton(string.Empty, ToggleFavourite);

        Widgets.Add(BuildSourceRow());
        Widgets.Add(BuildSearchRow());
        Widgets.Add(_grid);
        Widgets.Add(BuildPageRow());
        Widgets.Add(new HorizontalStackPanel { Spacing = 6, Widgets = { _favouriteButton, _name } });

        Refill();
        ShowSelected();
    }

    /// <summary>Raised when the player clicks a tile</summary>
    public event Action<ushort>? Picked;

    private enum Source
    {
        All,
        Favourites,
        Recent
    }

    /// <summary>Marks a tile that was chosen elsewhere. The list stays where it is.</summary>
    /// <param name="graphic">The tile</param>
    public void Select(ushort graphic)
    {
        if (_selected == graphic)
            return;

        _selected = graphic;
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
            Refill();
        }) { SpringLoaded = true, IsToggled = source == _source };

        MarkChosen(button);
        _sourceButtons.Add(button);
        row.Widgets.Add(button);
    }

    private HorizontalStackPanel BuildSearchRow()
    {
        var kinds = new ComboView { MinWidth = 150, VerticalAlignment = VerticalAlignment.Center };

        foreach (TileCategory category in _categories)
            kinds.ListView.Widgets.Add(new Label { Text = category.Name });

        kinds.ListView.SelectedIndex = 0;
        kinds.ListView.SelectedIndexChanged += (_, _) =>
        {
            _category = _categories[kinds.ListView.SelectedIndex ?? 0];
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
            for (int graphic = 1; graphic < Math.Min(_tiles.Length, ushort.MaxValue); graphic++)
                AddIfWanted((ushort)graphic, search);
        }
        else
        {
            foreach (ushort graphic in _source == Source.Favourites ? _favourites.Favourites : _favourites.Recent)
                AddIfWanted(graphic, search);
        }

        GoTo(0);
    }

    private void AddIfWanted(ushort graphic, string search)
    {
        if (graphic < _tiles.Length && _category.Includes(_tiles[graphic]) && Matches(graphic, _tiles[graphic].Name, search)
            && Client.Game.UO.FileManager.Arts.File.GetValidRefEntry(graphic + 0x4000).Length > 0)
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
        int pages = Math.Max(1, (_shown.Count + PAGE_SIZE - 1) / PAGE_SIZE);
        _page = Math.Clamp(_page, 0, pages - 1);
        _pageLabel.Text = TazLang.GetEx("worldeditor_page", "Page {0} of {1}", [(_page + 1).ToString(), pages.ToString()]);
        _grid.Widgets.Clear();

        for (int row = 0; row < ROWS; row++)
        {
            var cells = new HorizontalStackPanel { Spacing = 1 };

            for (int column = 0; column < COLUMNS; column++)
            {
                int index = _page * PAGE_SIZE + row * COLUMNS + column;
                cells.Widgets.Add(index < _shown.Count ? BuildCell(_shown[index]) : new Panel { Width = CELL, Height = CELL });
            }

            _grid.Widgets.Add(cells);
        }
    }

    private Panel BuildCell(ushort graphic)
    {
        var cell = new Panel { Width = CELL, Height = CELL, BorderThickness = new Thickness(1), Tooltip = Describe(graphic) };

        if (graphic == _selected)
            cell.Border = _selectedBorder;

        cell.Widgets.Add(new MyraArtTexture(graphic, maxSize: CELL - 4)
        {
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center
        });

        cell.TouchDown += (_, _) =>
        {
            Select(graphic);
            Picked?.Invoke(graphic);
        };

        return cell;
    }

    private void ToggleFavourite()
    {
        if (_selected == 0)
            return;

        _favourites.Toggle(_selected);
        ShowSelected();

        if (_source == Source.Favourites)
            Refill();
    }

    private void ShowSelected()
    {
        bool isFavourite = false;

        foreach (ushort graphic in _favourites.Favourites)
            isFavourite |= graphic == _selected;

        _favouriteButton.Enabled = _selected != 0;
        _favouriteButton.Text = isFavourite
            ? TazLang.Get("worldeditor_unfavourite", "Remove from favourites")
            : TazLang.Get("worldeditor_favourite", "Add to favourites");
        _name.Text = _selected == 0 ? TazLang.Get("worldeditor_notile", "No tile chosen") : Describe(_selected);
    }

    /// <summary>A tile's name and number, for the player</summary>
    /// <param name="graphic">The tile</param>
    /// <returns>For example "wooden chair (0x0B57)"</returns>
    internal static string Describe(ushort graphic)
    {
        StaticTiles[] tiles = Client.Game.UO.FileManager.TileData.StaticData;
        string? name = graphic < tiles.Length ? tiles[graphic].Name : null;

        return $"{(string.IsNullOrWhiteSpace(name) ? TazLang.Get("worldeditor_noname", "no name") : name)} (0x{graphic:X4})";
    }
}
