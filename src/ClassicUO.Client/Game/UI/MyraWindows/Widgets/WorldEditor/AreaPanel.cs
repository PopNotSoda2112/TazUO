#nullable enable
using System;
using System.Collections.Generic;
using ClassicUO.Configuration;
using ClassicUO.Game.Managers.MapEditing;
using Myra.Graphics2D.UI;

namespace ClassicUO.Game.UI.MyraWindows.Widgets.WorldEditor;

/// <summary>The part of the world editor's window for areas: what is chosen, and the settings and buttons of the tool in use</summary>
public sealed class AreaPanel : VerticalStackPanel
{
    private const int NUMBER_WIDTH = 60;
    private const int MAX_SCATTERED = 8;
    private const int MAX_SPACING = 20;

    private readonly MapEditor _editor;
    private readonly AreaSettings _settings;
    private readonly TileList _kept;
    private readonly ObjectTiles _objects = new();
    private readonly GroundTiles _grounds = new();
    private readonly TilePicker _objectPicker;
    private readonly TilePicker _tilePicker;
    private readonly GroundPicker _groundPicker = new();
    private readonly MyraLabel _chosen = new(string.Empty, MyraLabel.TextStyle.P);
    private readonly MyraLabel _lift = new(string.Empty, MyraLabel.TextStyle.P);
    private readonly Dictionary<MapEditorTool, VerticalStackPanel> _tools = [];
    private readonly Widget _fillObject;
    private readonly Widget _swapColour;
    private readonly HeightMapPanel _heightMap;
    private readonly TileSlot _from;
    private readonly TileSlot _to;
    private readonly List<TileSlot> _scattered = [];

    // Scattering uses many, so the list marks the one clicked last
    private TileChoice _lastScattered;

    // Whether the next tile chosen is the one to look for, rather than the one to put there
    private bool _choosesFrom = true;

    /// <summary>Builds the panel</summary>
    /// <param name="editor">What it sets and works with</param>
    /// <param name="favourites">Where favourites and the last used tiles are kept</param>
    public AreaPanel(MapEditor editor, TileFavourites favourites)
    {
        _editor = editor;
        _settings = editor.Area.Settings;
        _kept = favourites.Objects;
        Spacing = 6;

        _objectPicker = new TilePicker(_objects, favourites.Objects, 0);
        _objectPicker.Picked += choice => Choose(choice, false);
        _tilePicker = new TilePicker(_grounds, favourites.Ground, 0);
        _tilePicker.Picked += choice => Choose(choice, true);
        _groundPicker.Picked += ground => Set(() => _settings.Fill.Ground = ground);
        _objectPicker.SetsChanged += Refresh;
        _tilePicker.SetsChanged += Refresh;
        _editor.AreaTilePicked += ChooseTile;

        _from = new TileSlot(() => Set(() => _choosesFrom = true));
        _to = new TileSlot(() => Set(() => _choosesFrom = false));
        _fillObject = BuildFillObject();
        _swapColour = BuildSwapColour();
        _heightMap = new HeightMapPanel(editor);

        Widgets.Add(_chosen);
        Widgets.Add(BuildHeightLimit());
        AddTool(MapEditorTool.Select, BuildSelect());
        AddTool(MapEditorTool.Paste, BuildPaste());
        AddTool(MapEditorTool.Fill, BuildFill());
        AddTool(MapEditorTool.Swap, BuildSwap());
        AddTool(MapEditorTool.Scatter, BuildScatter());
        AddTool(MapEditorTool.Templates, [TakeOptions(), new TemplatePanel(editor)]);
        AddTool(MapEditorTool.HeightMap, [_heightMap]);

        Widgets.Add(_groundPicker);
        Widgets.Add(_objectPicker);
        Widgets.Add(_tilePicker);
    }

    /// <summary>Lets go of the editor. The window calls this when it closes.</summary>
    public void Detach()
    {
        _editor.AreaTilePicked -= ChooseTile;
        _heightMap.Detach();
    }

