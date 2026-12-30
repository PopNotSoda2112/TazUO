#nullable enable
using ClassicUO.Assets;
using ClassicUO.Configuration;
using ClassicUO.Game.GameObjects;
using ClassicUO.Game.Managers;
using ClassicUO.Game.Managers.EnhancedMap;
using ClassicUO.Game.UI.Controls;
using ClassicUO.Game.UI.MyraWindows;
using ClassicUO.Input;
using Microsoft.Xna.Framework;

namespace ClassicUO.Game.UI.Gumps;

/// <summary>The world map's right-click menu. What it doesn't have is in the settings window.</summary>
public partial class WorldMapGump
{
    // What the last right click was on
    private Point _menuSpot;
    private MapTarget? _menuTarget;

    private void AimMenu(int x, int y)
    {
        CanvasToWorld(x, y, out _menuSpot.X, out _menuSpot.Y);
        _menuTarget = TargetAt(Mouse.Position);
    }

    private void BuildContextMenu()
    {
        ContextMenu?.Dispose();
        ContextMenu = new ContextMenuControl(this);

        if (_menuTarget != null)
            AddTargetEntries(ContextMenu, _menuTarget);
        else
            AddMapEntries(ContextMenu);
    }

    private void AddTargetEntries(ContextMenuControl menu, MapTarget target)
    {
        menu.Add(TazLang.Get("map_details"), () => Select(target));

        foreach ((string text, System.Action onClick) in ButtonsFor(target))
            menu.Add(text, onClick);
    }

    private void AddMapEntries(ContextMenuControl menu)
    {
        Point spot = _menuSpot;
        int map = _map.Index;

        menu.Add(TazLang.Get("map_add_marker_here"), () => MakeUserMarker(spot.X, spot.Y, map));
        menu.Add(TazLang.Get("map_add_marker_me"), () => MakeUserMarker(World.Player.X, World.Player.Y, World.MapIndex));
        menu.Add(TazLang.Get("map_waypoint_set_here"), () =>
            ChangeWaypoint(new MapTarget(string.Format(TazLang.Get("map_spot"), spot.X, spot.Y), map, spot.X, spot.Y), null));

        if (World.Waypoint.IsSet)
            menu.Add(TazLang.Get("map_waypoint_clear"), () => ChangeWaypoint(null, null));

        menu.Add(string.Empty, null);
        menu.Add(TazLang.Get("map_goto_location"), () => LocationGoWindow.Show(
            World,
            (x, y) => GoToMarker(x, y, true),
            ClearGoToMarker,
            _gotoMarker != null ? new Point(_gotoMarker.X, _gotoMarker.Y) : null
        ));
        menu.Add(TazLang.Get("map_pathfind_location"),
            () => LocationGoWindow.Show(World, (x, y) => BeginFreshNavTo(World.Map.Index, x, y), null));
        menu.Add(BuildFollowMenu());
        menu.Add(BuildFreeViewMenu());

        menu.Add(string.Empty, null);
        menu.Add(TazLang.Get("markers_manager"), () => MarkersManagerWindow.Show(World));

        if (EnhancedMapManager.Instance.CanSendAlert)
            menu.Add(BuildAlertMenu());


        if (IsInOwnWindow)
            menu.Add(TazLang.Get("map_own_window_leave"), Client.Game.MapWindow.Close);
        else
            menu.Add(TazLang.Get("map_own_window_open"), () => MoveToOwnWindow());

        menu.Add(TazLang.Get("map_settings"), OpenSettings);
        menu.Add(TazLang.Get("save_close"), Dispose);
    }

    private ContextMenuItemEntry BuildFollowMenu()
    {
        var follow = new ContextMenuItemEntry(TazLang.Get("map_follow"));
        follow.Add(new ContextMenuItemEntry(TazLang.Get("map_yourself"), GoBackToPlayer));

        if (World.Party == null || World.Party.Leader == 0)
            return follow;

        foreach (PartyMember member in World.Party.Members)
        {
            if (member == null || World.Mobiles.Get(member.Serial) is not { } mobile || mobile == World.Player)
                continue;

            follow.Add(new ContextMenuItemEntry(member.Name, () => Follow(mobile)));
        }

        return follow;
    }

    private void Follow(Mobile mobile)
    {
        following = mobile;
        FreeView = false;
    }

    private ContextMenuItemEntry BuildFreeViewMenu()
    {
        var freeView = new ContextMenuItemEntry(TazLang.Get("free_view"));
        freeView.Add(new ContextMenuItemEntry(TazLang.Get("free_view"), () => FreeView = !FreeView, true, FreeView));

        for (int i = 0; i < MapLoader.MAPS_COUNT; i++)
        {
            int map = i;
            freeView.Add(new ContextMenuItemEntry(string.Format(TazLang.Get("world_map_change_map0"), map), () =>
            {
                FreeView = true;
                ChangeMap(map);
            }));
        }

        return freeView;
    }

    private ContextMenuItemEntry BuildAlertMenu()
    {
        var alert = new ContextMenuItemEntry(TazLang.Get("enhancedmap_send_alert"));
        alert.Add(new ContextMenuItemEntry(TazLang.Get("enhancedmap_send_alert_custom"), PromptEnhancedMapAlert));
        alert.Add(new ContextMenuItemEntry(string.Empty));

        AddAlert(TazLang.Get("enhancedmap_alert_warning"));
        AddAlert(TazLang.Get("enhancedmap_alert_danger"));
        AddAlert(TazLang.Get("enhancedmap_alert_treasure"));
        AddAlert(TazLang.Get("enhancedmap_alert_meet_here"));

        if (EnhancedMapManager.Instance.LastAlertName is { Length: > 0 } last)
        {
            alert.Add(new ContextMenuItemEntry(string.Empty));
            AddAlert(last);
        }

        return alert;

        void AddAlert(string name) => alert.Add(new ContextMenuItemEntry(name, () => SendEnhancedMapAlert(name)));
    }
}
