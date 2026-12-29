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

/// <summary>The world editor's list of the kinds of ground that can be blended, with their pictures</summary>
public sealed class GroundPicker : VerticalStackPanel
{
    private const int PER_ROW = 8;
    private const int CELL = 52;

    private static readonly SolidBrush _chosenBorder = new(Color.Gold);

    private readonly List<Panel> _cells = [];
    private readonly MyraLabel _name = new(string.Empty, MyraLabel.TextStyle.P);

    /// <summary>Builds the list</summary>
    public GroundPicker()
    {
        Spacing = 4;
        HorizontalStackPanel? row = null;

        for (int i = 0; i < GroundBorders.Default.Grounds.Count; i++)
        {
            if (i % PER_ROW == 0)
            {
                row = new HorizontalStackPanel { Spacing = 1 };
                Widgets.Add(row);
            }

            row!.Widgets.Add(BuildCell(i));
        }

        Widgets.Add(_name);
    }

    /// <summary>Raised when the player clicks a kind of ground, with its number in <see cref="GroundBorders.Grounds"/></summary>
    public event Action<int>? Picked;

    /// <summary>Shows which one is chosen</summary>
    /// <param name="ground">Its number, or null for none</param>
    /// <param name="isInUse">Whether to mark it in the list, and not just name it</param>
    public void Select(int? ground, bool isInUse)
    {
        for (int i = 0; i < _cells.Count; i++)
            _cells[i].Border = i == ground && isInUse ? _chosenBorder : null;

        _name.Text = ground is { } chosen ? NameOf(chosen) : string.Empty;
    }

    private static string NameOf(int ground)
    {
        string key = GroundBorders.Default.Grounds[ground].Key;

        return TazLang.Get($"worldeditor_ground_{key}", key);
    }

    private Panel BuildCell(int ground)
    {
        var cell = new Panel { Width = CELL, Height = CELL, BorderThickness = new Thickness(1), Tooltip = NameOf(ground) };
        cell.Widgets.Add(new MyraLandTexture(GroundBorders.Default.Grounds[ground].Tiles[0], CELL - 4)
        {
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center
        });
        cell.TouchDown += (_, _) => Picked?.Invoke(ground);
        _cells.Add(cell);

        return cell;
    }
}
