#nullable enable
using System;
using ClassicUO.Configuration;
using ClassicUO.Game.UI.Gumps;

namespace ClassicUO.Game.Managers;

/// <summary>
/// The one place the player is heading for: an arrow points to it in the game, and the world map marks it. It is kept in
/// the character's profile, and clears itself on arrival. Main thread only.
/// </summary>
/// <param name="world">The world it belongs to</param>
public sealed class MapWaypoint(World world)
{
    private const int NO_MAP = -1;
    private const int ARRIVAL_RANGE = 5;

    private WaypointArrowGump? _arrow;

    /// <summary>Whether there is a waypoint</summary>
    public bool IsSet => Map != NO_MAP;

    /// <summary>The number of its map, or -1 without a waypoint</summary>
    public int Map => ProfileManager.CurrentProfile?.WorldMapWaypointMap ?? NO_MAP;

    /// <summary>Its x coordinate</summary>
    public int X => ProfileManager.CurrentProfile?.WorldMapWaypointX ?? 0;

    /// <summary>Its y coordinate</summary>
    public int Y => ProfileManager.CurrentProfile?.WorldMapWaypointY ?? 0;

    /// <summary>Goes up with every change</summary>
    public int Version { get; private set; }

    /// <summary>What to call it</summary>
    public string Name => ProfileManager.CurrentProfile?.WorldMapWaypointName ?? string.Empty;

    /// <summary>Moves the waypoint</summary>
    /// <param name="name">What to call it</param>
    /// <param name="map">The map's number</param>
    /// <param name="x">The x coordinate</param>
    /// <param name="y">The y coordinate</param>
    public void Set(string name, int map, int x, int y)
    {
        if (ProfileManager.CurrentProfile is not { } profile)
            return;

        profile.WorldMapWaypointMap = map;
        profile.WorldMapWaypointX = x;
        profile.WorldMapWaypointY = y;
        profile.WorldMapWaypointName = name;
        RemoveArrow();
    }

    /// <summary>Removes the waypoint</summary>
    public void Clear()
    {
        if (ProfileManager.CurrentProfile is { } profile)
            profile.WorldMapWaypointMap = NO_MAP;

        RemoveArrow();
    }

    /// <summary>Whether this is where the waypoint is</summary>
    /// <param name="map">The map's number</param>
    /// <param name="x">The x coordinate</param>
    /// <param name="y">The y coordinate</param>
    /// <returns>False without a waypoint.</returns>
    public bool IsAt(int map, int x, int y) => IsSet && Map == map && X == x && Y == y;

    /// <summary>Keeps the arrow on the screen, and clears the waypoint once the player is there</summary>
    public void Update()
    {
        if (!IsSet || !world.InGame)
            return;

        if (world.MapIndex == Map && HasArrived(X - world.Player.X, Y - world.Player.Y))
        {
            GameActions.Print(world, string.Format(TazLang.Get("map_waypoint_reached"), Name));
            Clear();

            return;
        }

        if (_arrow is null or { IsDisposed: true })
            UIManager.Add(_arrow = new WaypointArrowGump(world, this));
    }

    /// <summary>Whether the player is close enough to count as there</summary>
    /// <param name="offsetX">How far east it still is</param>
    /// <param name="offsetY">How far south it still is</param>
    /// <returns>True within a few tiles.</returns>
    internal static bool HasArrived(int offsetX, int offsetY) =>
        Math.Max(Math.Abs(offsetX), Math.Abs(offsetY)) <= ARRIVAL_RANGE;

    private void RemoveArrow()
    {
        Version++;
        _arrow?.Dispose();
        _arrow = null;
    }
}
