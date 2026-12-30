#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using ClassicUO.Configuration;
using ClassicUO.Game.Managers;
using ClassicUO.Game.UI.MyraWindows;
using ClassicUO.Utility.Logging;
using Microsoft.Xna.Framework;

namespace ClassicUO.Game.UI.Gumps;

/// <summary>The markers the player makes</summary>
public partial class WorldMapGump
{
    private const int DEFAULT_MARKER_ZOOM = 3;
    private const string DEFAULT_MARKER_COLOR = "none";

    /// <summary>Adds a marker by its name and place, as scripts and maps do</summary>
    /// <param name="markerName">The name</param>
    /// <param name="x">The x coordinate</param>
    /// <param name="y">The y coordinate</param>
    /// <param name="map">The map's number</param>
    /// <param name="color">One of the colour names of marker files</param>
    public void AddUserMarker(string markerName, int x, int y, int map, string color = "yellow")
    {
        if (!World.InGame)
            return;

        if (string.IsNullOrWhiteSpace(markerName))
        {
            GameActions.Print(_world, TazLang.Get("invalid_marker_name"), 0x2A);

            return;
        }

        WMapMarker marker = NewMarker(x, y, map);
        marker.Name = MapMarkerLine.CleanName(markerName);
        marker.ColorName = color;
        marker.Color = GetColor(color);
        TryChangeUserMarkers(World, markers => markers.Add(marker));
    }

    /// <summary>Removes every marker of a name</summary>
    /// <param name="markerName">The exact name</param>
    public void RemoveUserMarker(string markerName)
    {
        if (World.InGame && UserMarkerFile?.Markers.Exists(HasName) == true)
            TryChangeUserMarkers(World, markers => markers.RemoveAll(HasName));

        bool HasName(WMapMarker marker) => string.Equals(marker.Name, markerName, StringComparison.Ordinal);
    }

    /// <summary>
    /// Changes the player's markers and saves them. The file is replaced only once the new one is written, and the map
    /// only after that, so a failure leaves both as they were.
    /// </summary>
    /// <param name="world">The world to tell the player in</param>
    /// <param name="change">Changes a copy of the list</param>
    /// <returns>Whether it was saved.</returns>
    internal static bool TryChangeUserMarkers(World world, Action<List<WMapMarker>> change)
    {
        // A file that failed to load is empty here, and saving that would lose what is still on disk
        if (UserMarkerFile is not { IsEditable: true } file)
        {
            GameActions.Print(world, TazLang.Get("user_markers_not_loaded"), Constants.HUE_WARN);

            return false;
        }

        var changed = new List<WMapMarker>(file.Markers);
        change(changed);

        try
        {
            var lines = new List<string>(File.ReadAllLines(UserMarkersFilePath));
            MapMarkerLine.Merge(lines, file.Markers, changed);
            MapMarkerLine.WriteFile(UserMarkersFilePath, lines);
        }
        catch (Exception e)
        {
            Log.Error($"Error saving user markers: {e}");
            GameActions.Print(world, TazLang.Get("map_marker_save_failed"), Constants.HUE_WARN);

            return false;
        }

        // Open windows hold this very list
        file.Markers.Clear();
        file.Markers.AddRange(changed);
        UIManager.GetGump<WorldMapGump>()?._searchPanel?.Refresh();

        return true;
    }

    private static WMapMarker NewMarker(int x, int y, int map, string name = "") => new()
    {
        Name = name,
        X = x,
        Y = y,
        MapId = map,
        ColorName = DEFAULT_MARKER_COLOR,
        Color = GetColor(DEFAULT_MARKER_COLOR),
        MarkerIconName = string.Empty,
        ZoomIndex = DEFAULT_MARKER_ZOOM
    };

    private void MakeUserMarker(int x, int y, int map, string name = "") =>
        MapMarkerWindow.Show(TazLang.Get("map_marker_add"), NewMarker(x, y, map, MapMarkerLine.CleanName(name)), made =>
        {
            if (!TryChangeUserMarkers(World, markers => markers.Add(made)))
                return false;

            if (!ShowsUserMarkers)
                ShowsUserMarkers = true;

            SelectIfOpen(made);

            return true;
        });

    private void EditUserMarker(WMapMarker marker) =>
        MapMarkerWindow.Show(TazLang.Get("map_marker_edit"), marker, edited =>
        {
            // It may be gone by now
            if (UserMarkerFile?.Markers.Contains(marker) != true
                || !TryChangeUserMarkers(World, markers => markers[markers.IndexOf(marker)] = edited))
                return false;

            StopShowing(marker);
            SelectIfOpen(edited);

            return true;
        });

    private void AskToRemoveUserMarker(WMapMarker marker) => UIManager.Add(new ConfirmationModal(
        TazLang.Get("map_marker_remove"),
        string.Format(TazLang.Get("map_marker_remove_question"), marker.Name),
        isConfirmed =>
        {
            if (!isConfirmed || !TryChangeUserMarkers(World, markers => markers.Remove(marker)))
                return;

            StopShowing(marker);

            if (!IsDisposed)
                Select(null);
        },
        TazLang.Get("map_marker_remove")
    ).CenterInScreen());

    private void SelectIfOpen(WMapMarker marker)
    {
        if (!IsDisposed)
            Select(MapTarget.Of(marker));
    }
}
