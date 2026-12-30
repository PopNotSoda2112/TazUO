#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using ClassicUO.Assets;
using ClassicUO.Configuration;
using ClassicUO.Game.Managers;
using ClassicUO.Game.Managers.EnhancedMap;
using ClassicUO.Game.UI.MyraWindows;
using ClassicUO.Game.UI.MyraWindows.Options;
using ClassicUO.Game.UI.MyraWindows.Widgets;
using Myra.Graphics2D;
using Myra.Graphics2D.UI;

namespace ClassicUO.Game.UI.Gumps;

/// <summary>The pages of the world map's settings window</summary>
public partial class WorldMapGump
{
    private const int SETTINGS_SPACING = 6;

    private void OpenSettings() => MapSettingsWindow.Show(
    [
        ("map_settings_show", BuildShowPage),
        ("map_settings_names", BuildNamesPage),
        ("map_settings_controls", BuildControlsPage),
        ("map_settings_files", BuildFilesPage),
        ("map_settings_sharing", BuildSharingPage)
    ]);

    private Widget BuildShowPage() => Page(
    [
        Check("show_your_name", _showPlayerName, value => _showPlayerName = value),
        Check("show_your_healthbar", _showPlayerBar, value => _showPlayerBar = value),
        Check("show_your_coordinates", _showCoordinates, value => _showCoordinates = value),
        Check("show_mouse_coordinates", _showMouseCoordinates, value => _showMouseCoordinates = value),
        Check("show_sextant_coordinates", _showSextantCoordinates, value => _showSextantCoordinates = value),
        .. World.MapMarks.IsSupported ? Array.Empty<Widget>() : [Check("map_show_corpse", _showCorpse, value => _showCorpse = value)],
        Check("show_resurrection_waypoints", _showResurrectionWaypoints, value => _showResurrectionWaypoints = value),
        Check("show_party_members", _showPartyMembers, value =>
        {
            _showPartyMembers = value;
            World.WMapManager.SetEnable(value);
        }),
        Check("show_group_name", _showGroupName, value => _showGroupName = value),
        Check("show_group_healthbar", _showGroupBar, value => _showGroupBar = value),
        Check("show_mobiles", _showMobiles, value => _showMobiles = value),
        Check("show_houses_boats", _showMultis, value => _showMultis = value),
        Check("map_show_grid", _showGridIfZoomed, value => _showGridIfZoomed = value)
    ]);

    private Widget BuildNamesPage() => Page(
        FontChoice("map_player_name_font", _ttfFont, SetTtfFont),
        SizeChoice("map_player_name_size", _ttfFontSize, TTF_FONT_SIZE_MIN, TTF_FONT_SIZE_MAX, SetTtfFontSize),
        FontChoice("map_marker_name_font", MapLabels.Font, static font => MapLabels.Font = font),
        SizeChoice("map_marker_name_size", MapLabels.Size, MapLabels.MIN_SIZE, MapLabels.MAX_SIZE, static size => MapLabels.Size = size),
        Check("show_marker_names", _showMarkerNames, value => _showMarkerNames = value)
    );

    private Widget BuildControlsPage()
    {
        string[] actions = [TazLang.Get("map_doubleclick_toggle_lock"), TazLang.Get("map_doubleclick_toggle_fullscreen")];
        Profile? profile = ProfileManager.CurrentProfile;

        return Page(
            Check("flip_map", _flipMap, value =>
            {
                _flipMap = value;
                PlaceNorthIcon();
            }),
            Check("allow_positional_targeting", _allowPositionalTarget, value => _allowPositionalTarget = value),
            OptionsFactory.CreateComboBox(TazLang.Get("map_doubleclick_action"), (int)_doubleClickAction, actions, index =>
            {
                _doubleClickAction = (WorldMapDoubleClickAction)index;
                SaveSettings();
            }),
            new MyraLabel(TazLang.Get("map_sextant_base_desc"), MyraLabel.TextStyle.P),
            NumberInput("map_sextant_base_x", profile?.WorldMapSextantBaseX ?? 0, value => profile?.WorldMapSextantBaseX = value),
            NumberInput("map_sextant_base_y", profile?.WorldMapSextantBaseY ?? 0, value => profile?.WorldMapSextantBaseY = value)
        );
    }

