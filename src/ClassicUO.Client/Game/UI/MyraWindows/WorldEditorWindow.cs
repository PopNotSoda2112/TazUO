// SPDX-License-Identifier: BSD-2-Clause

#nullable enable
using System;
using System.Collections.Generic;
using ClassicUO.Configuration;
using ClassicUO.Game.Managers;
using ClassicUO.Game.Managers.MapEditing;
using ClassicUO.Game.UI.Controls;
using ClassicUO.Game.UI.MyraWindows.Widgets;
using ClassicUO.Game.UI.MyraWindows.Widgets.WorldEditor;
using Microsoft.Xna.Framework;
using Myra.Graphics2D;
using Myra.Graphics2D.UI;

namespace ClassicUO.Game.UI.MyraWindows;

/// <summary>
/// The window of our server's world editor, over <see cref="MapEditor"/>. Only the server opens it, for the Owner of a
/// development server. Closing it puts the tools away; unsaved changes stay on the server.
/// </summary>
public sealed class WorldEditorWindow : MyraControl
{
    private const int WIDTH = 550;
    private const int HINT_HEIGHT = 40;

    private readonly MapEditor _editor;
    private readonly TileFavourites _favourites;
    private readonly Dictionary<MapEditorTool, ToggleTextButton> _tools = [];
    private readonly Dictionary<MapEditorLayer, ToggleTextButton> _layers = [];
    private readonly HorizontalStackPanel _objectTools = new() { Spacing = 1 };
    private readonly HorizontalStackPanel _groundTools = new() { Spacing = 1 };
    private readonly HorizontalStackPanel _areaTools = new() { Spacing = 1 };
    private readonly VerticalStackPanel _objectPanel = new() { Spacing = 6 };
    private readonly GroundPanel _groundPanel;
    private readonly HeightPanel _heights;
    private readonly VerticalStackPanel _areas = new();
    private readonly ObjectTiles _objects = new();
    private readonly GroundTiles _ground = new();
    private readonly TilePicker _picker;
    private readonly HueSelector _hue;
    private readonly IntegerInputBox _fixedZ;
    private readonly MyraLabel _hint = Line();
    private readonly MyraLabel _lift = Line();
    private readonly MyraLabel _hovered = Line();
    private readonly MyraLabel _status = Line();
    private readonly MyraLabel _message = Line();
    private readonly MyraButton _undo;
    private readonly MyraButton _redo;
    private readonly MyraButton _save;

    // Made when it is first shown, since it has tile lists of its own
    private AreaPanel? _areaPanel;
    private MapStatic? _lastHovered;
    private MapLandChange? _lastGround;
    private bool _updating;

    private WorldEditorWindow(World world) : base(TazLang.Get("worldeditor_title", "World editor"))
    {
        _editor = world.MapEditor;
        _favourites = _editor.Favourites;
        _favourites.Reload();

        _heights = new HeightPanel(_editor);
        _groundPanel = new GroundPanel(_editor, _favourites.Ground);
        _picker = new TilePicker(_objects, _favourites.Objects, _editor.Tile);
        _picker.Picked += _editor.SetTile;

        _hue = new HueSelector(_editor.Hue);
        _hue.HueChanged += (_, hue) => _editor.SetHue(hue);

        _fixedZ = new IntegerInputBox { MinValue = sbyte.MinValue, MaxValue = sbyte.MaxValue, Width = 60, Value = _editor.FixedZ };
        _fixedZ.ValueChanged += (_, args) =>
        {
            if (!_updating)
                _editor.SetHeight(_editor.HeightMode, args.NewValue);
        };

        _undo = new MyraButton(string.Empty, _editor.Undo) { Tooltip = "Ctrl+Z" };
        _redo = new MyraButton(string.Empty, _editor.Redo) { Tooltip = "Ctrl+Y" };
        _save = new MyraButton(TazLang.Get("worldeditor_save", "Save to the map files"), _editor.Save);

        SetRootContent(BuildContent());
        _editor.Changed += Refresh;
        Refresh();
        CenterInViewPort();
    }

    /// <summary>Opens the window, or brings the open one to the front</summary>
    /// <param name="world">The world to edit</param>
    public static void Show(World world)
    {
        foreach (IGui gui in UIManager.Gumps)
        {
            if (gui is WorldEditorWindow { IsDisposed: false, IsClosing: false } window)
            {
                window.SetInScreen();
                window.BringOnTop();

                return;
            }
        }

        UIManager.Add(new WorldEditorWindow(world));
    }

