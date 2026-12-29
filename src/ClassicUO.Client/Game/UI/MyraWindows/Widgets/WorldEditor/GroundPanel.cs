#nullable enable
using System;
using System.Collections.Generic;
using ClassicUO.Configuration;
using ClassicUO.Game.Managers.MapEditing;
using Microsoft.Xna.Framework;
using Myra.Graphics2D;
using Myra.Graphics2D.Brushes;
using Myra.Graphics2D.UI;

namespace ClassicUO.Game.UI.MyraWindows.Widgets.WorldEditor;

/// <summary>The part of the world editor's window for the ground: the brush, and the settings of the tool in use</summary>
public sealed class GroundPanel : VerticalStackPanel
{
    private const int GROUNDS_PER_ROW = 8;
    private const int CELL = 52;
    private const int NUMBER_WIDTH = 60;

    private static readonly SolidBrush _chosenBorder = new(Color.Gold);

    private readonly MapEditor _editor;
    private readonly TileList _favourites;
    private readonly List<Panel> _groundCells = [];
    private readonly MyraLabel _groundName = new(string.Empty, MyraLabel.TextStyle.P);
    private readonly LabeledHorizontalSlider _size;
    private readonly IntegerInputBox _level;
    private readonly TilePicker _picker;
    private readonly VerticalStackPanel _grounds = new() { Spacing = 4 };
    private readonly Widget _amount;
    private readonly Widget _rounded;
    private readonly Widget _uneven;
    private readonly Widget _levels;
    private readonly Widget _movesObjects;

    private bool _updating;

    /// <summary>Builds the panel</summary>
    /// <param name="editor">What it sets</param>
    /// <param name="favourites">Where favourites and the last used ground tiles are kept</param>
    public GroundPanel(MapEditor editor, TileList favourites)
    {
        _editor = editor;
        _favourites = favourites;
        GroundEditor ground = editor.Ground;
        Spacing = 6;

        _size = LabeledHorizontalSlider.CreateSliderWithCallback(1, GroundBrush.MAX_SIZE, ground.Brush.Size, size =>
        {
            if (!_updating)
                _editor.SetBrush((int)size, ground.Brush.Round);
        });
        _size.Width = 220;

        _picker = new TilePicker(new GroundTiles(), favourites, ground.Tile);
        _picker.Picked += _editor.SetGroundTile;

        _level = new IntegerInputBox { MinValue = sbyte.MinValue, MaxValue = sbyte.MaxValue, Width = NUMBER_WIDTH, Value = ground.Level ?? 0 };
        _level.ValueChanged += (_, args) =>
        {
            if (!_updating && ground.Level != null)
                ground.Level = args.NewValue;
        };

        BuildGrounds();
        _amount = Number(TazLang.Get("worldeditor_amount", "How much in one drag"), 1, ground.Amount, value => ground.Amount = value);
        _rounded = Check("worldeditor_rounded", "Rounded hills, not flat steps", ground.Rounded, value => ground.Rounded = value);
        _levels = BuildLevels();
        _uneven = Number(TazLang.Get("worldeditor_uneven", "Uneven, by up to"), 0, ground.Uneven, value => ground.Uneven = value);
        _movesObjects = Check(
            "worldeditor_movesobjects",
            "Take the objects standing on it along",
            ground.MovesObjects,
            value => ground.MovesObjects = value
        );

        Widgets.Add(new HorizontalStackPanel
        {
            Spacing = 8,
            Widgets =
            {
                new MyraLabel(TazLang.Get("worldeditor_brush", "Brush size"), MyraLabel.TextStyle.P),
                _size,
                Check("worldeditor_round", "Round", ground.Brush.Round, round => _editor.SetBrush(ground.Brush.Size, round))
            }
        });
        Widgets.Add(_grounds);
        Widgets.Add(_picker);
        Widgets.Add(_amount);
        Widgets.Add(_rounded);
        Widgets.Add(_levels);
        Widgets.Add(_uneven);
        Widgets.Add(_movesObjects);
    }