    private Widget BuildFilesPage()
    {
        List<Widget> widgets =
        [
            new MyraLabel(TazLang.Get("map_settings_marker_files"), MyraLabel.TextStyle.H3),
            Check("show_all_markers", _showMarkers, value => _showMarkers = value),
            Check("always_show_markers", _alwaysShowMarkers, value => _alwaysShowMarkers = value),
            Check("show_marker_icons", _showMarkerIcons, value => _showMarkerIcons = value)
        ];

        foreach (WMapMarkerFile file in _markerFiles)
            widgets.Add(CheckNamed(NameOf(file), !file.Hidden, value => SetMarkerFileHidden(file, !value)));

        widgets.Add(Row(
            new MyraButton(TazLang.Get("map_import_map_file"), ImportMapFile),
            new MyraButton(TazLang.Get("reload_markers"), LoadMarkers)
        ));
        widgets.Add(new MyraLabel(TazLang.Get("map_settings_zone_files"), MyraLabel.TextStyle.H3));

        foreach ((string fileName, ZoneSet zones) in _zoneSets.ZoneSetDict)
            widgets.Add(CheckNamed(zones.NiceFileName, !zones.Hidden, value => SetZonesHidden(fileName, zones, !value)));

        widgets.Add(Row(
            new MyraButton(TazLang.Get("map_zone_reload"), ReloadZones),
            new MyraButton(TazLang.Get("reset_maps_cache"), DeleteMapsCache)
        ));

        return Page([.. widgets]);
    }

    private static Widget BuildSharingPage() => Page(
        new MyraButton(TazLang.Get("map_browser_open"), GameActions.OpenWorldMapWebWindow),
        MyraCheckButton.CreateWithCallback(ProfileManager.CurrentProfile?.WebMapAutoStart ?? false, SetBrowserMapAutoStart,
            TazLang.Get("map_browser_auto_start")),
        Row(
            new MyraButton(TazLang.Get("enhancedmap_open_settings"), EnhancedMapManager.OpenSettingsWindow),
            new MyraButton(TazLang.Get("enhancedmap_chat_open"), EnhancedMapChatWindow.Show)
        )
    );

    private static string NameOf(WMapMarkerFile file) =>
        file.Name == USER_MARKERS_FILE ? TazLang.Get("map_filter_mine") : file.Name;

    private static void SetBrowserMapAutoStart(bool isOn)
    {
        if (ProfileManager.CurrentProfile is { } profile)
            profile.WebMapAutoStart = isOn;

        if (isOn && !MapWebServerManager.Instance.IsRunning)
            _ = MapWebServerManager.Instance.Start();
    }

    private void SetZonesHidden(string fileName, ZoneSet zones, bool isHidden)
    {
        zones.Hidden = isHidden;
        _hiddenZoneFiles.Remove(fileName);

        if (isHidden)
            _hiddenZoneFiles.Add(fileName);
    }

    private void ReloadZones()
    {
        LoadZones();
        MapSettingsWindow.RefreshOpen();
    }

    private static void DeleteMapsCache()
    {
        if (!Directory.Exists(_mapsCachePath))
            return;

        foreach (string file in Directory.GetFiles(_mapsCachePath, "*.png"))
            File.Delete(file);
    }

    private static Widget Page(params Widget[] widgets)
    {
        var page = new VerticalStackPanel { Spacing = SETTINGS_SPACING, Padding = new Thickness(8) };

        foreach (Widget widget in widgets)
            page.Widgets.Add(widget);

        return page;
    }

    private static HorizontalStackPanel Row(params Widget[] widgets)
    {
        var row = new HorizontalStackPanel { Spacing = SETTINGS_SPACING };

        foreach (Widget widget in widgets)
            row.Widgets.Add(widget);

        return row;
    }

    private Widget Check(string text, bool isOn, Action<bool> onChange) => CheckNamed(TazLang.Get(text), isOn, onChange);

    private Widget CheckNamed(string text, bool isOn, Action<bool> onChange) => MyraCheckButton.CreateWithCallback(isOn, value =>
    {
        onChange(value);
        SaveSettings();
    }, text);

    private static Widget FontChoice(string text, string font, Action<string> onChange)
    {
        (string[] names, _) = TrueTypeLoader.Instance.GetSortedFontNames();

        return OptionsFactory.CreateComboBox(TazLang.Get(text), Array.IndexOf(names, font), names, index => onChange(names[index]));
    }

    private static Widget SizeChoice(string text, int size, int least, int most, Action<int> onChange) =>
        LabeledHorizontalSlider.SliderWithLabel(TazLang.Get(text), out _, value => onChange((int)value), least, most, size, true);

    private static Widget NumberInput(string text, int number, Action<int> onChange)
    {
        var input = new MyraInputBox { Text = number.ToString(), Width = 100, InputFilter = MyraInputBox.DigitInputFilter };
        input.TextChangedByUser += (_, _) =>
        {
            if (int.TryParse(input.Text, out int typed))
                onChange(typed);
        };

        return Row(new MyraLabel(TazLang.Get(text), MyraLabel.TextStyle.P), input);
    }
}
