#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Microsoft.Xna.Framework;
using static ClassicUO.Game.UI.Gumps.WorldMapGump;

namespace ClassicUO.Game.UI.Gumps;

/// <summary>
/// One marker as a line of a marker file: <c>X,Y,MapId,Name,Icon,Color,Zoom</c>, and <c>,Note</c> if there is one. The
/// player's markers (.usr) and editable marker files (.csv) share it.
/// </summary>
internal static class MapMarkerLine
{
    /// <summary>The longest name of a marker</summary>
    public const int MAX_NAME = 40;

    /// <summary>The longest note of a marker</summary>
    public const int MAX_NOTE = 200;

    private const int MAX_COORDINATE = 4;
    private const int MAX_COLOR = 10;
    private const int ZOOM_COLUMN = 6;
    private const int NOTE_COLUMN = 7;
    private const int DEFAULT_ZOOM = 3;

    // Written for markers without a zoom level
    private const int NO_ZOOM = 4;

    private static readonly Dictionary<string, Color> _colors = new()
    {
        { "red", Color.Red },
        { "orange", Color.Orange },
        { "green", Color.Green },
        { "blue", Color.Blue },
        { "purple", Color.Purple },
        { "black", Color.Black },
        { "yellow", Color.Yellow },
        { "white", Color.White },
        { "none", Color.Transparent }
    };

    /// <summary>Reads a marker, without the picture of its icon</summary>
    /// <param name="columns">The line's columns</param>
    /// <returns>The marker.</returns>
    /// <exception cref="FormatException">A number isn't one.</exception>
    /// <exception cref="IndexOutOfRangeException">Columns are missing.</exception>
    public static WMapMarker Parse(string[] columns)
    {
        string color = Truncate(columns[5], MAX_COLOR);

        return new WMapMarker
        {
            X = int.Parse(Truncate(columns[0], MAX_COORDINATE)),
            Y = int.Parse(Truncate(columns[1], MAX_COORDINATE)),
            MapId = int.Parse(columns[2]),
            Name = Truncate(columns[3], MAX_NAME),
            MarkerIconName = MarkerIconKey.Normalize(columns[4]),
            Color = GetColor(color),
            ColorName = color,
            ZoomIndex = ReadZoom(columns),
            Note = ReadNote(columns)
        };
    }

    /// <summary>Writes a marker</summary>
    /// <param name="marker">The marker</param>
    /// <returns>The line, without its end.</returns>
    public static string Write(WMapMarker marker)
    {
        int zoom = marker.ZoomIndex > 0 ? marker.ZoomIndex : NO_ZOOM;
        string line = $"{marker.X},{marker.Y},{marker.MapId},{marker.Name},{marker.MarkerIconName},{marker.ColorName},{zoom}";

        // Encoded, since a note may hold commas and line breaks
        return string.IsNullOrWhiteSpace(marker.Note) ? line : $"{line},{Uri.EscapeDataString(CleanNote(marker.Note))}";
    }

    /// <summary>
    /// Changes the lines of a file as a list of markers changed. Lines that aren't about those markers stay as they are:
    /// some can't be read, and another client may have added some.
    /// </summary>
    /// <param name="lines">The lines of the file, which are changed</param>
    /// <param name="before">The markers before</param>
    /// <param name="after">The markers after; the ones that didn't change are the same objects</param>
    public static void Merge(List<string> lines, List<WMapMarker> before, List<WMapMarker> after)
    {
        Queue<WMapMarker> added = new(after.Except(before));

        foreach (WMapMarker gone in before.Except(after))
        {
            string line = Write(gone);
            int index = lines.FindIndex(other => Rewrite(other) == line);

            if (index < 0)
                continue;

            // An edited marker keeps its place
            if (added.TryDequeue(out WMapMarker? edited))
                lines[index] = Write(edited);
            else
                lines.RemoveAt(index);
        }

        lines.AddRange(added.Select(Write));
    }

    /// <summary>Writes a file so that a failure leaves the old one whole</summary>
    /// <param name="path">The file</param>
    /// <param name="lines">Its lines</param>
    /// <exception cref="IOException">It could not be written.</exception>
    public static void WriteFile(string path, IEnumerable<string> lines)
    {
        string newFile = path + ".new";
        File.WriteAllLines(newFile, lines);
        File.Move(newFile, path, true);
    }

    /// <summary>Reads the zoom level of a line</summary>
    /// <param name="columns">The line's columns</param>
    /// <returns>The usual level when it isn't there, as when a comma in an old name moved the columns.</returns>
    public static int ReadZoom(string[] columns) =>
        columns.Length > ZOOM_COLUMN && int.TryParse(columns[ZOOM_COLUMN], out int zoom) ? zoom : DEFAULT_ZOOM;

    /// <summary>Reads the note of a line</summary>
    /// <param name="columns">The line's columns</param>
    /// <returns>The note, or empty for a line without one.</returns>
    public static string ReadNote(string[] columns) =>
        columns.Length > NOTE_COLUMN && int.TryParse(columns[ZOOM_COLUMN], out _) ? Uri.UnescapeDataString(columns[NOTE_COLUMN]) : string.Empty;

    /// <summary>Makes a name fit for a line</summary>
    /// <param name="name">What the player typed</param>
    /// <returns>The name without commas and line breaks, and not too long.</returns>
    public static string CleanName(string name) =>
        Truncate(name.Replace(",", string.Empty).ReplaceLineEndings(" ").Trim(), MAX_NAME);

    /// <summary>Makes a note fit for a line</summary>
    /// <param name="note">What the player typed</param>
    /// <returns>The note, not too long.</returns>
    public static string CleanNote(string note) => Truncate(note.Trim(), MAX_NOTE);

    /// <summary>The colour of a name in a marker file</summary>
    /// <param name="name">The name</param>
    /// <returns>Transparent for none, and white for a name that isn't known.</returns>
    public static Color GetColor(string name) => _colors.TryGetValue(name, out Color color) ? color : Color.White;

    // The line as this would write it, or null for one it can't read
    private static string? Rewrite(string line)
    {
        try
        {
            return Write(Parse(line.Split(',')));
        }
        catch (Exception e) when (e is FormatException or IndexOutOfRangeException or OverflowException)
        {
            return null;
        }
    }

    private static string Truncate(string text, int length) => text.Length > length ? text[..length] : text;
}
