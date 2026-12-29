#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using ClassicUO.Utility;
using ClassicUO.Utility.Logging;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace ClassicUO.Game.Managers.MapEditing;

/// <summary>Reads and writes the pictures for the world editor's height maps. Main thread only.</summary>
public static class HeightMapFiles
{
    /// <summary>The most pixels a picture can be wide or high. An area is far smaller, and a larger one would stop the game for a while.</summary>
    public const int MAX_SIZE = 8192;

    private static readonly string[] _endings = [".png", ".jpg", ".jpeg", ".bmp"];

    private static string Folder => Path.Combine(CUOEnviroment.ExecutablePath, "Data", "WorldEditorHeightMaps");

    /// <summary>The pictures in the folder</summary>
    /// <returns>The names of the files, in alphabetical order</returns>
    public static List<string> Names()
    {
        var names = new List<string>();

        try
        {
            foreach (string file in Directory.Exists(Folder) ? Directory.GetFiles(Folder) : [])
            {
                if (Array.IndexOf(_endings, Path.GetExtension(file).ToLowerInvariant()) >= 0)
                    names.Add(Path.GetFileName(file));
            }
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            Log.Warn($"Couldn't list the height maps: {e.Message}");
        }

        names.Sort(StringComparer.CurrentCultureIgnoreCase);

        return names;
    }

    /// <summary>Opens the folder outside the game, to put pictures in</summary>
    public static void OpenFolder()
    {
        try
        {
            Directory.CreateDirectory(Folder);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            Log.Warn($"Couldn't make the folder for height maps: {e.Message}");

            return;
        }

        FileSystemHelper.OpenFileWithDefaultApp(Folder);
    }

    /// <summary>Reads a picture</summary>
    /// <param name="name">One of <see cref="Names"/></param>
    /// <returns>The heights, or null when it isn't a picture that can be read</returns>
    public static HeightMap? Load(string name)
    {
        try
        {
            using FileStream stream = File.OpenRead(Path.Combine(Folder, name));
            Texture2D.TextureDataFromStreamEXT(stream, out int width, out int height, out byte[] pixels);

            if (width > MAX_SIZE || height > MAX_SIZE)
                return null;

            return HeightMap.FromPixels(width, height, pixels);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or ArgumentException or OutOfMemoryException or OverflowException)
        {
            Log.Warn($"Couldn't read the height map {name}: {e.Message}");

            return null;
        }
    }

    /// <summary>Makes a texture, for showing one or for saving it</summary>
    /// <param name="width">How many pixels wide</param>
    /// <param name="height">How many pixels high</param>
    /// <param name="light">The lightness from 0 to 255, one row after another</param>
    /// <returns>The texture, which the caller has to dispose of</returns>
    public static Texture2D ToTexture(int width, int height, ReadOnlySpan<float> light)
    {
        var colours = new Color[light.Length];

        for (int i = 0; i < colours.Length; i++)
        {
            int value = (int)MathF.Round(light[i]);
            colours[i] = new Color(value, value, value);
        }

        var texture = new Texture2D(Client.Game.GraphicsDevice, width, height);
        texture.SetData(colours);

        return texture;
    }

    /// <summary>Writes a picture, named after the time</summary>
    /// <param name="width">How many pixels wide</param>
    /// <param name="height">How many pixels high</param>
    /// <param name="light">The lightness from 0 to 255, one row after another</param>
    /// <returns>The file's name, or null when it couldn't be written</returns>
    public static string? Save(int width, int height, ReadOnlySpan<float> light)
    {
        string time = $"heights {DateTime.Now:yyyy-MM-dd HH.mm.ss}", name = $"{time}.png";

        try
        {
            Directory.CreateDirectory(Folder);

            for (int i = 2; File.Exists(Path.Combine(Folder, name)); i++)
                name = $"{time} ({i}).png";

            using Texture2D texture = ToTexture(width, height, light);
            using var picture = new MemoryStream();
            texture.SaveAsPng(picture, width, height);

            // Under another name until it is whole, so that a full disk leaves no half picture in the list
            string unfinished = Path.Combine(Folder, $"{name}.tmp");
            File.WriteAllBytes(unfinished, picture.ToArray());
            File.Move(unfinished, Path.Combine(Folder, name));

            return name;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            Log.Warn($"Couldn't write the height map {name}: {e.Message}");

            return null;
        }
    }
}
