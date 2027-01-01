#nullable enable
using System;
using System.Collections.Generic;
using ClassicUO.Game.GameObjects;
using ClassicUO.Renderer;
using Microsoft.Xna.Framework;

namespace ClassicUO.Game.UI.Controls;

/// <summary>Someone's paperdoll figure, as large as fits in a box. It follows what they wear while it's shown.</summary>
public sealed class PaperdollPicture : Control
{
    /// <summary>The server gump layout command that adds one</summary>
    public const string COMMAND = "paperdollpicture";

    private const int PARTS = 6;

    /// <summary>
    /// The part of a paperdoll to show: a person in the middle, with room for tall hats. Only long weapons and the widest
    /// wings go past it. A fixed part keeps the figure in place when their clothes change.
    /// </summary>
    private static readonly Rectangle _figure = new(4, 34, 172, 198);

    private readonly PaperDollInteractable _doll;
    private int _look;

    /// <param name="serial">Whose paperdoll</param>
    /// <param name="box">Where it goes</param>
    public PaperdollPicture(uint serial, Rectangle box)
    {
        LocalSerial = serial;
        _doll = new PaperDollInteractable(0, 0, serial, null);

        X = box.X;
        Y = box.Y;
        Width = box.Width;
        Height = box.Height;
        CanMove = true;
        AcceptMouseInput = false;
        WantUpdateSize = false;
        IsFromServer = true;
    }

    /// <summary>Reads "paperdollpicture x y width height serial"</summary>
    /// <param name="parts">The command and its values</param>
    /// <returns>The picture, or null when a value is missing or wrong</returns>
    public static PaperdollPicture? Create(List<string> parts)
    {
        if (parts.Count < PARTS
            || !int.TryParse(parts[1], out int x)
            || !int.TryParse(parts[2], out int y)
            || !int.TryParse(parts[3], out int width)
            || !int.TryParse(parts[4], out int height)
            || !uint.TryParse(parts[5], out uint serial)
            || !SerialHelper.IsMobile(serial)
            || width <= 0
            || height <= 0)
            return null;

        return new PaperdollPicture(serial, new Rectangle(x, y, width, height));
    }

    public override void Update()
    {
        base.Update();

        // The doll disposes itself when its mobile is gone, so without one the last picture stays as it was
        if (IsDisposed || World.Instance?.Mobiles.Get(LocalSerial) is not { IsDestroyed: false } mobile)
            return;

        int look = LookOf(mobile);

        if (look != _look)
        {
            _look = look;
            _doll.RequestUpdate();
        }

        _doll.Update();
    }

    public override bool Draw(UltimaBatcher2D batcher, int x, int y)
    {
        Rectangle place = ItemPicture.Fit(_figure.Width, _figure.Height, Width, Height, double.MaxValue);

        for (int i = 0; i < _doll.Children.Count; i++)
        {
            if (_doll.Children[i] is not GumpPic layer)
                continue;

            ref readonly SpriteInfo art = ref Client.Game.UO.Gumps.GetGump(layer.Graphic);

            if (art.Texture == null)
                continue;

            var shown = Rectangle.Intersect(_figure, new Rectangle(0, 0, art.UV.Width, art.UV.Height));

            if (shown.IsEmpty)
                continue;

            Rectangle target = Enlarge(shown, _figure, place);
            target.Offset(x, y);
            shown.Offset(art.UV.X, art.UV.Y);

            batcher.Draw(
                art.Texture,
                target,
                shown,
                ShaderHueTranslator.GetHueVector(layer.Hue, layer.IsPartialHue, Alpha, true)
            );
        }

        return base.Draw(batcher, x, y);
    }

    public override void Dispose()
    {
        _doll.Dispose();
        base.Dispose();
    }

    /// <summary>Where part of an area lands when the area is drawn at another size</summary>
    /// <param name="part">The part, in the area's own coordinates</param>
    /// <param name="area">The whole area</param>
    /// <param name="place">Where the whole area is drawn</param>
    /// <returns>Where the part goes</returns>
    internal static Rectangle Enlarge(Rectangle part, Rectangle area, Rectangle place)
    {
        int left = place.X + (part.Left - area.X) * place.Width / area.Width;
        int top = place.Y + (part.Top - area.Y) * place.Height / area.Height;
        int right = place.X + (part.Right - area.X) * place.Width / area.Width;
        int bottom = place.Y + (part.Bottom - area.Y) * place.Height / area.Height;

        return new Rectangle(left, top, right - left, bottom - top);
    }

    private static int LookOf(Mobile mobile)
    {
        var look = new HashCode();
        look.Add(mobile.Graphic);
        look.Add(mobile.Hue);
        look.Add(mobile.IsFemale);

        for (LinkedObject? entry = mobile.Items; entry != null; entry = entry.Next)
        {
            if (entry is not Item item)
                continue;

            look.Add(item.Serial);
            look.Add(item.Graphic);
            look.Add(item.Hue);
            look.Add(item.Layer);
        }

        return look.ToHashCode();
    }
}
