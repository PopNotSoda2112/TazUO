#nullable enable
using System;
using ClassicUO.Configuration;
using ClassicUO.Game.Managers.MapEditing;
using Microsoft.Xna.Framework.Graphics;
using Myra.Graphics2D.TextureAtlases;
using Myra.Graphics2D.UI;

namespace ClassicUO.Game.UI.MyraWindows.Widgets.WorldEditor;

/// <summary>The part of the world editor's window that shapes an area after a picture</summary>
public sealed class HeightMapPanel : VerticalStackPanel
{
    private const int NUMBER_WIDTH = 60;
    private const int PICTURE_SIZE = 96;
    private const int LIST_HEIGHT = 114;

    private readonly MapEditor _editor;
    private readonly HeightMapSettings _settings;
    private readonly GroundTiles _tiles = new();
    private readonly VerticalStackPanel _list = new() { Spacing = 2 };
    private readonly Image _picture = new() { Width = PICTURE_SIZE, Height = PICTURE_SIZE };
    private readonly MyraLabel _name = new(string.Empty, MyraLabel.TextStyle.P);
    private readonly IntegerInputBox _black;
    private readonly IntegerInputBox _white;
    private readonly VerticalStackPanel _paint = new() { Spacing = 4 };
    private readonly TileSlot[] _slots;
    private readonly GroundPicker _grounds = new();

    private HeightMap? _shown;
    private Texture2D? _texture;
    // None at first, so that the first click on a square doesn't empty it
    private int _active = -1;

    /// <summary>Builds the panel</summary>
    /// <param name="editor">What it sets and works with</param>
    public HeightMapPanel(MapEditor editor)
    {
        _editor = editor;
        _settings = editor.Area.Settings.HeightMap;
        Spacing = 6;

        _black = Number(sbyte.MinValue, sbyte.MaxValue, _settings.Black, value => _settings.Black = value);
        _white = Number(sbyte.MinValue, sbyte.MaxValue, _settings.White, value => _settings.White = value);
        _slots = new TileSlot[_settings.Bands.Length];
        _grounds.Picked += Choose;
        BuildPaint();

        Widgets.Add(new ScrollViewer { Content = _list, Height = LIST_HEIGHT });
        var files = new HorizontalStackPanel
        {
            Spacing = 2,
            Widgets =
            {
                new MyraButton(TazLang.Get("worldeditor_heightmap_folder"), HeightMapFiles.OpenFolder),
                new MyraButton(TazLang.Get("worldeditor_heightmap_refill"), Refill)
            }
        };
        Widgets.Add(new HorizontalStackPanel
        {
            Spacing = 8,
            Widgets = { _picture, new VerticalStackPanel { Spacing = 8, Widgets = { files, _name } } }
        });
        Widgets.Add(new HorizontalStackPanel { Spacing = 8, Widgets = { Text("worldeditor_heightmap_black"), _black, Text("worldeditor_heightmap_white"), _white } });
        Widgets.Add(new HorizontalStackPanel
        {
            Spacing = 8,
            Widgets = { Text("worldeditor_heightmap_edge"), Number(0, HeightMapSettings.MAX_EDGE, _settings.Edge, value => _settings.Edge = value) }
        });
        Widgets.Add(Check("worldeditor_movesobjects", _settings.MovesObjects, value => _settings.MovesObjects = value));
        Widgets.Add(Check("worldeditor_heightmap_paint", _settings.Paints, value =>
        {
            _settings.Paints = value;
            Refresh();
        }));
        Widgets.Add(_paint);
        Widgets.Add(new HorizontalStackPanel
        {
            Spacing = 2,
            Widgets =
            {
                new MyraButton(TazLang.Get("worldeditor_heightmap_do"), () => _editor.Do(_editor.Area.ApplyHeightMap)),
                new MyraButton(TazLang.Get("worldeditor_heightmap_save"), Save)
            }
        });
        Refill();
    }

    /// <summary>Shows how the editor is set now</summary>
    public void Refresh()
    {
        _paint.Visible = _settings.Paints;

        for (int i = 0; i < _slots.Length; i++)
            _slots[i].Show(_tiles, _settings.Bands[i].Ground is { } ground ? GroundBorders.Default.Grounds[ground].Tiles[0] : default, i == _active);

        _grounds.Select(_active < 0 ? null : _settings.Bands[_active].Ground, true);
        _name.Text = _settings.Picture is { } picture
            ? TazLang.GetEx("worldeditor_heightmap_size", "{0}\n{1} x {2}", [_settings.Name, picture.Width.ToString(), picture.Height.ToString()])
            : TazLang.Get("worldeditor_heightmap_none");
        ShowPicture();
    }

