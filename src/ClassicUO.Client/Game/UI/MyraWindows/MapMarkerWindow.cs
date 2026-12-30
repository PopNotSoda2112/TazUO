#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using ClassicUO.Configuration;
using ClassicUO.Game.Managers;
using ClassicUO.Game.UI.Controls;
using ClassicUO.Game.UI.Gumps;
using ClassicUO.Game.UI.MyraWindows.Widgets;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using Myra.Graphics2D;
using Myra.Graphics2D.Brushes;
using Myra.Graphics2D.TextureAtlases;
using Myra.Graphics2D.UI;
using static ClassicUO.Game.UI.Gumps.WorldMapGump;

namespace ClassicUO.Game.UI.MyraWindows;

/// <summary>Where the player writes and changes a marker of the world map: its name, note, icon, colour and position</summary>
public sealed class MapMarkerWindow : MyraControl
{
    private const int FIELD_WIDTH = 300;
    private const int NOTE_HEIGHT = 64;
    private const int NUMBER_WIDTH = 70;
    private const int ICON_SIZE = 28;
    private const int ICONS_PER_ROW = 8;

    private static readonly string[] _colors = ["none", "red", "orange", "yellow", "green", "blue", "purple", "white", "black"];
    private static readonly Color _chosenColor = Color.Gold;

    private readonly WMapMarker _original;
    private readonly Func<WMapMarker, bool> _save;
    private readonly MyraInputBox _name;
    private readonly MyraInputBox _note;
    private readonly MyraInputBox _x;
    private readonly MyraInputBox _y;
    private readonly MyraInputBox _map;
    private readonly MyraLabel _problem;
    private readonly VerticalStackPanel _icons = new() { Spacing = 2 };
    private readonly HorizontalStackPanel _swatches = new() { Spacing = 2 };
    private string _icon;
    private string _color;

    private MapMarkerWindow(string title, WMapMarker marker, Func<WMapMarker, bool> save) : base(title)
    {
        _original = marker;
        _save = save;
        _icon = marker.MarkerIconName ?? string.Empty;
        _color = marker.ColorName ?? _colors[0];

        _name = new MyraInputBox { Text = marker.Name, Width = FIELD_WIDTH, HintText = TazLang.Get("map_marker_name_hint") };
        _name.KeyDown += (_, e) =>
        {
            if (e.Data == Keys.Enter)
                Save();
        };
        _note = new MyraInputBox
        {
            Text = marker.Note,
            Width = FIELD_WIDTH,
            Height = NOTE_HEIGHT,
            Multiline = true,
            Wrap = true,
            HintText = TazLang.Get("map_marker_note_hint")
        };
        _x = NumberBox(marker.X);
        _y = NumberBox(marker.Y);
        _map = NumberBox(marker.MapId);
        _problem = new MyraLabel(string.Empty, MyraLabel.TextStyle.P) { TextColor = Color.OrangeRed };

        ShowIcons();
        ShowColors();
        SetRootContent(BuildLayout());
        CenterInViewPort();
        UIManager.Add(this);
        BringOnTop();
        UIManager.KeyboardFocusControl = this;
        _name.SetKeyboardFocus();
    }

    /// <summary>Opens the window, in place of one that is open</summary>
    /// <param name="title">The window's title</param>
    /// <param name="marker">The marker to start from, which isn't changed</param>
    /// <param name="save">Gets a new marker with the changes, and says whether it was saved. The window closes if so.</param>
    public static void Show(string title, WMapMarker marker, Func<WMapMarker, bool> save)
    {
        CloseOpen();
        _ = new MapMarkerWindow(title, marker, save);
    }

    /// <summary>Closes the window, if it is open</summary>
    public static void CloseOpen() => UIManager.GetGump<MapMarkerWindow>()?.Dispose();

    private VerticalStackPanel BuildLayout()
    {
        var position = new HorizontalStackPanel { Spacing = 4 };
        position.Widgets.Add(_x);
        position.Widgets.Add(_y);
        position.Widgets.Add(new MyraLabel(TazLang.Get("map_marker_map"), MyraLabel.TextStyle.P));
        position.Widgets.Add(_map);

        var buttons = new HorizontalStackPanel { Spacing = 8, HorizontalAlignment = HorizontalAlignment.Right };
        buttons.Widgets.Add(new MyraButton(TazLang.Get("map_marker_save"), Save));
        buttons.Widgets.Add(new MyraButton(TazLang.Get("cancel"), Dispose));

        var layout = new VerticalStackPanel { Spacing = 6, Padding = new Thickness(8) };
        AddField(layout, "map_marker_name", _name);
        AddField(layout, "map_marker_note", _note);
        AddField(layout, "map_marker_icon", _icons);
        AddField(layout, "map_marker_color", _swatches);
        AddField(layout, "map_marker_position", position);
        layout.Widgets.Add(_problem);
        layout.Widgets.Add(buttons);

        return layout;
    }