    /// <inheritdoc />
    public override void Update()
    {
        base.Update();

        // Over a window the last object stays readable, for its number or height
        if (IsDisposed || !UIManager.IsMouseOverWorld)
            return;

        if (_editor.EditsGround || _editor.Layer == MapEditorLayer.Ground)
            ShowHoveredGround();
        else if (_editor.Hovered is { } item && item != _lastHovered)
        {
            _lastHovered = item;
            _hovered.Text = TazLang.GetEx(
                "worldeditor_hovered",
                "{0}\nat {1}, {2}, height {3}, colour {4}",
                [_objects.Describe(item.Graphic), item.X.ToString(), item.Y.ToString(), item.Z.ToString(), item.Hue.ToString()]
            );
        }
    }

    /// <inheritdoc />
    public override void Dispose()
    {
        if (IsDisposed || IsClosing)
            return;

        _editor.Changed -= Refresh;
        _areaPanel?.Detach();
        _editor.Close();
        base.Dispose();
    }

    private VerticalStackPanel BuildContent()
    {
        var content = new VerticalStackPanel { Spacing = 6, Padding = new Thickness(8), Width = WIDTH + 16 };

        var layers = new HorizontalStackPanel { Spacing = 1 };
        AddLayer(layers, MapEditorLayer.Objects, TazLang.Get("worldeditor_layer_objects", "Objects"));
        AddLayer(layers, MapEditorLayer.Ground, TazLang.Get("worldeditor_layer_ground", "Ground"));
        AddLayer(layers, MapEditorLayer.Areas, TazLang.Get("worldeditor_layer_areas", "Areas"));

        AddTool(_objectTools, MapEditorTool.Place, TazLang.Get("worldeditor_place", "Place"));
        AddTool(_objectTools, MapEditorTool.Replace, TazLang.Get("worldeditor_replace", "Replace"));
        AddTool(_objectTools, MapEditorTool.Move, TazLang.Get("worldeditor_move", "Move"));
        AddTool(_objectTools, MapEditorTool.Height, TazLang.Get("worldeditor_height", "Height"));
        AddTool(_objectTools, MapEditorTool.Colour, TazLang.Get("worldeditor_colour", "Colour"));
        AddTool(_objectTools, MapEditorTool.Delete, TazLang.Get("worldeditor_delete", "Delete"));
        AddTool(_objectTools, MapEditorTool.Pick, TazLang.Get("worldeditor_copy", "Copy"));

        AddTool(_groundTools, MapEditorTool.Ground, TazLang.Get("worldeditor_tool_ground", "Paint"));
        AddTool(_groundTools, MapEditorTool.GroundTile, TazLang.Get("worldeditor_tool_groundtile", "One tile"));
        AddTool(_groundTools, MapEditorTool.Raise, TazLang.Get("worldeditor_tool_raise", "Raise"));
        AddTool(_groundTools, MapEditorTool.Lower, TazLang.Get("worldeditor_tool_lower", "Lower"));
        AddTool(_groundTools, MapEditorTool.Level, TazLang.Get("worldeditor_tool_level", "Level"));
        AddTool(_groundTools, MapEditorTool.Smooth, TazLang.Get("worldeditor_tool_smooth", "Smooth"));

        AddTool(_areaTools, MapEditorTool.Select, TazLang.Get("worldeditor_tool_select", "Select"));
        AddTool(_areaTools, MapEditorTool.Paste, TazLang.Get("worldeditor_tool_paste", "Paste"));
        AddTool(_areaTools, MapEditorTool.Fill, TazLang.Get("worldeditor_tool_fill", "Fill"));
        AddTool(_areaTools, MapEditorTool.Swap, TazLang.Get("worldeditor_replace", "Replace"));
        AddTool(_areaTools, MapEditorTool.Scatter, TazLang.Get("worldeditor_tool_scatter", "Scatter"));
        AddTool(_areaTools, MapEditorTool.Templates, TazLang.Get("worldeditor_tool_templates", "Templates"));
        AddTool(_areaTools, MapEditorTool.HeightMap, TazLang.Get("worldeditor_tool_heightmap"));

        // Room for two lines, so that nothing below moves when the tool changes
        _hint.Height = HINT_HEIGHT;

        _objectPanel.Widgets.Add(_picker);
        _objectPanel.Widgets.Add(new HorizontalStackPanel
        {
            Spacing = 8,
            Widgets = { new MyraLabel(TazLang.Get("worldeditor_colour_label", "Colour (0 is the tile's own)"), MyraLabel.TextStyle.P), _hue }
        });
        _objectPanel.Widgets.Add(BuildHeights());
        _objectPanel.Widgets.Add(_lift);

        content.Widgets.Add(layers);
        content.Widgets.Add(_objectTools);
        content.Widgets.Add(_groundTools);
        content.Widgets.Add(_areaTools);
        content.Widgets.Add(_hint);
        content.Widgets.Add(_objectPanel);
        content.Widgets.Add(_groundPanel);
        content.Widgets.Add(_areas);
        content.Widgets.Add(_heights);
        content.Widgets.Add(_hovered);
        content.Widgets.Add(new HorizontalStackPanel { Spacing = 2, Widgets = { _undo, _redo, _save } });
        content.Widgets.Add(_status);
        content.Widgets.Add(_message);
        _message.TextColor = Color.Orange;

        return content;
    }

