#nullable enable
using System;
using System.Collections.Generic;
using ClassicUO.Assets;
using ClassicUO.Configuration;
using ClassicUO.Renderer;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace ClassicUO.Game.UI.Controls;

/// <summary>A soft glow that follows an item's outline, to draw behind its picture. Main thread only.</summary>
internal static class ItemGlow
{
    /// <summary>How far the glow reaches past the item, in art pixels</summary>
    internal const int REACH = 7;

    private const float DIAGONAL = 1.41f;

    private static readonly Color _color = new(120, 205, 255);

    // Opening a full chest can need many at once; the rest follow on the next frames
    private const int MAX_NEW_PER_FRAME = 4;

    private static uint _lastTicks;
    private static int _newThisFrame;

    // One small texture for each picture of gear seen glowing, of which there are at most a few hundred
    private static readonly Dictionary<ushort, Texture2D?> _textures = new();

    /// <summary>Draws the glow of an item's picture, as strong as the player's options say</summary>
    /// <param name="batcher">The renderer for this frame</param>
    /// <param name="graphic">The item's art</param>
    /// <param name="destination">Where the picture is drawn</param>
    /// <param name="artRegion">The part of the art drawn there, in art pixels</param>
    /// <param name="clip">The area the glow must stay inside, if any</param>
    public static void Draw(
        UltimaBatcher2D batcher,
        ushort graphic,
        Rectangle destination,
        Rectangle artRegion,
        Rectangle? clip = null
    )
    {
        if (artRegion.Width <= 0 || artRegion.Height <= 0 || GetTexture(batcher, graphic) is not { } texture)
            return;

        float scaleX = destination.Width / (float)artRegion.Width;
        float scaleY = destination.Height / (float)artRegion.Height;

        var glow = new Rectangle(
            destination.X - (int)MathF.Round((artRegion.X + REACH) * scaleX),
            destination.Y - (int)MathF.Round((artRegion.Y + REACH) * scaleY),
            (int)MathF.Round(texture.Width * scaleX),
            (int)MathF.Round(texture.Height * scaleY)
        );

        Rectangle visible = clip.HasValue ? Rectangle.Intersect(glow, clip.Value) : glow;

        if (visible.Width <= 0 || visible.Height <= 0)
            return;

        var source = new Rectangle(
            (int)((visible.X - glow.X) / scaleX),
            (int)((visible.Y - glow.Y) / scaleY),
            Math.Max(1, (int)(visible.Width / scaleX)),
            Math.Max(1, (int)(visible.Height / scaleY))
        );

        float strength = Math.Clamp(ProfileManager.CurrentProfile.TransmogrifyGlowStrength, 0, 100) / 100f;
        batcher.Draw(texture, visible, source, ShaderHueTranslator.GetHueVector(0, false, strength));
    }

    /// <summary>
    /// The strength of the glow at each pixel of the art and the <see cref="REACH"/> around it: full on the item, and
    /// fading to nothing with the distance from it
    /// </summary>
    /// <param name="pixels">RGBA pixels of the art</param>
    /// <param name="width">Its width</param>
    /// <param name="height">Its height</param>
    /// <returns>Strengths from 0 to 1, in rows of <paramref name="width"/> plus twice the reach.</returns>
    internal static float[] BuildStrengths(ReadOnlySpan<uint> pixels, int width, int height)
    {
        int glowWidth = width + REACH * 2;
        int glowHeight = height + REACH * 2;
        float[] distances = new float[glowWidth * glowHeight];
        Array.Fill(distances, REACH);

        for (int y = 0; y < height; y++)
        {
            for (int x = 0; x < width; x++)
            {
                if ((pixels[y * width + x] & 0xFF000000u) != 0)
                    distances[(y + REACH) * glowWidth + x + REACH] = 0f;
            }
        }

        SpreadDistances(distances, glowWidth, glowHeight);

        for (int i = 0; i < distances.Length; i++)
        {
            float nearness = 1f - distances[i] / REACH;
            distances[i] = nearness * nearness;
        }

        return distances;
    }

    /// <summary>
    /// Fills in the distance to the nearest zero with one sweep down and one back up, each comparing a pixel with the
    /// neighbours its sweep has already passed
    /// </summary>
    private static void SpreadDistances(float[] distances, int width, int height)
    {
        for (int index = 0; index < distances.Length; index++)
            Relax(index, -1);

        for (int index = distances.Length - 1; index >= 0; index--)
            Relax(index, 1);

        return;

        void Relax(int index, int direction)
        {
            int x = index % width;
            int row = index / width + direction;
            float nearest = distances[index];

            if (x + direction >= 0 && x + direction < width)
                nearest = Math.Min(nearest, distances[index + direction] + 1f);

            if (row >= 0 && row < height)
            {
                int start = row * width;
                nearest = Math.Min(nearest, distances[start + x] + 1f);

                if (x > 0)
                    nearest = Math.Min(nearest, distances[start + x - 1] + DIAGONAL);

                if (x < width - 1)
                    nearest = Math.Min(nearest, distances[start + x + 1] + DIAGONAL);
            }

            distances[index] = nearest;
        }
    }

    private static Texture2D? GetTexture(UltimaBatcher2D batcher, ushort graphic)
    {
        if (_textures.TryGetValue(graphic, out Texture2D? texture))
            return texture;

        if (_lastTicks != Time.Ticks)
        {
            _lastTicks = Time.Ticks;
            _newThisFrame = 0;
        }

        if (_newThisFrame++ >= MAX_NEW_PER_FRAME)
            return null;

        return _textures[graphic] = CreateTexture(batcher, graphic);
    }

    private static Texture2D? CreateTexture(UltimaBatcher2D batcher, ushort graphic)
    {
        ArtInfo art = Client.Game.UO.Arts.GetArtPixels(graphic);

        if (art.Width <= 0 || art.Height <= 0 || art.Pixels.Length < art.Width * art.Height)
            return null;

        float[] strengths = BuildStrengths(art.Pixels, art.Width, art.Height);
        var colors = new Color[strengths.Length];

        // Premultiplied, as the batcher blends
        for (int i = 0; i < colors.Length; i++)
            colors[i] = _color * strengths[i];

        var texture = new Texture2D(
            batcher.GraphicsDevice,
            art.Width + REACH * 2,
            art.Height + REACH * 2,
            false,
            SurfaceFormat.Color
        );
        texture.SetData(colors);

        return texture;
    }
}