    /// <summary>Shows how the editor is set now</summary>
    public void Refresh()
    {
        _updating = true;
        GroundEditor ground = _editor.Ground;
        MapEditorTool tool = _editor.Tool;
        bool raises = tool is MapEditorTool.Raise or MapEditorTool.Lower;

        if ((int)_size.Value != ground.Brush.Size)
            _size.Value = ground.Brush.Size;

        // Without a tool the list of grounds is the place to begin
        _grounds.Visible = tool is MapEditorTool.Ground or MapEditorTool.None or MapEditorTool.Pick;
        _picker.Visible = tool == MapEditorTool.GroundTile;
        _amount.Visible = _rounded.Visible = raises;
        _levels.Visible = tool == MapEditorTool.Level;
        _uneven.Visible = raises || tool == MapEditorTool.Level;
        _movesObjects.Visible = raises || tool is MapEditorTool.Level or MapEditorTool.Smooth;

        for (int i = 0; i < _groundCells.Count; i++)
            _groundCells[i].Border = i == ground.Ground && tool == MapEditorTool.Ground ? _chosenBorder : null;

        _groundName.Text = NameOf(ground.Ground);
        _picker.Select(ground.Tile);

        if (ground.Tile != 0)
            _favourites.Use(ground.Tile);

        if (ground.Level is { } level && _level.Value != level)
            _level.Value = level;

        _updating = false;
    }

    private static string NameOf(int ground)
    {
        string key = GroundBorders.Default.Grounds[ground].Key;

        return TazLang.Get($"worldeditor_ground_{key}", key);
    }

    private static MyraCheckButton Check(string key, string text, bool value, Action<bool> set) =>
        MyraCheckButton.CreateWithCallback(value, set, TazLang.Get(key, text));

    private static HorizontalStackPanel Number(string text, int least, int value, Action<int> set)
    {
        var box = new IntegerInputBox { MinValue = least, MaxValue = GroundEditor.MAX_AMOUNT, Width = NUMBER_WIDTH, Value = value };
        box.ValueChanged += (_, args) => set(args.NewValue);

        return new HorizontalStackPanel { Spacing = 8, Widgets = { new MyraLabel(text, MyraLabel.TextStyle.P), box } };
    }

    private void BuildGrounds()
    {
        HorizontalStackPanel? row = null;

        for (int i = 0; i < GroundBorders.Default.Grounds.Count; i++)
        {
            if (i % GROUNDS_PER_ROW == 0)
            {
                row = new HorizontalStackPanel { Spacing = 1 };
                _grounds.Widgets.Add(row);
            }

            int ground = i;
            var cell = new Panel { Width = CELL, Height = CELL, BorderThickness = new Thickness(1), Tooltip = NameOf(ground) };
            cell.Widgets.Add(new MyraLandTexture(GroundBorders.Default.Grounds[ground].Tiles[0], CELL - 4)
            {
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center
            });
            cell.TouchDown += (_, _) => _editor.SetGround(ground);
            _groundCells.Add(cell);
            row!.Widgets.Add(cell);
        }

        _grounds.Widgets.Add(_groundName);
        _grounds.Widgets.Add(Check("worldeditor_blend", "Blend the edges with the ground around it", _editor.Ground.Blends, value => _editor.Ground.Blends = value));
    }

    private RadioGroup<bool> BuildLevels()
    {
        var levels = new RadioGroup<bool>(
            TazLang.Get("worldeditor_levels", "Make the ground level"),
            _editor.Ground.Level != null,
            new RadioOption<bool>(false, TazLang.Get("worldeditor_levelstart", "With the place where I begin to drag")),
            new RadioOption<bool>(true, TazLang.Get("worldeditor_fixed", "Always at this height:"), null, _level)
        );

        levels.SelectionChanged += (_, isFixed) => _editor.Ground.Level = isFixed ? _level.Value : null;

        return levels;
    }
}