    private static void AddField(VerticalStackPanel layout, string label, Widget field)
    {
        var row = new HorizontalStackPanel { Spacing = 4 };
        row.Widgets.Add(new MyraLabel(TazLang.Get(label), MyraLabel.TextStyle.P) { Width = 80, VerticalAlignment = VerticalAlignment.Top });
        row.Widgets.Add(field);
        layout.Widgets.Add(row);
    }

    private static MyraInputBox NumberBox(int number) =>
        new() { Text = number.ToString(), Width = NUMBER_WIDTH, InputFilter = MyraInputBox.DigitInputFilter };

    // Ours first, then the ones in the player's icon folder
    private void ShowIcons()
    {
        _icons.Widgets.Clear();
        IEnumerable<string> names = MapPlaceIcons.Pins.Concat(_markerIcons.Keys.Order(StringComparer.OrdinalIgnoreCase));

        foreach (string[] line in names.Chunk(ICONS_PER_ROW))
        {
            var row = new HorizontalStackPanel { Spacing = 2 };

            foreach (string name in line)
                row.Widgets.Add(ChoiceButton(IconPicture(name), IsChosenIcon(name), () => ChooseIcon(name)));

            _icons.Widgets.Add(row);
        }
    }

    private bool IsChosenIcon(string name) =>
        name == _icon || (name.Length == 0 && !_markerIcons.ContainsKey(_icon) && !MapPlaceIcons.Pins.Contains(_icon));

    private void ChooseIcon(string name)
    {
        _icon = name;
        Refresh();
    }

    private void ShowColors()
    {
        _swatches.Widgets.Clear();

        foreach (string name in _colors)
        {
            string color = name;
            Image disc = Picture(MapPlaceIcons.MarkerDisc);
            disc.Color = MapPlaceIcons.DiscColor(GetColor(name));
            _swatches.Widgets.Add(ChoiceButton(disc, name == _color, () =>
            {
                _color = color;
                Refresh();
            }));
        }
    }

    // The click that asks for this is still running through the widgets that it replaces
    private void Refresh() => _deferredActions.Enqueue(() =>
    {
        ShowIcons();
        ShowColors();
    });

    private Widget IconPicture(string name)
    {
        if (!MapPlaceIcons.IsPin(name))
            return Picture(_markerIcons[name]);

        var picture = new Panel();
        Image disc = Picture(MapPlaceIcons.MarkerDisc);
        disc.Color = MapPlaceIcons.DiscColor(GetColor(_color));
        picture.Widgets.Add(disc);
        picture.Widgets.Add(Picture(MapPlaceIcons.GetPin(name)));

        return picture;
    }

    private static Image Picture(Texture2D texture) => new()
    {
        Renderable = new TextureRegion(texture),
        Width = MapPlaceIcons.SIZE,
        Height = MapPlaceIcons.SIZE,
        HorizontalAlignment = HorizontalAlignment.Center,
        VerticalAlignment = VerticalAlignment.Center
    };

    private static BasicButton ChoiceButton(Widget picture, bool isChosen, Action onClick) => new(onClick)
    {
        Width = ICON_SIZE,
        Height = ICON_SIZE,
        Padding = new Thickness(0),
        Content = picture,
        Border = new SolidBrush(isChosen ? _chosenColor : Color.Transparent),
        BorderThickness = new Thickness(2)
    };

    private void Save()
    {
        if (IsClosing)
            return;

        string name = MapMarkerLine.CleanName(_name.Text ?? string.Empty);

        if (name.Length == 0)
        {
            _problem.Text = TazLang.Get("map_marker_needs_name");

            return;
        }

        if (!TryReadPosition(out int x, out int y, out int map))
        {
            _problem.Text = TazLang.Get("map_marker_off_map");

            return;
        }

        var made = new WMapMarker
        {
            Name = name,
            Note = MapMarkerLine.CleanNote(_note.Text ?? string.Empty),
            X = x,
            Y = y,
            MapId = map,
            ColorName = _color,
            Color = GetColor(_color),
            MarkerIconName = _icon,
            MarkerIcon = _markerIcons.GetValueOrDefault(_icon),
            ZoomIndex = _original.ZoomIndex
        };

        if (_save(made))
            Dispose();
        else
            _problem.Text = TazLang.Get("map_marker_save_failed");
    }

    private bool TryReadPosition(out int x, out int y, out int map)
    {
        int[,] sizes = Client.Game.UO.FileManager.Maps.MapsDefaultSize;
        y = map = 0;

        return int.TryParse(_x.Text, out x) && int.TryParse(_y.Text, out y) && int.TryParse(_map.Text, out map)
            && map >= 0 && map < sizes.GetLength(0) && x >= 0 && y >= 0 && x < sizes[map, 0] && y < sizes[map, 1];
    }
}
