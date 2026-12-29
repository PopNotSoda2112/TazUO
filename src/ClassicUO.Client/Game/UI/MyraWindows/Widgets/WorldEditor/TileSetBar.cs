#nullable enable
using System;
using ClassicUO.Configuration;
using ClassicUO.Game.Managers.MapEditing;
using Microsoft.Xna.Framework;
using Myra.Graphics2D.UI;

namespace ClassicUO.Game.UI.MyraWindows.Widgets.WorldEditor;

/// <summary>The world editor's row for the player's tile sets: chooses the one to look at, makes, renames and deletes them</summary>
public sealed class TileSetBar : VerticalStackPanel
{
    private const int FIELD_WIDTH = 200;

    private readonly TileList _tiles;
    private readonly ComboView _names = new() { Width = FIELD_WIDTH, VerticalAlignment = VerticalAlignment.Center };
    private readonly MyraInputBox _name;
    private readonly ToggleTextButton _use;
    private readonly MyraButton _rename;
    private readonly MyraButton _delete;
    private readonly MyraLabel _help = new(string.Empty, MyraLabel.TextStyle.P);

    private bool _filling;

    /// <summary>Builds the row, and looks at the first set</summary>
    /// <param name="tiles">Where the sets are kept</param>
    public TileSetBar(TileList tiles)
    {
        _tiles = tiles;
        Spacing = 4;

        _names.ListView.SelectedIndexChanged += (_, _) =>
        {
            if (!_filling)
                LookAt(_names.ListView.SelectedIndex is { } index && index < _tiles.Sets.Count ? _tiles.Sets[index] : null);
        };

        _use = new ToggleTextButton(TazLang.Get("worldeditor_set_use", "Use the whole set, mixed"), _ => Used?.Invoke(Current!)) { SpringLoaded = true };
        _name = new MyraInputBox { Width = FIELD_WIDTH, HintText = TazLang.Get("worldeditor_set_name", "Name for a set") };
        _rename = new MyraButton(TazLang.Get("worldeditor_set_rename", "Rename"), Rename);
        _delete = new MyraButton(TazLang.Get("worldeditor_delete", "Delete"), Delete);

        Widgets.Add(new HorizontalStackPanel { Spacing = 6, Widgets = { _names, _use } });
        Widgets.Add(new HorizontalStackPanel
        {
            Spacing = 2,
            Widgets = { _name, new MyraButton(TazLang.Get("worldeditor_set_new", "New set"), Add), _rename, _delete }
        });
        Widgets.Add(_help);

        Current = tiles.Sets.Count > 0 ? tiles.Sets[0] : null;
        Refill();
    }

    /// <summary>Raised when another set is looked at, or none</summary>
    public event Action? Changed;

    /// <summary>Raised when the player wants to put down the whole set</summary>
    public event Action<TileSet>? Used;

    /// <summary>The set that is looked at, or null</summary>
    public TileSet? Current { get; private set; }

    /// <summary>Lists the sets again, after a change that may have been made elsewhere</summary>
    public void Refill()
    {
        _filling = true;

        if (Current == null || !_tiles.HasSet(Current))
            Current = _tiles.Sets.Count > 0 ? _tiles.Sets[0] : null;

        _names.ListView.Widgets.Clear();

        foreach (TileSet set in _tiles.Sets)
            _names.ListView.Widgets.Add(new Label { Text = $"{set.Name} ({set.Tiles.Count})" });

        for (int i = 0; i < _tiles.Sets.Count; i++)
        {
            if (_tiles.Sets[i] == Current)
                _names.ListView.SelectedIndex = i;
        }

        _names.Enabled = _rename.Enabled = _delete.Enabled = Current != null;
        _use.Enabled = Current is { Tiles.Count: > 0 };
        _help.Text = Current == null
            ? TazLang.Get("worldeditor_set_none", "No sets yet. Type a name and press New set.")
            : Current.Tiles.Count == 0
                ? TazLang.Get("worldeditor_set_empty", "This set is empty. Choose a tile under All tiles and add it below.")
                : string.Empty;
        _help.TextColor = Color.White;
        _help.Visible = _help.Text.Length > 0;
        _filling = false;
    }

    /// <summary>Shows whether the set that is looked at is the one in use</summary>
    /// <param name="chosen">What the tool puts down</param>
    public void Mark(TileChoice chosen)
    {
        _use.IsToggled = Current != null && chosen.Set == Current;
        TilePicker.MarkChosen(_use);
    }

    private void LookAt(TileSet? set)
    {
        Current = set;
        Refill();
        Changed?.Invoke();
    }

    private void Add()
    {
        if (_tiles.AddSet(TypedName()) is not { } set)
        {
            RefuseName();

            return;
        }

        _name.Text = string.Empty;
        LookAt(set);
    }

    private void Rename()
    {
        if (Current == null || !_tiles.RenameSet(Current, TypedName()))
        {
            RefuseName();

            return;
        }

        _name.Text = string.Empty;
        LookAt(Current);
    }

    private void Delete()
    {
        if (Current is not { } set)
            return;

        _ = new MyraDialog(
            TazLang.Get("worldeditor_set_delete", "Delete tile set"),
            new MyraLabel(TazLang.GetEx("worldeditor_template_confirm", "Delete \"{0}\" for good?", [set.Name]), MyraLabel.TextStyle.P),
            confirmed =>
            {
                if (!confirmed)
                    return;

                _tiles.RemoveSet(set);
                LookAt(null);
            }
        );
    }

    private string TypedName() => _name.Text?.Trim() ?? string.Empty;

    private void RefuseName()
    {
        _help.Text = TazLang.GetEx(
            "worldeditor_set_badname",
            "Type a new name of up to {0} letters, without quotes or backslashes.",
            [TileSet.MAX_NAME.ToString()]
        );
        _help.TextColor = Color.Orange;
        _help.Visible = true;
    }
}
