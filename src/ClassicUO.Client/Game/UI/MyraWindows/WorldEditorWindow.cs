// SPDX-License-Identifier: BSD-2-Clause

#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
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
    private const string FAVOURITES_FILE = "worldeditor.json";
    private const int WIDTH = 470;
    private const int HINT_HEIGHT = 40;

    private readonly MapEditor _editor;
    private readonly TileFavourites _favourites = new(Path.Combine(CUOEnviroment.ExecutablePath, "Data", FAVOURITES_FILE));
    private readonly Dictionary<MapEditorTool, ToggleTextButton> _tools = [];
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

    private MapStatic? _lastHovered;
    private bool _updating;

    private WorldEditorWindow(World world) : base(TazLang.Get("worldeditor_title", "World editor"))
    {
        _editor = world.MapEditor;

        _picker = new TilePicker(_favourites, _editor.Graphic);
        _picker.Picked += _editor.SetGraphic;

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
        if (IsDisposed || !UIManager.IsMouseOverWorld || _editor.Hovered is not { } item || item == _lastHovered)
            return;

        _lastHovered = item;
        _hovered.Text = TazLang.GetEx(
            "worldeditor_hovered",
            "{0}\nat {1}, {2}, height {3}, colour {4}",
            [TilePicker.Describe(item.Graphic), item.X.ToString(), item.Y.ToString(), item.Z.ToString(), item.Hue.ToString()]
        );
    }

    /// <inheritdoc />
    public override void Dispose()
    {
        if (IsDisposed || IsClosing)
            return;

        _editor.Changed -= Refresh;
        _editor.Close();
        base.Dispose();
    }

    private VerticalStackPanel BuildContent()
    {
        var content = new VerticalStackPanel { Spacing = 6, Padding = new Thickness(8), Width = WIDTH + 16 };

        var tools = new HorizontalStackPanel { Spacing = 1 };
        AddTool(tools, MapEditorTool.Place, TazLang.Get("worldeditor_place", "Place"));
        AddTool(tools, MapEditorTool.Replace, TazLang.Get("worldeditor_replace", "Replace"));
        AddTool(tools, MapEditorTool.Move, TazLang.Get("worldeditor_move", "Move"));
        AddTool(tools, MapEditorTool.Height, TazLang.Get("worldeditor_height", "Height"));
        AddTool(tools, MapEditorTool.Colour, TazLang.Get("worldeditor_colour", "Colour"));
        AddTool(tools, MapEditorTool.Delete, TazLang.Get("worldeditor_delete", "Delete"));
        AddTool(tools, MapEditorTool.Pick, TazLang.Get("worldeditor_copy", "Copy"));

        // Room for two lines, so that nothing below moves when the tool changes
        _hint.Height = HINT_HEIGHT;

        content.Widgets.Add(tools);
        content.Widgets.Add(_hint);
        content.Widgets.Add(_picker);
        content.Widgets.Add(new HorizontalStackPanel
        {
            Spacing = 8,
            Widgets = { new MyraLabel(TazLang.Get("worldeditor_colour_label", "Colour (0 is the tile's own)"), MyraLabel.TextStyle.P), _hue }
        });
        content.Widgets.Add(BuildHeights());
        content.Widgets.Add(_lift);
        content.Widgets.Add(_hovered);
        content.Widgets.Add(new HorizontalStackPanel { Spacing = 2, Widgets = { _undo, _redo, _save } });
        content.Widgets.Add(_status);
        content.Widgets.Add(_message);
        _message.TextColor = Color.Orange;

        return content;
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

    private void Refresh()
    {
        _updating = true;

        foreach ((MapEditorTool tool, ToggleTextButton button) in _tools)
        {
            button.IsToggled = _editor.Tool == tool;
            TilePicker.MarkChosen(button);
        }

        _picker.Select(_editor.Graphic);

        if (_editor.Graphic != 0)
            _favourites.Use(_editor.Graphic);

        if (_hue.Hue != _editor.Hue)
            _hue.Hue = _editor.Hue;

        if (_fixedZ.Value != _editor.FixedZ)
            _fixedZ.Value = _editor.FixedZ;

        _hint.Text = Hint(_editor.Tool);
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

    private static string Hint(MapEditorTool tool) => tool switch
    {
        MapEditorTool.Place => TazLang.Get("worldeditor_hint_place", "Click to place, or hold and drag. The wheel changes the height."),
        MapEditorTool.Replace => TazLang.Get("worldeditor_hint_replace", "Click an object to swap it for the chosen tile."),
        MapEditorTool.Move => TazLang.Get("worldeditor_hint_move", "Click an object, then click where it goes. The wheel lifts it."),
        MapEditorTool.Height => TazLang.Get("worldeditor_hint_height", "Point at an object and turn the wheel to raise or lower it."),
        MapEditorTool.Colour => TazLang.Get("worldeditor_hint_colour", "Click an object to give it the chosen colour."),
        MapEditorTool.Delete => TazLang.Get("worldeditor_hint_delete", "Click an object to remove it, or hold and drag."),
        MapEditorTool.Pick => TazLang.Get("worldeditor_hint_copy", "Click an object to place more like it."),
        _ => TazLang.Get("worldeditor_hint_none", "Choose a tool or a tile. Alt+click copies a tile with any tool, and Esc puts the tool away.")
    };

    private static MyraLabel Line() => new(string.Empty, MyraLabel.TextStyle.P) { Width = WIDTH };
}
