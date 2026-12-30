#nullable enable
using System;
using System.Collections.Generic;
using ClassicUO.Configuration;
using ClassicUO.Game.Managers;
using ClassicUO.Game.UI.Controls;
using ClassicUO.Game.UI.MyraWindows.Widgets;
using Myra.Graphics2D.UI;

namespace ClassicUO.Game.UI.MyraWindows;

/// <summary>The settings of the world map, which owns the pages and closes this window when it closes itself</summary>
public sealed class MapSettingsWindow : MyraControl
{
    private readonly MyraTabControl _tabs = new();

    private MapSettingsWindow(IEnumerable<(string Title, Func<Widget> Build)> pages) : base(TazLang.Get("map_settings"))
    {
        // The map can change the same settings, so a page is made afresh whenever it is opened
        foreach ((string title, Func<Widget> build) in pages)
            _tabs.AddTab(TazLang.Get(title), build, rebuildOnSelect: true);

        _tabs.SelectFirst();
        SetRootContent(_tabs);
        CenterInViewPort();
        UIManager.Add(this);
        BringOnTop();
    }

    /// <summary>Opens the window, in place of one that is open</summary>
    /// <param name="pages">The text key of each page's title, and what makes the page</param>
    public static void Show(IEnumerable<(string Title, Func<Widget> Build)> pages)
    {
        CloseOpen();
        _ = new MapSettingsWindow(pages);
    }

    /// <summary>Makes the page that is shown afresh, after what it lists changed</summary>
    public static void RefreshOpen()
    {
        // The click that changed it may still be running through the page
        if (UIManager.GetGump<MapSettingsWindow>() is { } window)
            window._deferredActions.Enqueue(window._tabs.RefreshSelectedContent);
    }

    /// <summary>Closes the window, if it is open</summary>
    public static void CloseOpen() => UIManager.GetGump<MapSettingsWindow>()?.Dispose();
}