    private void AddLayer(HorizontalStackPanel row, MapEditorLayer layer, string text)
    {
        var button = new ToggleTextButton(text, _ => _editor.SetLayer(layer)) { SpringLoaded = true };
        _layers[layer] = button;
        row.Widgets.Add(button);
    }

    private void AddTool(HorizontalStackPanel row, MapEditorTool tool, string text)
    {
        // Clicking the tool in use puts it away
        var button = new ToggleTextButton(text, _ => _editor.SetTool(_editor.Tool == tool ? MapEditorTool.None : tool));
        _tools[tool] = button;
        row.Widgets.Add(button);
    }

    private RadioGroup<PlaceHeight> BuildHeights()
    {
        var heights = new RadioGroup<PlaceHeight>(
            TazLang.Get("worldeditor_heights", "Place new tiles"),
            _editor.HeightMode,
            new RadioOption<PlaceHeight>(PlaceHeight.OnTop, TazLang.Get("worldeditor_ontop", "On top of what I point at")),
            new RadioOption<PlaceHeight>(PlaceHeight.Level, TazLang.Get("worldeditor_level", "Level with what I point at")),
            new RadioOption<PlaceHeight>(PlaceHeight.Fixed, TazLang.Get("worldeditor_fixed", "Always at this height:"), null, _fixedZ)
        );

        heights.SelectionChanged += (_, mode) => _editor.SetHeight(mode, _editor.FixedZ);

        return heights;
    }

    private void ShowHoveredGround()
    {
        if (_editor.HoveredGround is not { } ground || ground == _lastGround)
            return;

        _lastGround = ground;
        _hovered.Text = TazLang.GetEx(
            "worldeditor_hoveredground",
            "{0}\nat {1}, {2}, height {3}",
            [_ground.Describe(ground.Cell.Graphic), ground.X.ToString(), ground.Y.ToString(), ground.Cell.Z.ToString()]
        );
    }

    private void Refresh()
    {
        _updating = true;
        bool onGround = _editor.Layer == MapEditorLayer.Ground;
        bool onAreas = _editor.Layer == MapEditorLayer.Areas;
        _objectTools.Visible = _objectPanel.Visible = !onGround && !onAreas;
        _groundTools.Visible = _groundPanel.Visible = onGround;
        _areaTools.Visible = _areas.Visible = onAreas;

        foreach ((MapEditorLayer layer, ToggleTextButton button) in _layers)
        {
            button.IsToggled = _editor.Layer == layer;
            TilePicker.MarkChosen(button);
        }

        if (onGround)
            _groundPanel.Refresh();

        if (onAreas)
            RefreshAreas();

        foreach ((MapEditorTool tool, ToggleTextButton button) in _tools)
        {
            button.IsToggled = _editor.Tool == tool;
            TilePicker.MarkChosen(button);
        }

        _heights.Refresh();
        _picker.Select(_editor.Tile);

        if (_editor.Tile.Graphic != 0)
            _favourites.Objects.Use(_editor.Tile.Graphic);

        if (_hue.Hue != _editor.Hue)
            _hue.Hue = _editor.Hue;

        if (_fixedZ.Value != _editor.FixedZ)
            _fixedZ.Value = _editor.FixedZ;

        _hint.Text = _editor.Tool == MapEditorTool.None ? NoToolHint(_editor.Layer) : Hint(_editor.Tool);
        _lift.Text = _editor.Lift == 0 ? string.Empty : TazLang.GetEx("worldeditor_lift", "Raised by {0} with the mouse wheel", [_editor.Lift.ToString()]);
        _undo.Text = TazLang.GetEx("worldeditor_undo", "Undo ({0})", [_editor.UndoCount.ToString()]);
        _redo.Text = TazLang.GetEx("worldeditor_redo", "Redo ({0})", [_editor.RedoCount.ToString()]);
        _status.Text = _editor.Unsaved == 0
            ? TazLang.Get("worldeditor_saved", "Everything is saved")
            : TazLang.GetEx("worldeditor_unsaved", "Not saved yet: {0} changed 8x8 areas", [_editor.Unsaved.ToString()]);
        _status.TextColor = _editor.Unsaved == 0 ? Color.LightGreen : Color.Orange;
        _message.Text = _editor.Message;

        _updating = false;
    }

