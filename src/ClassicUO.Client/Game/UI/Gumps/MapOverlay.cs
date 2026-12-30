#nullable enable
using ClassicUO.Game.UI.Controls;
using ClassicUO.Input;

namespace ClassicUO.Game.UI.Gumps;

/// <summary>Something that lies on the world map. It keeps its clicks from reaching the map, which would drag or lock.</summary>
internal abstract class MapOverlay : Control
{
    /// <summary>Starts without a size of its own</summary>
    protected MapOverlay() => WantUpdateSize = false;

    /// <inheritdoc/>
    public override void OnMouseDown(int x, int y, MouseButtonType button)
    {
        if (button != MouseButtonType.Left)
            base.OnMouseDown(x, y, button);
    }

    /// <inheritdoc/>
    public override void OnMouseUp(int x, int y, MouseButtonType button)
    {
        if (button != MouseButtonType.Left)
            base.OnMouseUp(x, y, button);
    }

    /// <inheritdoc/>
    public override bool OnMouseDoubleClick(int x, int y, MouseButtonType button) => true;
}
