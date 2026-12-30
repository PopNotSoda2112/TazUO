#nullable enable
using ClassicUO.Game.Managers;
using ClassicUO.Input;

namespace ClassicUO.Game.UI.Gumps;

/// <summary>The arrow to the player's waypoint. <see cref="MapWaypoint"/> makes and removes it.</summary>
internal sealed class WaypointArrowGump : QuestArrowGump
{
    // Set apart from the arrows of the server, which finds its own by their number
    private const uint SERIAL = 0xFFFF_464A;
    private const ushort GOLD = 0x0035;

    private readonly MapWaypoint _waypoint;

    /// <inheritdoc/>
    protected override ushort BlinkHue => GOLD;

    /// <summary>Makes the arrow</summary>
    /// <param name="world">The world</param>
    /// <param name="waypoint">What it points to</param>
    public WaypointArrowGump(World world, MapWaypoint waypoint) : base(world, SERIAL, waypoint.X, waypoint.Y)
    {
        _waypoint = waypoint;
        SetTooltip(string.Format(ClassicUO.Configuration.TazLang.Get("map_waypoint_arrow"), waypoint.Name));
    }

    /// <summary>Points only while the player is on the waypoint's map</summary>
    public override void Update()
    {
        base.Update();

        if (!IsDisposed)
            IsVisible = World.MapIndex == _waypoint.Map;
    }

    /// <summary>A left click opens the map, and a right click removes the waypoint</summary>
    public override void OnMouseUp(int x, int y, MouseButtonType button)
    {
        if (button == MouseButtonType.Left)
            GameActions.OpenWorldMap(World);
        else if (button == MouseButtonType.Right)
            _waypoint.Clear();
    }
}