    /// <summary>Shows how the editor is set now</summary>
    public void Refresh()
    {
        MapEditorTool tool = _editor.Tool;
        AreaFill fill = _settings.Fill.Kind;
        SwapSettings swap = _settings.Swap;

        foreach ((MapEditorTool owner, VerticalStackPanel panel) in _tools)
            panel.Visible = owner == tool;

        bool fills = tool == MapEditorTool.Fill, swaps = tool == MapEditorTool.Swap;
        _groundPicker.Visible = fills && fill == AreaFill.Ground;
        _objectPicker.Visible = fills && fill == AreaFill.Object || swaps && !swap.Ground || tool == MapEditorTool.Scatter;
        _tilePicker.Visible = fills && fill == AreaFill.GroundTile || swaps && swap.Ground;
        _fillObject.Visible = fill == AreaFill.Object;
        _swapColour.Visible = !swap.Ground;

        _groundPicker.Select(_settings.Fill.Ground, true);
        _objectPicker.Select(fills ? _settings.Fill.Graphic : swaps ? _choosesFrom ? swap.FromObject : swap.ToObject : _lastScattered);
        _tilePicker.Select(fills ? _settings.Fill.Tile : _choosesFrom ? swap.FromGround : swap.ToGround);

        if (tool == MapEditorTool.HeightMap)
            _heightMap.Refresh();

        TileCatalogue swapped = swap.Ground ? _grounds : _objects;
        _from.Show(swapped, swap.Ground ? swap.FromGround : swap.FromObject, _choosesFrom);
        _to.Show(swapped, swap.Ground ? swap.ToGround : swap.ToObject, !_choosesFrom);

        // A deleted set would keep its place
        _settings.Scatter.Graphics.RemoveAll(choice => choice.Set != null && !_kept.HasSet(choice.Set));

        for (int i = 0; i < _scattered.Count; i++)
            _scattered[i].Show(_objects, i < _settings.Scatter.Graphics.Count ? _settings.Scatter.Graphics[i] : default, false);

        _chosen.Text = DescribeArea();
        _lift.Text = _editor.Lift == 0 ? string.Empty : TazLang.GetEx("worldeditor_lift", "Raised by {0} with the mouse wheel", [_editor.Lift.ToString()]);
    }

    private string DescribeArea()
    {
        if (_editor.WaitsForCorner)
            return TazLang.Get("worldeditor_area_corner", "Now click the opposite corner. You can walk there first.");

        return _editor.Area.Selection is not { } area
            ? TazLang.Get("worldeditor_area_none", "No area chosen")
            : TazLang.GetEx(
                "worldeditor_area_chosen",
                "Chosen: {0} x {1} tiles. Objects: {2}",
                [area.Width.ToString(), area.Height.ToString(), _editor.Area.Objects().Count.ToString()]
            );
    }

    private void ChooseTile(ushort graphic, bool isGround) => Choose(graphic, isGround);

    private void Choose(TileChoice choice, bool isGround)
    {
        SwapSettings swap = _settings.Swap;

        if (_editor.Tool == MapEditorTool.Scatter && !isGround)
            _lastScattered = choice;

        switch (_editor.Tool)
        {
            case MapEditorTool.Fill when isGround && _settings.Fill.Kind == AreaFill.GroundTile:
                _settings.Fill.Tile = choice;

                break;

            case MapEditorTool.Fill when !isGround && _settings.Fill.Kind == AreaFill.Object:
                _settings.Fill.Graphic = choice;

                break;

            case MapEditorTool.Swap when isGround == swap.Ground:
                ChooseSwapped(choice);

                break;

            case MapEditorTool.Scatter when !isGround && _settings.Scatter.Graphics.Count < MAX_SCATTERED && !_settings.Scatter.Graphics.Contains(choice):
                _settings.Scatter.Graphics.Add(choice);

                break;
        }

        Refresh();
    }

    private void ChooseSwapped(TileChoice choice)
    {
        SwapSettings swap = _settings.Swap;

        if (swap.Ground && _choosesFrom)
            swap.FromGround = choice;
        else if (swap.Ground)
            swap.ToGround = choice;
        else if (_choosesFrom)
            swap.FromObject = choice;
        else
            swap.ToObject = choice;

        _choosesFrom = false;
    }

    private void Set(Action change)
    {
        change();
        Refresh();
    }

    private void AddTool(MapEditorTool tool, Widget[] widgets)
    {
        var panel = new VerticalStackPanel { Spacing = 6 };

        foreach (Widget widget in widgets)
            panel.Widgets.Add(widget);

        _tools[tool] = panel;
        Widgets.Add(panel);
    }

