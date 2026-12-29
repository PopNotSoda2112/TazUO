#nullable enable
using System;
using Microsoft.Xna.Framework;
using Myra.Graphics2D;
using Myra.Graphics2D.Brushes;
using Myra.Graphics2D.UI;

namespace ClassicUO.Game.UI.MyraWindows.Widgets.WorldEditor;

/// <summary>A place in the world editor's window for one chosen tile, which can be empty</summary>
public sealed class TileSlot : Panel
{
    private const int SIZE = 52;

    private static readonly SolidBrush _border = new(Color.Gray);
    private static readonly SolidBrush _activeBorder = new(Color.Gold);

    private TileSet? _tiles;
    private ushort _graphic;

    /// <summary>Makes an empty one</summary>
    /// <param name="clicked">Called when the player clicks it</param>
    public TileSlot(Action clicked)
    {
        Width = Height = SIZE;
        BorderThickness = new Thickness(1);
        Border = _border;
        TouchDown += (_, _) => clicked();
    }

    /// <summary>Shows a tile</summary>
    /// <param name="tiles">What kind of tile it is</param>
    /// <param name="graphic">The tile, or 0 for none</param>
    /// <param name="isActive">Whether the next tile chosen goes here</param>
    public void Show(TileSet tiles, ushort graphic, bool isActive)
    {
        Border = isActive ? _activeBorder : _border;

        if (_tiles == tiles && _graphic == graphic)
            return;

        _tiles = tiles;
        _graphic = graphic;
        Widgets.Clear();
        Tooltip = graphic == 0 ? null : tiles.Describe(graphic);

        if (graphic == 0)
            return;

        Widget picture = tiles.Picture(graphic, SIZE - 4);
        picture.HorizontalAlignment = HorizontalAlignment.Center;
        picture.VerticalAlignment = VerticalAlignment.Center;
        Widgets.Add(picture);
    }
}
