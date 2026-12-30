#nullable enable
using System;
using Microsoft.Xna.Framework;

namespace ClassicUO.Game.UI.Gumps
{
    /// <summary>
    /// Where the points of a paper map (treasure map, sea chart) lie in its window: straight, or turned like the world map
    /// </summary>
    public sealed class PaperMapView
    {
        /// <summary>The widest a turned map gets; larger ones are drawn smaller</summary>
        private const float MAX_TURNED_SIZE = 500f;

        private static readonly float _diagonal = (float)Math.Sqrt(0.5);

        /// <param name="mapWidth">Width the server gives the map, which its pins are measured in</param>
        /// <param name="mapHeight">Height the server gives the map</param>
        /// <param name="turned">Whether north points to the upper right, as in the game world</param>
        public PaperMapView(int mapWidth, int mapHeight, bool turned)
        {
            MapWidth = mapWidth;
            MapHeight = mapHeight;
            IsTurned = turned;

            if (!turned)
            {
                Width = mapWidth;
                Height = mapHeight;

                return;
            }

            float size = (mapWidth + mapHeight) * _diagonal;
            Scale = Math.Min(1f, MAX_TURNED_SIZE / Math.Max(1f, size));
            Width = Height = (int)Math.Ceiling(size * Scale);
        }

        public int MapWidth { get; }
        public int MapHeight { get; }
        public bool IsTurned { get; }

        /// <summary>Size of a map pixel in the window</summary>
        public float Scale { get; } = 1f;

        /// <summary>Width the map takes up in the window</summary>
        public int Width { get; }

        /// <summary>Height the map takes up in the window</summary>
        public int Height { get; }

        /// <summary>From a point on the map to its place in the window</summary>
        public Point ToWindow(int mapX, int mapY)
        {
            if (!IsTurned)
                return new Point(mapX, mapY);

            float offsetX = mapX - MapWidth / 2f;
            float offsetY = mapY - MapHeight / 2f;

            return new Point(
                (int)Math.Round((offsetX - offsetY) * _diagonal * Scale + Width / 2f),
                (int)Math.Round((offsetX + offsetY) * _diagonal * Scale + Height / 2f)
            );
        }

        /// <summary>From a place in the window to where that is on the map, beyond its edges in a turned map's corners</summary>
        public Vector2 ToMap(float windowX, float windowY)
        {
            if (!IsTurned)
                return new Vector2(windowX, windowY);

            float offsetX = (windowX - Width / 2f) / Scale;
            float offsetY = (windowY - Height / 2f) / Scale;

            return new Vector2(
                (offsetX + offsetY) * _diagonal + MapWidth / 2f,
                (offsetY - offsetX) * _diagonal + MapHeight / 2f
            );
        }

        /// <summary>From a place in the window to the point on the map</summary>
        /// <returns>False in the corners around a turned map, where the server takes no pins</returns>
        public bool TryToMap(int windowX, int windowY, out Point point)
        {
            Vector2 place = ToMap(windowX, windowY);

            point = new Point(
                Math.Clamp((int)Math.Round(place.X), 0, Math.Max(0, MapWidth - 1)),
                Math.Clamp((int)Math.Round(place.Y), 0, Math.Max(0, MapHeight - 1))
            );

            return place.X >= 0 && place.X < MapWidth && place.Y >= 0 && place.Y < MapHeight;
        }
    }
}
