#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using ClassicUO.Assets;
using ClassicUO.Renderer;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace ClassicUO.Game.UI.Controls;

/// <summary>A whole house from the multi files in the middle of a box, made smaller when it doesn't fit but never larger</summary>
public sealed class HousePicture : Control
{
    /// <summary>The server gump layout command that adds one</summary>
    public const string COMMAND = "housepicture";

    private const int PARTS = 6;
    private const int HALF_TILE = 22;
    private const int Z_STEP = 4;

    private readonly Rectangle _box;
    private Texture2D? _texture;
    private bool _isComposed;

    /// <param name="multi">The house's number in the multi files</param>
    /// <param name="box">Where it goes</param>
    public HousePicture(ushort multi, Rectangle box)
    {
        Multi = multi;
        _box = box;

        X = box.X;
        Y = box.Y;
        Width = box.Width;
        Height = box.Height;
        CanMove = true;
        AcceptMouseInput = false;
        WantUpdateSize = false;
        IsFromServer = true;
    }

    /// <summary>The house's number in the multi files</summary>
    public ushort Multi { get; }

    /// <summary>Reads "housepicture x y width height multi"</summary>
    /// <param name="parts">The command and its values</param>
    /// <returns>The picture, or null when a value is missing or wrong</returns>
    public static HousePicture? Create(List<string> parts)
    {
        if (parts.Count < PARTS
            || !int.TryParse(parts[1], out int x)
            || !int.TryParse(parts[2], out int y)
            || !int.TryParse(parts[3], out int width)
            || !int.TryParse(parts[4], out int height)
            || !ushort.TryParse(parts[5], out ushort multi)
            || multi >= MultiLoader.MAX_MULTI_DATA_INDEX_COUNT
            || width <= 0
            || height <= 0)
            return null;

        return new HousePicture(multi, new Rectangle(x, y, width, height));
    }

    public override bool Draw(UltimaBatcher2D batcher, int x, int y)
    {
        if (!_isComposed)
        {
            _isComposed = true;
            _texture = CreateTexture();
        }

        if (_texture == null)
            return false;

        Rectangle place = ItemPicture.Fit(_texture.Width, _texture.Height, Width, Height, InternalScale);

        batcher.Draw(
            _texture,
            new Rectangle(x + place.X, y + place.Y, place.Width, place.Height),
            new Rectangle(0, 0, _texture.Width, _texture.Height),
            ShaderHueTranslator.GetHueVector(0, false, Alpha)
        );

        return base.Draw(batcher, x, y);
    }

    public override void Dispose()
    {
        _texture?.Dispose();
        _texture = null;
        _isComposed = true;
        base.Dispose();
    }

    /// <summary>Puts a house together as it looks in the world, and shrinks it to fit a box</summary>
    /// <param name="pieces">Its pieces, from back to front</param>
    /// <param name="artOf">Gives the picture of a piece</param>
    /// <param name="boxWidth">The box's width</param>
    /// <param name="boxHeight">The box's height</param>
    /// <returns>The picture without empty space around it; its size is zero when there's nothing to show</returns>
    internal static Picture Compose(IReadOnlyList<MultiInfo> pieces, Func<ushort, Picture> artOf, int boxWidth, int boxHeight)
    {
        var placed = new List<(Picture Art, int X, int Y)>(pieces.Count);
        int left = int.MaxValue, top = int.MaxValue, right = int.MinValue, bottom = int.MinValue;

        foreach (MultiInfo piece in pieces)
        {
            Picture art = artOf(piece.ID);

            if (art.Width <= 0 || art.Height <= 0)
                continue;

            int x = (piece.X - piece.Y) * HALF_TILE - art.Width / 2;
            int y = (piece.X + piece.Y) * HALF_TILE - piece.Z * Z_STEP - art.Height;

            placed.Add((art, x, y));
            left = Math.Min(left, x);
            top = Math.Min(top, y);
            right = Math.Max(right, x + art.Width);
            bottom = Math.Max(bottom, y + art.Height);
        }

        if (placed.Count == 0)
            return default;

        var whole = new Picture(new uint[(right - left) * (bottom - top)], right - left, bottom - top);

        foreach ((Picture art, int x, int y) in placed)
            Stamp(art, whole, x - left, y - top);

        Rectangle used = UsedPart(whole);

        if (used.IsEmpty)
            return default;

        Rectangle place = ItemPicture.Fit(used.Width, used.Height, boxWidth, boxHeight, 1);

        return Shrink(whole, used, place.Width, place.Height);
    }

