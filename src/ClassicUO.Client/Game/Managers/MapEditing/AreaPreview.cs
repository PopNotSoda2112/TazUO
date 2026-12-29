#nullable enable
using System;
using System.Collections.Generic;
using ClassicUO.Game.GameObjects;
using Microsoft.Xna.Framework;

namespace ClassicUO.Game.Managers.MapEditing;

/// <summary>Shows a copied piece of the map see-through where it would go. Main thread only.</summary>
/// <param name="world">The world it is shown in</param>
public sealed class AreaPreview(World world)
{
    // Whatever is further from the player is off the screen, and would only load pieces of the map
    private const int RANGE = 48;
    private const int MAX_SHOWN = 3000;

    private readonly List<Static> _shown = [];
    private readonly List<MapStatic> _wanted = [];

    /// <summary>Shows these objects in place of the last</summary>
    /// <param name="objects">What to show, of which the nearest parts are</param>
    public void Show(List<MapStatic> objects)
    {
        Clear();

        if (world.Player is not { } player)
            return;

        var middle = new Point(player.X, player.Y);

        foreach (MapStatic item in objects)
        {
            if (_wanted.Count < MAX_SHOWN && Math.Abs(item.X - middle.X) <= RANGE && Math.Abs(item.Y - middle.Y) <= RANGE)
                _wanted.Add(item);
        }

        foreach (MapStatic item in _wanted)
            _shown.Add(Place(item));
    }

    /// <summary>Brings back what went away with a piece of the map that changed. Called for every frame.</summary>
    public void Restore()
    {
        for (int i = 0; i < _shown.Count; i++)
        {
            if (_shown[i].IsDestroyed)
                _shown[i] = Place(_wanted[i]);
        }
    }

    /// <summary>Shows nothing</summary>
    public void Clear()
    {
        foreach (Static item in _shown)
            item.Destroy();

        _shown.Clear();
        _wanted.Clear();
    }

    private Static Place(MapStatic item)
    {
        Static shown = Static.Create(world, item.Graphic, item.Hue, 0);
        shown.IsEditorPreview = true;
        shown.AlphaHue = byte.MaxValue;
        shown.SetInWorldTile(item.X, item.Y, item.Z);

        return shown;
    }
}
