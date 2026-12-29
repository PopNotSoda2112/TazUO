// SPDX-License-Identifier: BSD-2-Clause

using System;
using Microsoft.Xna.Framework;

namespace ClassicUO.Game.Managers.MapEditing;

/// <summary>Finds the tile under a point of the screen at a given height, whatever is drawn there</summary>
public static class IsometricPlane
{
    private const float HALF_TILE = 22f;
    private const int PIXELS_PER_Z = 4;

    /// <summary>Finds the tile whose middle is nearest</summary>
    /// <param name="point">The point, in the pixels of the game view before zooming</param>
    /// <param name="anchorX">The X of a tile whose place in the view is known</param>
    /// <param name="anchorY">Its Y</param>
    /// <param name="anchorMiddle">Where the middle of that tile is in the view at height 0</param>
    /// <param name="z">The height to look at</param>
    /// <returns>The tile, which may lie outside the map</returns>
    public static Point TileAt(Point point, int anchorX, int anchorY, Point anchorMiddle, int z)
    {
        float across = (point.X - anchorMiddle.X) / HALF_TILE;
        float down = (point.Y + z * PIXELS_PER_Z - anchorMiddle.Y) / HALF_TILE;

        return new Point(
            anchorX + (int)MathF.Round((down + across) / 2, MidpointRounding.AwayFromZero),
            anchorY + (int)MathF.Round((down - across) / 2, MidpointRounding.AwayFromZero)
        );
    }
}
