#nullable enable
using System;
using System.Collections.Generic;
using ClassicUO.Assets;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace ClassicUO.Game.UI.Gumps
{
    /// <summary>
    /// Draws the picture of a turned paper map, with the land around the map filling the window's corners
    /// </summary>
    public static class PaperMapPicture
    {
        /// <summary>The most samples averaged into a pixel, along each axis</summary>
        private const int MAX_SAMPLES = 4;

        /// <summary>Makes the picture of a turned map from the game's files</summary>
        /// <param name="view">How the map lies in its window</param>
        /// <param name="facet">The world it shows, or null when the server didn't say</param>
        /// <param name="mapArea">The tiles the map itself covers</param>
        /// <param name="land">The tiles its corners may show, or null to leave them empty when the server didn't say</param>
        /// <returns>A texture of the window's size for the caller to dispose, or null without a picture of that world</returns>
        public static Texture2D? Load(PaperMapView view, int? facet, Rectangle mapArea, Rectangle? land)
        {
            uint[]? pixels = LoadPixels(Client.Game.UO.FileManager.MultiMaps, view, facet, mapArea, land);

            if (pixels == null)
                return null;

            var texture = new Texture2D(Client.Game.GraphicsDevice, view.Width, view.Height, false, SurfaceFormat.Color);
            texture.SetData(pixels);

            return texture;
        }

        /// <summary>Reads the part of the world the window shows, and draws it as <see cref="Render"/> does</summary>
        /// <returns>The window's pixels, or null without a picture of that world</returns>
        internal static uint[]? LoadPixels(MultiMapLoader loader, PaperMapView view, int? facet, Rectangle mapArea, Rectangle? land)
        {
            if (mapArea.Width <= 0 || mapArea.Height <= 0 || view.MapWidth <= 0 || view.MapHeight <= 0)
                return null;

            MultiMapInfo info;
            Rectangle pictureArea;
            Rectangle shown;

            if (facet.HasValue && loader.TryGetFacetSize(facet.Value, out int facetWidth, out int facetHeight))
            {
                var world = new Rectangle(0, 0, facetWidth, facetHeight);
                shown = Rectangle.Intersect(land ?? mapArea, world);
                pictureArea = Rectangle.Intersect(Rectangle.Union(shown, mapArea), Rectangle.Intersect(WindowArea(view, mapArea), world));

                info = loader.LoadFacet(
                    facet.Value,
                    view.MapWidth,
                    view.MapHeight,
                    pictureArea.Left,
                    pictureArea.Top,
                    pictureArea.Right,
                    pictureArea.Bottom
                );
            }
            else
            {
                pictureArea = shown = mapArea;
                info = loader.LoadMap(view.MapWidth, view.MapHeight, mapArea.Left, mapArea.Top, mapArea.Right, mapArea.Bottom);
            }

            if (info.Pixels.IsEmpty)
                return null;

            return Render(view, mapArea, shown, info.Pixels, info.Width, info.Height, pictureArea);
        }

        /// <summary>Draws a turned map</summary>
        /// <param name="view">How the map lies in its window</param>
        /// <param name="mapArea">The tiles the map itself covers, which always show</param>
        /// <param name="shown">The tiles that show outside it; the rest gets the colour of their border</param>
        /// <param name="picture">The world's pixels</param>
        /// <param name="pictureWidth">How many of them make a row</param>
        /// <param name="pictureHeight">How many rows there are</param>
        /// <param name="pictureArea">The tiles they cover</param>
        /// <returns>The window's pixels, row by row</returns>
        public static uint[] Render(
            PaperMapView view,
            Rectangle mapArea,
            Rectangle shown,
            ReadOnlySpan<uint> picture,
            int pictureWidth,
            int pictureHeight,
            Rectangle pictureArea
        )
        {
            uint[] pixels = new uint[view.Width * view.Height];
            uint empty = BorderColor(picture, pictureWidth, pictureHeight, pictureArea, shown);
            var tilesPerPoint = new Vector2((float)mapArea.Width / view.MapWidth, (float)mapArea.Height / view.MapHeight);
            float tilesPerPixel = Math.Max(tilesPerPoint.X, tilesPerPoint.Y) / view.Scale;
            int samples = Math.Clamp((int)Math.Ceiling(tilesPerPixel), 2, MAX_SAMPLES);

            for (int index = 0; index < pixels.Length; index++)
            {
                uint red = 0, green = 0, blue = 0, alpha = 0;

                for (int sample = 0; sample < samples * samples; sample++)
                {
                    Vector2 point = view.ToMap(
                        index % view.Width + (sample % samples + 0.5f) / samples,
                        index / view.Width + (sample / samples + 0.5f) / samples
                    );

                    int tileX = mapArea.X + (int)Math.Floor(point.X * tilesPerPoint.X);
                    int tileY = mapArea.Y + (int)Math.Floor(point.Y * tilesPerPoint.Y);
                    uint color = empty;

                    if (pictureArea.Contains(tileX, tileY) && (shown.Contains(tileX, tileY) || mapArea.Contains(tileX, tileY)))
                        color = PixelAt(picture, pictureWidth, pictureHeight, pictureArea, tileX, tileY);

                    red += color & 0xFF;
                    green += (color >> 8) & 0xFF;
                    blue += (color >> 16) & 0xFF;
                    alpha += color >> 24;
                }

                uint count = (uint)(samples * samples);
                pixels[index] = red / count | (green / count) << 8 | (blue / count) << 16 | (alpha / count) << 24;
            }

            return pixels;
        }

        /// <summary>The tiles a straight box around the whole window covers</summary>
        private static Rectangle WindowArea(PaperMapView view, Rectangle mapArea)
        {
            // The box around a square turned 45 degrees is as wide and high as the map's sides together
            int left = mapArea.X - (int)Math.Ceiling((float)view.MapHeight / 2 * mapArea.Width / view.MapWidth) - 1;
            int top = mapArea.Y - (int)Math.Ceiling((float)view.MapWidth / 2 * mapArea.Height / view.MapHeight) - 1;

            return new Rectangle(left, top, 2 * (mapArea.X - left) + mapArea.Width, 2 * (mapArea.Y - top) + mapArea.Height);
        }

        /// <summary>
        /// The commonest colour along the border of the shown tiles: the sea, or the rock around an underground land.
        /// Sides the picture stops short of don't count: they cut through land.
        /// </summary>
        private static uint BorderColor(ReadOnlySpan<uint> picture, int width, int height, Rectangle pictureArea, Rectangle shown)
        {
            var counts = new Dictionary<uint, int>();
            Rectangle area = Rectangle.Intersect(shown, pictureArea);

            for (int tileX = area.Left; tileX < area.Right; tileX++)
            {
                if (area.Top == shown.Top)
                    Count(counts, PixelAt(picture, width, height, pictureArea, tileX, area.Top));

                if (area.Bottom == shown.Bottom)
                    Count(counts, PixelAt(picture, width, height, pictureArea, tileX, area.Bottom - 1));
            }

            for (int tileY = area.Top; tileY < area.Bottom; tileY++)
            {
                if (area.Left == shown.Left)
                    Count(counts, PixelAt(picture, width, height, pictureArea, area.Left, tileY));

                if (area.Right == shown.Right)
                    Count(counts, PixelAt(picture, width, height, pictureArea, area.Right - 1, tileY));
            }

            uint commonest = 0;
            int most = 0;

            foreach ((uint color, int count) in counts)
            {
                if (count > most)
                    (commonest, most) = (color, count);
            }

            return commonest;
        }

        private static void Count(Dictionary<uint, int> counts, uint color) => counts[color] = counts.GetValueOrDefault(color) + 1;

        private static uint PixelAt(ReadOnlySpan<uint> picture, int width, int height, Rectangle pictureArea, int tileX, int tileY)
        {
            int column = (int)((long)(tileX - pictureArea.X) * width / pictureArea.Width);
            int row = (int)((long)(tileY - pictureArea.Y) * height / pictureArea.Height);

            return picture[row * width + column];
        }
    }
}
