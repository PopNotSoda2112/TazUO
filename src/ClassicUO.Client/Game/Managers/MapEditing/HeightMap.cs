#nullable enable
using System;

namespace ClassicUO.Game.Managers.MapEditing;

/// <summary>A picture that stands for heights: the lighter a spot, the higher the ground. It lies as the world map does, north up.</summary>
public sealed class HeightMap
{
    private const int BYTES_PER_PIXEL = 4;

    private readonly byte[] _light;

    /// <summary>Takes the lightness of every pixel</summary>
    /// <param name="width">How many pixels wide</param>
    /// <param name="height">How many pixels high</param>
    /// <param name="light">From 0 for black to 255 for white, one row after another</param>
    /// <exception cref="ArgumentException">They don't fit together</exception>
    public HeightMap(int width, int height, byte[] light)
    {
        if (width < 1 || height < 1 || light.Length != width * height)
            throw new ArgumentException("The pixels don't fit the size", nameof(light));

        Width = width;
        Height = height;
        _light = light;
    }

    /// <summary>How many pixels wide</summary>
    public int Width { get; }

    /// <summary>How many pixels high</summary>
    public int Height { get; }

    /// <summary>Makes one from a colour picture, by how light each colour looks. What can be seen through counts as darker.</summary>
    /// <param name="width">How many pixels wide</param>
    /// <param name="height">How many pixels high</param>
    /// <param name="pixels">Red, green, blue and alpha of each</param>
    /// <returns>The heights</returns>
    /// <exception cref="ArgumentException">They don't fit together</exception>
    public static HeightMap FromPixels(int width, int height, ReadOnlySpan<byte> pixels)
    {
        var light = new byte[pixels.Length / BYTES_PER_PIXEL];

        for (int i = 0; i < light.Length; i++)
        {
            ReadOnlySpan<byte> pixel = pixels.Slice(i * BYTES_PER_PIXEL, BYTES_PER_PIXEL);

            // How strongly the eye takes red, green and blue, in thousandths. They add up, so grey stays exactly what it is.
            light[i] = (byte)((pixel[0] * 299 + pixel[1] * 587 + pixel[2] * 114) / 1000 * pixel[3] / byte.MaxValue);
        }

        return new HeightMap(width, height, light);
    }

    /// <summary>Stretches or shrinks it to another size</summary>
    /// <param name="width">How many values wide</param>
    /// <param name="height">How many values high</param>
    /// <returns>The lightness from 0 to 255, one row after another</returns>
    public float[] Fit(int width, int height)
    {
        // One direction after the other: a large picture would take long otherwise
        var narrowed = new float[width * Height];

        for (int y = 0; y < Height; y++)
        {
            for (int x = 0; x < width; x++)
            {
                int row = y;
                narrowed[y * width + x] = Sample(Width, width, x, at => _light[row * Width + at]);
            }
        }

        var fitted = new float[width * height];

        for (int x = 0; x < width; x++)
        {
            for (int y = 0; y < height; y++)
            {
                int column = x;
                fitted[y * width + x] = Sample(Height, height, y, at => narrowed[at * width + column]);
            }
        }

        return fitted;
    }

    // Shrinking takes the average of all that falls on one place; stretching goes evenly from the one pixel to the next
    private static float Sample(int from, int to, int at, Func<int, float> read)
    {
        double scale = (double)from / to;

        if (scale <= 1)
        {
            double middle = Math.Clamp((at + 0.5) * scale - 0.5, 0, from - 1);
            int before = (int)middle, after = Math.Min(before + 1, from - 1);
            double part = middle - before;

            return (float)(read(before) * (1 - part) + read(after) * part);
        }

        double start = at * scale, end = Math.Min(start + scale, from), sum = 0;

        for (int i = (int)start; i < end; i++)
            sum += read(i) * (Math.Min(i + 1, end) - Math.Max(i, start));

        return (float)(sum / (end - start));
    }
}