    /// <summary>Frees the picture. The window calls this when it closes.</summary>
    public void Detach()
    {
        _picture.Renderable = null;
        _texture?.Dispose();
        _texture = null;
        _shown = null;
    }

    private void Refill()
    {
        _list.Widgets.Clear();

        foreach (string name in HeightMapFiles.Names())
        {
            _list.Widgets.Add(new HorizontalStackPanel
            {
                Spacing = 6,
                Widgets =
                {
                    new MyraButton(TazLang.Get("worldeditor_template_use"), () => Load(name)),
                    new MyraLabel(name, MyraLabel.TextStyle.P) { VerticalAlignment = VerticalAlignment.Center }
                }
            });
        }

        if (_list.Widgets.Count == 0)
            _list.Widgets.Add(Text("worldeditor_heightmap_empty"));
    }

    private void BuildPaint()
    {
        var row = new HorizontalStackPanel { Spacing = 10 };

        for (int i = 0; i < _slots.Length; i++)
        {
            int index = i;
            GroundBand band = _settings.Bands[i];
            _slots[i] = new TileSlot(() => Click(index));
            row.Widgets.Add(new VerticalStackPanel
            {
                Spacing = 2,
                Widgets = { _slots[i], Number(sbyte.MinValue, sbyte.MaxValue, band.Top, value => band.Top = value) }
            });
        }

        _paint.Widgets.Add(Text("worldeditor_heightmap_bands"));
        _paint.Widgets.Add(row);
        _paint.Widgets.Add(_grounds);
    }

    private void Click(int band)
    {
        if (_active == band)
            _settings.Bands[band].Ground = null;

        _active = band;
        Refresh();
    }

    private void Choose(int ground)
    {
        _active = Math.Max(0, _active);
        _settings.Bands[_active].Ground = ground;
        Refresh();
    }

    private void Load(string name)
    {
        if (HeightMapFiles.Load(name) is not { } picture)
        {
            _editor.Say(TazLang.Get("worldeditor_heightmap_unreadable"));

            return;
        }

        _settings.Picture = picture;
        _settings.Name = name;
        _editor.Say(string.Empty);
    }

    private void Save()
    {
        float[] light = [];
        int low = 0, high = 0;

        if (!_editor.Do(() => _editor.Area.ReadHeights(out light, out low, out high)) || _editor.Area.Selection is not { } area)
            return;

        if (HeightMapFiles.Save(area.Width, area.Height, light) is not { } name)
        {
            _editor.Say(TazLang.Get("worldeditor_heightmap_notsaved"));

            return;
        }

        Refill();

        // So that shaping with it gives the same heights back
        Load(name);
        _black.Value = low;
        _white.Value = high;
        _editor.Say(TazLang.GetEx(
            "worldeditor_heightmap_saved",
            "Saved as {0}. Black is height {1}, white is {2}.",
            [name, low.ToString(), high.ToString()]
        ));
    }

    private void ShowPicture()
    {
        if (_settings.Picture == _shown)
            return;

        Detach();
        _shown = _settings.Picture;

        if (_shown == null)
            return;

        int longest = Math.Max(_shown.Width, _shown.Height);
        int width = Math.Max(1, _shown.Width * PICTURE_SIZE / longest), height = Math.Max(1, _shown.Height * PICTURE_SIZE / longest);
        _texture = HeightMapFiles.ToTexture(width, height, _shown.Fit(width, height));
        _picture.Renderable = new TextureRegion(_texture);
        _picture.Width = width;
        _picture.Height = height;
    }

    private static MyraLabel Text(string key) => new(TazLang.Get(key), MyraLabel.TextStyle.P);

    private static MyraCheckButton Check(string key, bool value, Action<bool> set) => MyraCheckButton.CreateWithCallback(value, set, TazLang.Get(key));

    private static IntegerInputBox Number(int least, int most, int value, Action<int> set)
    {
        var box = new IntegerInputBox { MinValue = least, MaxValue = most, Width = NUMBER_WIDTH, Value = value };
        box.ValueChanged += (_, args) => set(args.NewValue);

        return box;
    }
}