    private HorizontalStackPanel BuildHeightLimit()
    {
        TakeSettings take = _settings.Take;

        return new HorizontalStackPanel
        {
            Spacing = 6,
            Widgets =
            {
                Check("worldeditor_area_limit", "Only objects at heights", take.LimitsHeight, value => Set(() => take.LimitsHeight = value)),
                Number(sbyte.MinValue, sbyte.MaxValue, take.MinZ, value => Set(() => take.MinZ = value)),
                new MyraLabel(TazLang.Get("worldeditor_area_to", "to"), MyraLabel.TextStyle.P),
                Number(sbyte.MinValue, sbyte.MaxValue, take.MaxZ, value => Set(() => take.MaxZ = value))
            }
        };
    }

    private Widget[] BuildSelect() =>
    [
        TakeOptions(),
        new HorizontalStackPanel
        {
            Spacing = 2,
            Widgets =
            {
                new MyraButton(TazLang.Get("worldeditor_copy", "Copy"), _editor.CopyArea),
                new MyraButton(TazLang.Get("worldeditor_area_move", "Move objects"), _editor.MoveArea),
                new MyraButton(TazLang.Get("worldeditor_area_delete", "Delete objects"), () => _editor.Do(_editor.Area.Delete))
            }
        }
    ];

    private HorizontalStackPanel TakeOptions()
    {
        TakeSettings take = _settings.Take;

        return new HorizontalStackPanel
        {
            Spacing = 12,
            Widgets =
            {
                new MyraLabel(TazLang.Get("worldeditor_area_take", "Copy"), MyraLabel.TextStyle.P),
                Check("worldeditor_area_objects", "the objects", take.Objects, value => take.Objects = value),
                Check("worldeditor_area_ground", "the ground", take.Ground, value => take.Ground = value)
            }
        };
    }

    private Widget[] BuildPaste()
    {
        PasteSettings paste = _settings.Paste;
        var heights = new RadioGroup<PasteHeight>(
            TazLang.Get("worldeditor_paste_height", "Put it down"),
            paste.Height,
            new RadioOption<PasteHeight>(PasteHeight.Level, TazLang.Get("worldeditor_paste_base", "In one piece, level with the ground or the floor shown")),
            new RadioOption<PasteHeight>(PasteHeight.Follow, TazLang.Get("worldeditor_paste_follow", "With each object on the ground below it, for hills")),
            new RadioOption<PasteHeight>(PasteHeight.Same, TazLang.Get("worldeditor_paste_same", "At the heights it had"))
        );
        heights.SelectionChanged += (_, height) => paste.Height = height;

        return
        [
            heights,
            Check("worldeditor_paste_clear", "Remove the objects that are there first", paste.ClearsFirst, value => paste.ClearsFirst = value),
            _lift
        ];
    }

    private Widget[] BuildFill()
    {
        FillSettings fill = _settings.Fill;
        var kinds = new RadioGroup<AreaFill>(
            TazLang.Get("worldeditor_fill_with", "Fill it with"),
            fill.Kind,
            new RadioOption<AreaFill>(AreaFill.Ground, TazLang.Get("worldeditor_fill_ground", "A kind of ground, with blended edges")),
            new RadioOption<AreaFill>(AreaFill.GroundTile, TazLang.Get("worldeditor_fill_tile", "One tile of ground")),
            new RadioOption<AreaFill>(AreaFill.Object, TazLang.Get("worldeditor_fill_object", "An object on every tile"))
        );
        kinds.SelectionChanged += (_, kind) => Set(() => fill.Kind = kind);

        return [kinds, _fillObject, new MyraButton(TazLang.Get("worldeditor_fill_do", "Fill the area"), () => _editor.Do(_editor.Area.Fill))];
    }

    private HorizontalStackPanel BuildFillObject()
    {
        FillSettings fill = _settings.Fill;
        var hue = new HueSelector(fill.Hue);
        hue.HueChanged += (_, value) => fill.Hue = value;
        int height = fill.Z ?? 0;
        bool isFixed = fill.Z != null;

        return new HorizontalStackPanel
        {
            Spacing = 8,
            Widgets =
            {
                new MyraLabel(TazLang.Get("worldeditor_colour", "Colour"), MyraLabel.TextStyle.P),
                hue,
                Check("worldeditor_fill_height", "Not on the ground but at height", isFixed, value => Apply(value, height)),
                Number(sbyte.MinValue, sbyte.MaxValue, height, value => Apply(isFixed, value))
            }
        };

        void Apply(bool atHeight, int value)
        {
            isFixed = atHeight;
            height = value;
            fill.Z = atHeight ? value : null;
        }
    }