    private void RefreshAreas()
    {
        if (_areaPanel == null)
        {
            _areaPanel = new AreaPanel(_editor, _favourites);
            _areas.Widgets.Add(_areaPanel);
        }

        _areaPanel.Refresh();
    }

    private static string NoToolHint(MapEditorLayer layer) => layer switch
    {
        MapEditorLayer.Ground => TazLang.Get("worldeditor_hint_noground", "Choose a tool or a ground. Alt+click takes over a tile and its height, and Esc puts the tool away."),
        MapEditorLayer.Areas => TazLang.Get("worldeditor_hint_noarea", "Choose a tool."),
        _ => TazLang.Get("worldeditor_hint_none", "Choose a tool or a tile. Alt+click copies a tile with any tool, and Esc puts the tool away.")
    };

    private static string Hint(MapEditorTool tool) => tool switch
    {
        MapEditorTool.Place => TazLang.Get("worldeditor_hint_place", "Click to place, or hold and drag. The wheel changes the height."),
        MapEditorTool.Replace => TazLang.Get("worldeditor_hint_replace", "Click an object to swap it for the chosen tile."),
        MapEditorTool.Move => TazLang.Get("worldeditor_hint_move", "Click an object, then click where it goes. The wheel lifts it."),
        MapEditorTool.Height => TazLang.Get("worldeditor_hint_height", "Point at an object and turn the wheel to raise or lower it."),
        MapEditorTool.Colour => TazLang.Get("worldeditor_hint_colour", "Click an object to give it the chosen colour."),
        MapEditorTool.Delete => TazLang.Get("worldeditor_hint_delete", "Click an object to remove it, or hold and drag."),
        MapEditorTool.Pick => TazLang.Get("worldeditor_hint_copy", "Click an object to place more like it."),
        MapEditorTool.Ground => TazLang.Get("worldeditor_hint_ground", "Hold and drag to paint the chosen ground. The wheel changes the brush size."),
        MapEditorTool.GroundTile => TazLang.Get("worldeditor_hint_groundtiles", "Hold and drag to paint just the chosen tile or set. The wheel changes the brush size."),
        MapEditorTool.Raise => TazLang.Get("worldeditor_hint_raise", "Hold and drag to raise the ground. The wheel changes the brush size."),
        MapEditorTool.Lower => TazLang.Get("worldeditor_hint_lower", "Hold and drag to lower the ground. The wheel changes the brush size."),
        MapEditorTool.Level => TazLang.Get("worldeditor_hint_level", "Hold and drag to make the ground flat. The wheel changes the brush size."),
        MapEditorTool.Smooth => TazLang.Get("worldeditor_hint_smooth", "Hold over rough ground until it is as smooth as you like. The wheel changes the brush size."),
        MapEditorTool.Select => TazLang.Get("worldeditor_hint_select", "Drag a box around part of the map, or click two corners. Esc lets go of it."),
        MapEditorTool.Paste => TazLang.Get("worldeditor_hint_paste", "Click where its middle goes. The wheel lifts it, and Esc puts it away."),
        MapEditorTool.Fill => TazLang.Get("worldeditor_hint_fill", "Drag a box, choose what to fill it with, and press the button. Alt+click takes over a tile."),
        MapEditorTool.Swap => TazLang.Get("worldeditor_hint_swap", "Drag a box, choose both tiles, and press the button. Alt+click takes over a tile."),
        MapEditorTool.Scatter => TazLang.Get("worldeditor_hint_scatter", "Drag a box, choose some tiles, and press the button. Alt+click takes over a tile."),
        MapEditorTool.Templates => TazLang.Get("worldeditor_hint_templates", "Drag a box and give it a name to keep it, or use one you kept."),
        MapEditorTool.HeightMap => TazLang.Get("worldeditor_hint_heightmap"),
        _ => string.Empty
    };

    private static MyraLabel Line() => new(string.Empty, MyraLabel.TextStyle.P) { Width = WIDTH };
}