    private Texture2D? CreateTexture()
    {
        TileDataLoader tiles = Client.Game.UO.FileManager.TileData;
        var arts = new Dictionary<ushort, Picture>();

        MultiInfo[] pieces =
        [
            .. Client.Game.UO.FileManager.Multis.GetMultis(Multi)
                .Where(piece => piece.IsVisible)
                .OrderBy(piece => piece.X + piece.Y)
                .ThenBy(piece => Priority(piece, in tiles.StaticData[piece.ID]))
        ];

        Picture picture = Compose(pieces, ArtOf, _box.Width, _box.Height);

        if (picture.Width <= 0)
            return null;

        var texture = new Texture2D(Client.Game.GraphicsDevice, picture.Width, picture.Height, false, SurfaceFormat.Color);
        texture.SetData(picture.Pixels);

        return texture;

        Picture ArtOf(ushort graphic)
        {
            if (!arts.TryGetValue(graphic, out Picture art))
            {
                ArtInfo info = Client.Game.UO.Arts.GetArtPixels(graphic);
                arts[graphic] = art = new Picture(info.Pixels.ToArray(), info.Width, info.Height);
            }

            return art;
        }
    }

    /// <summary>What goes over what on one tile, as in the world</summary>
    private static int Priority(MultiInfo piece, in StaticTiles tile) =>
        piece.Z + (tile.IsBackground ? -1 : 0) + (tile.Height > 0 ? 1 : 0);

    private static void Stamp(Picture art, Picture onto, int x, int y)
    {
        for (int row = 0; row < art.Height; row++)
        {
            ReadOnlySpan<uint> from = art.Pixels.AsSpan(row * art.Width, art.Width);
            Span<uint> to = onto.Pixels.AsSpan((y + row) * onto.Width + x, art.Width);

            for (int i = 0; i < from.Length; i++)
            {
                if (from[i] != 0)
                    to[i] = from[i];
            }
        }
    }

    private static Rectangle UsedPart(Picture picture)
    {
        int left = picture.Width, top = -1, right = -1, bottom = -1;

        for (int y = 0; y < picture.Height; y++)
        {
            ReadOnlySpan<uint> row = picture.Pixels.AsSpan(y * picture.Width, picture.Width);
            int first = row.IndexOfAnyExcept(0u);

            if (first < 0)
                continue;

            if (top < 0)
                top = y;

            bottom = y;
            left = Math.Min(left, first);
            right = Math.Max(right, row.LastIndexOfAnyExcept(0u));
        }

        return top < 0 ? Rectangle.Empty : new Rectangle(left, top, right - left + 1, bottom - top + 1);
    }

    /// <summary>Averages the pixels that fall together, which leaves colours multiplied by their alpha as the batcher wants</summary>
    private static Picture Shrink(Picture picture, Rectangle part, int width, int height)
    {
        uint[] pixels = new uint[width * height];

        for (int y = 0; y < height; y++)
        {
            int top = part.Y + y * part.Height / height;
            int bottom = part.Y + (y + 1) * part.Height / height;

            for (int x = 0; x < width; x++)
            {
                int left = part.X + x * part.Width / width;
                int right = part.X + (x + 1) * part.Width / width;
                uint a = 0, b = 0, c = 0, d = 0;

                for (int row = top; row < bottom; row++)
                {
                    foreach (uint pixel in picture.Pixels.AsSpan(row * picture.Width + left, right - left))
                    {
                        a += pixel & 0xFF;
                        b += pixel >> 8 & 0xFF;
                        c += pixel >> 16 & 0xFF;
                        d += pixel >> 24;
                    }
                }

                uint count = (uint)((bottom - top) * (right - left));
                pixels[y * width + x] = a / count | b / count << 8 | c / count << 16 | d / count << 24;
            }
        }

        return new Picture(pixels, width, height);
    }

    /// <summary>A picture's pixels, row by row</summary>
    /// <param name="Pixels">The colours</param>
    /// <param name="Width">Its width</param>
    /// <param name="Height">Its height</param>
    internal readonly record struct Picture(uint[] Pixels, int Width, int Height);
}
