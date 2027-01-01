#nullable enable
using System;
using System.Collections.Generic;
using ClassicUO.Renderer;
using Microsoft.Xna.Framework;

namespace ClassicUO.Game.UI.Controls;

/// <summary>An item's art in the middle of a box, made smaller when it doesn't fit but never larger</summary>
public sealed class ItemPicture : Control
{
    /// <summary>The server gump layout command that adds one</summary>
    public const string COMMAND = "itempicture";

    private const int PARTS = 7;

    private readonly ushort _graphic;
    private readonly ushort _hue;
    private readonly bool _isPartialHue;

    /// <param name="graphic">The item's art</param>
    /// <param name="hue">Its colour, or 0</param>
    /// <param name="box">Where it goes</param>
    public ItemPicture(ushort graphic, ushort hue, Rectangle box)
    {
        _graphic = graphic;
        _hue = hue;
        _isPartialHue = Client.Game?.UO?.FileManager?.TileData?.GetStaticTile(graphic).IsPartialHue ?? false;

        X = box.X;
        Y = box.Y;
        Width = box.Width;
        Height = box.Height;
        CanMove = true;
        AcceptMouseInput = false;
        WantUpdateSize = false;
        IsFromServer = true;
    }

    /// <summary>Reads "itempicture x y width height graphic hue"</summary>
    /// <param name="parts">The command and its values</param>
    /// <returns>The picture, or null when a value is missing or wrong</returns>
    public static ItemPicture? Create(List<string> parts)
    {
        if (parts.Count < PARTS
            || !int.TryParse(parts[1], out int x)
            || !int.TryParse(parts[2], out int y)
            || !int.TryParse(parts[3], out int width)
            || !int.TryParse(parts[4], out int height)
            || !ushort.TryParse(parts[5], out ushort graphic)
            || !ushort.TryParse(parts[6], out ushort hue)
            || width <= 0
            || height <= 0)
            return null;

        return new ItemPicture(graphic, hue, new Rectangle(x, y, width, height));
    }

    public override bool Draw(UltimaBatcher2D batcher, int x, int y)
    {
        ref readonly SpriteInfo art = ref Client.Game.UO.Arts.GetArt(_graphic);

        if (art.Texture == null)
            return false;

        Rectangle visible = Client.Game.UO.Arts.GetRealArtBounds(_graphic);

        if (visible.Width <= 0 || visible.Height <= 0)
            return false;

        Rectangle place = Fit(visible.Width, visible.Height, Width, Height, InternalScale);

        batcher.Draw(
            art.Texture,
            new Rectangle(x + place.X, y + place.Y, place.Width, place.Height),
            new Rectangle(art.UV.X + visible.X, art.UV.Y + visible.Y, visible.Width, visible.Height),
            ShaderHueTranslator.GetHueVector(_hue, _isPartialHue, Alpha)
        );

        return base.Draw(batcher, x, y);
    }

    /// <summary>Where a picture goes in a box: centred, with its shape kept</summary>
    /// <param name="width">The picture's width</param>
    /// <param name="height">The picture's height</param>
    /// <param name="boxWidth">The box's width</param>
    /// <param name="boxHeight">The box's height</param>
    /// <param name="largest">The most to scale the picture by</param>
    /// <returns>The place, from the box's top left corner</returns>
    internal static Rectangle Fit(int width, int height, int boxWidth, int boxHeight, double largest)
    {
        double scale = Math.Min(largest, Math.Min((double)boxWidth / width, (double)boxHeight / height));
        int fitWidth = Math.Max(1, (int)(width * scale));
        int fitHeight = Math.Max(1, (int)(height * scale));

        return new Rectangle((boxWidth - fitWidth) / 2, (boxHeight - fitHeight) / 2, fitWidth, fitHeight);
    }
}
