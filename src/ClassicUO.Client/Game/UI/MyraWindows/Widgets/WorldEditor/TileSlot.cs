#nullable enable
using System;
using ClassicUO.Game.Managers.MapEditing;
using Microsoft.Xna.Framework;
using Myra.Graphics2D;
using Myra.Graphics2D.Brushes;
using Myra.Graphics2D.UI;

namespace ClassicUO.Game.UI.MyraWindows.Widgets.WorldEditor;

/// <summary>A place in the world editor's window for a chosen tile or set, which can be empty</summary>
public sealed class TileSlot : Panel
{
    private const int SIZE = 52;

    private static readonly SolidBrush _border = new(Color.Gray);
    private static readonly SolidBrush _activeBorder = new(Color.Gold);

    private TileCatalogue? _tiles;
    private ushort _first;
    private string? _described;

    /// <summary>Makes an empty one</summary>
    /// <param name="clicked">Called when the player clicks it</param>
    public TileSlot(Action clicked)
    {
        Width = Height = SIZE;
        BorderThickness = new Thickness(1);
        Border = _border;
        TouchDown += (_, _) => clicked();
    }

    /// <summary>Shows a tile, or the first of a set with how many there are</summary>
    /// <param name="tiles">What kind of tile it is</param>
    /// <param name="choice">The tile or the set</param>
    /// <param name="isActive">Whether the next tile chosen goes here</param>
    public void Show(TileCatalogue tiles, TileChoice choice, bool isActive)
    {
        Border = isActive ? _activeBorder : _border;

        string? described = choice.IsEmpty ? null : tiles.Describe(choice);

        // Tells every change to a set too: its name, its size and its picture
        if (_tiles == tiles && _described == described && _first == choice.First)
            return;

        _tiles = tiles;
        _described = described;
        _first = choice.First;
        Widgets.Clear();
        Tooltip = described;

        if (choice.IsEmpty)
            return;

        Widget picture = tiles.Picture(choice.First, SIZE - 4);
        picture.HorizontalAlignment = HorizontalAlignment.Center;
        picture.VerticalAlignment = VerticalAlignment.Center;
        Widgets.Add(picture);

        if (choice.Set != null)
            Widgets.Add(new MyraLabel($"x{choice.Set.Tiles.Count}", MyraLabel.TextStyle.P) { VerticalAlignment = VerticalAlignment.Bottom, HorizontalAlignment = HorizontalAlignment.Right });
    }
}
