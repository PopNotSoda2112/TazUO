#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using ClassicUO.Configuration;
using ClassicUO.Utility.Logging;

namespace ClassicUO.Game.Managers.MapEditing;

/// <summary>The world editor's saved pieces of the map: one file each, named as the player named it</summary>
/// <param name="folder">Where they are kept. Made with the first one.</param>
public sealed class TemplateStore(string folder)
{
    /// <summary>The longest a name can be</summary>
    public const int MAX_NAME = 60;

    private const string EXTENSION = ".json";

    // Those Windows refuses, on every system, so that the files can be passed on
    private const string FORBIDDEN = "<>:\"/\\|?*";
    private static readonly string[] _devices = ["CON", "PRN", "AUX", "NUL"];

    /// <summary>The names, in alphabetical order</summary>
    /// <returns>A new list</returns>
    public List<string> Names()
    {
        var names = new List<string>();

        if (!Directory.Exists(folder))
            return names;

        try
        {
            foreach (string file in Directory.EnumerateFiles(folder, "*" + EXTENSION))
                names.Add(Path.GetFileNameWithoutExtension(file));
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            Log.Warn($"Couldn't read the world editor's templates: {e.Message}");
        }

        names.Sort(StringComparer.CurrentCultureIgnoreCase);

        return names;
    }

    /// <summary>Whether a name can be used for a file</summary>
    /// <param name="name">What was typed, without spaces around it</param>
    /// <returns>Whether <see cref="Save"/> takes it</returns>
    public static bool IsValidName(string name)
    {
        if (name.Length is 0 or > MAX_NAME || name[0] == '.' || name[^1] == '.' || name.Trim() != name)
            return false;

        string first = name.Split('.')[0].TrimEnd().ToUpperInvariant();

        if (Array.IndexOf(_devices, first) >= 0 || first.Length == 4 && (first.StartsWith("COM") || first.StartsWith("LPT")) && char.IsDigit(first[3]))
            return false;

        foreach (char letter in name)
        {
            if (char.IsControl(letter) || FORBIDDEN.Contains(letter))
                return false;
        }

        return true;
    }

    /// <summary>Whether there is one of that name, whatever its capitals</summary>
    /// <param name="name">The name</param>
    /// <returns>Whether saving would replace it</returns>
    public bool Exists(string name) => File.Exists(PathOf(name)) || Names().Exists(other => other.Equals(name, StringComparison.OrdinalIgnoreCase));

    /// <summary>Keeps a piece</summary>
    /// <param name="name">A valid name that isn't in use</param>
    /// <param name="template">The piece</param>
    /// <returns>Whether it was written</returns>
    public bool Save(string name, MapTemplate template)
    {
        if (!IsValidName(name) || Exists(name))
            return false;

        try
        {
            Directory.CreateDirectory(folder);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return false;
        }

        ConfigurationResolver.Save(template, PathOf(name), MapTemplateJsonContext.Default.MapTemplate);

        return File.Exists(PathOf(name));
    }

    /// <summary>Reads a piece</summary>
    /// <param name="name">One of <see cref="Names"/></param>
    /// <returns>The piece, or null when the file is gone or doesn't make sense</returns>
    public MapTemplate? Load(string name)
    {
        try
        {
            return ConfigurationResolver.Load(PathOf(name), MapTemplateJsonContext.Default.MapTemplate) is { } template && template.IsValid()
                ? template
                : null;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }

    /// <summary>Removes a piece for good</summary>
    /// <param name="name">One of <see cref="Names"/></param>
    /// <returns>Whether it is gone</returns>
    public bool Delete(string name)
    {
        try
        {
            File.Delete(PathOf(name));

            return true;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return false;
        }
    }

    private string PathOf(string name) => Path.Combine(folder, name + EXTENSION);
}