    private Widget[] BuildSwap()
    {
        SwapSettings swap = _settings.Swap;
        var layers = new RadioGroup<bool>(
            null,
            swap.Ground,
            new RadioOption<bool>(false, TazLang.Get("worldeditor_layer_objects", "Objects")),
            new RadioOption<bool>(true, TazLang.Get("worldeditor_layer_ground", "Ground"))
        );
        layers.SelectionChanged += (_, ground) => Set(() =>
        {
            swap.Ground = ground;
            _choosesFrom = true;
        });

        return
        [
            layers,
            new HorizontalStackPanel
            {
                Spacing = 8,
                Widgets =
                {
                    new MyraLabel(TazLang.Get("worldeditor_swap_from", "Every"), MyraLabel.TextStyle.P) { VerticalAlignment = VerticalAlignment.Center },
                    _from,
                    new MyraLabel(TazLang.Get("worldeditor_swap_to", "becomes"), MyraLabel.TextStyle.P) { VerticalAlignment = VerticalAlignment.Center },
                    _to,
                    new MyraButton(TazLang.Get("worldeditor_swap_do", "Replace them all"), () => _editor.Do(_editor.Area.Swap))
                }
            },
            _swapColour
        ];
    }

    private HorizontalStackPanel BuildSwapColour()
    {
        SwapSettings swap = _settings.Swap;
        bool recolours = swap.Hue != null;
        var hue = new HueSelector(swap.Hue ?? 0);
        hue.HueChanged += (_, value) => swap.Hue = recolours ? value : null;

        return new HorizontalStackPanel
        {
            Spacing = 8,
            Widgets =
            {
                Check("worldeditor_swap_colour", "Also give them this colour", recolours, value =>
                {
                    recolours = value;
                    swap.Hue = value ? hue.Hue : null;
                }),
                hue
            }
        };
    }

    private Widget[] BuildScatter()
    {
        ScatterSettings scatter = _settings.Scatter;
        var slots = new HorizontalStackPanel { Spacing = 1 };

        for (int i = 0; i < MAX_SCATTERED; i++)
        {
            int index = i;
            var slot = new TileSlot(() => Set(() =>
            {
                if (index < scatter.Graphics.Count)
                    scatter.Graphics.RemoveAt(index);
            }));
            _scattered.Add(slot);
            slots.Widgets.Add(slot);
        }

        return
        [
            new MyraLabel(TazLang.Get("worldeditor_scatter_which", "These, mixed. Click one to take it out."), MyraLabel.TextStyle.P),
            slots,
            Labelled("worldeditor_scatter_percent", "On how many of every 100 tiles", Number(1, 100, scatter.Percent, value => scatter.Percent = value)),
            Labelled("worldeditor_scatter_spacing", "Free tiles between them", Number(0, MAX_SPACING, scatter.Spacing, value => scatter.Spacing = value)),
            Check("worldeditor_scatter_free", "Not on water, rock or other objects", scatter.OnlyFree, value => scatter.OnlyFree = value),
            new MyraButton(TazLang.Get("worldeditor_scatter_do", "Scatter them"), () => _editor.Do(_editor.Area.Scatter))
        ];
    }

    private static MyraCheckButton Check(string key, string text, bool value, Action<bool> set) =>
        MyraCheckButton.CreateWithCallback(value, set, TazLang.Get(key, text));

    private static HorizontalStackPanel Labelled(string key, string text, Widget widget) =>
        new() { Spacing = 8, Widgets = { new MyraLabel(TazLang.Get(key, text), MyraLabel.TextStyle.P), widget } };

    private static IntegerInputBox Number(int least, int most, int value, Action<int> set)
    {
        var box = new IntegerInputBox { MinValue = least, MaxValue = most, Width = NUMBER_WIDTH, Value = value };
        box.ValueChanged += (_, args) => set(args.NewValue);

        return box;
    }
}
