#nullable enable
using System;
using System.Collections.Generic;
using ClassicUO.Renderer;
using Microsoft.Xna.Framework;

namespace ClassicUO.Game.UI.Controls;

/// <summary>A gump graphic that covers a whole box: scaled with its shape kept, and cut off where it sticks out</summary>
public sealed class FillPicture : Control
{
    /// <summary>The server gump layout command that adds one</summary>
    public const string COMMAND = "picturefill";

    private const int PARTS = 7;

    private readonly ushort _graphic;
    private readonly ushort _hue;

    /// <param name="graphic">The gump graphic</param>
    /// <param name="hue">Its colour, or 0</param>
    /// <param name="box">The box it covers</param>
    public FillPicture(ushort graphic, ushort hue, Rectangle box)
    {
        _graphic = graphic;
        _hue = hue;

        X = box.X;
        Y = box.Y;
        Width = box.Width;
        Height = box.Height;
        CanMove = true;
        AcceptMouseInput = true;
        WantUpdateSize = false;
        IsFromServer = true;
    }

    /// <summary>Reads "picturefill x y width height graphic hue", where the hue counts as in "gumppic"</summary>
    /// <param name="parts">The command and its values</param>
    /// <returns>The picture, or null when a value is missing or wrong</returns>
    public static FillPicture? Create(List<string> parts)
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

        return new FillPicture(graphic, (ushort)(hue == 0 ? 0 : hue + 1), new Rectangle(x, y, width, height));
    }

    public override bool Draw(UltimaBatcher2D batcher, int x, int y)
    {
        ref readonly SpriteInfo picture = ref Client.Game.UO.Gumps.GetGump(_graphic);

        if (picture.Texture == null)
            return false;

        Rectangle part = Cover(picture.UV.Width, picture.UV.Height, Width, Height);
        part.Offset(picture.UV.X, picture.UV.Y);

        batcher.Draw(
            picture.Texture,
            new Rectangle(x, y, Width, Height),
            part,
            ShaderHueTranslator.GetHueVector(_hue, false, Alpha, true)
        );

        return base.Draw(batcher, x, y);
    }

    /// <summary>The part of a picture to show so that it fills a box: the largest with the box's shape, from the middle</summary>
    /// <param name="width">The picture's width</param>
    /// <param name="height">The picture's height</param>
    /// <param name="boxWidth">The box's width</param>
    /// <param name="boxHeight">The box's height</param>
    /// <returns>The part, from the picture's top left corner</returns>
    internal static Rectangle Cover(int width, int height, int boxWidth, int boxHeight)
    {
        double scale = Math.Min((double)width / boxWidth, (double)height / boxHeight);
        int partWidth = Math.Clamp((int)Math.Round(boxWidth * scale), 1, width);
        int partHeight = Math.Clamp((int)Math.Round(boxHeight * scale), 1, height);

        return new Rectangle((width - partWidth) / 2, (height - partHeight) / 2, partWidth, partHeight);
    }
}
