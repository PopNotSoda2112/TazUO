#nullable enable
using System;
using ClassicUO.Assets;
using ClassicUO.Game.UI.Controls;
using ClassicUO.Input;
using ClassicUO.Renderer;
using Microsoft.Xna.Framework;

namespace ClassicUO.Game.UI.Gumps;

/// <summary>One line of the world map's search: what was found and where</summary>
internal sealed class MapSearchRow : Control
{
    private const int TEXT_X = 26;
    private const int TEXT_SIZE = 15;
    private const int GAP = 6;
    private const float LAND_ALPHA = 0.6f;

    private readonly MapTarget _target;
    private readonly Action<MapTarget> _onClick;
    private readonly TextBox _name;
    private readonly TextBox _land;

    /// <summary>Makes a row</summary>
    /// <param name="target">What it shows</param>
    /// <param name="onClick">What a click does with it</param>
    public MapSearchRow(MapTarget target, Action<MapTarget> onClick)
    {
        _target = target;
        _onClick = onClick;
        Height = MapFilterRow.HEIGHT;
        AcceptMouseInput = true;
        WantUpdateSize = false;

        // Players name their markers, so nothing in a name is a command
        _name = TextBox.GetOne(target.Name, TrueTypeLoader.EMBEDDED_FONT, TEXT_SIZE, Color.White,
            new TextBox.RTLOptions { ConvertHtmlColors = false, SupportsCommands = false });
        _land = TextBox.GetOne(target.Land, TrueTypeLoader.EMBEDDED_FONT, TEXT_SIZE, Color.White, TextBox.RTLOptions.Default());
        _land.Alpha = LAND_ALPHA;
    }

    /// <inheritdoc/>
    public override void OnMouseUp(int x, int y, MouseButtonType button)
    {
        if (button == MouseButtonType.Left && MouseIsOver)
            _onClick(_target);
        else
            base.OnMouseUp(x, y, button);
    }

    /// <inheritdoc/>
    public override bool Draw(UltimaBatcher2D batcher, int x, int y)
    {
        if (IsDisposed)
            return false;

        if (MouseIsOver)
            batcher.Draw(SolidColorTextureCache.GetTexture(Color.White), new Rectangle(x, y, Width, Height),
                ShaderHueTranslator.GetHueVector(0, false, 0.15f));

        var corner = new Vector2(x, y + ((Height - MapPlaceIcons.SIZE) >> 1));

        if (_target.Marker != null)
            MapPlaceIcons.DrawMarker(batcher, _target.Marker, corner);
        else
            batcher.Draw(_target.Place != null ? MapPlaceIcons.Get(_target.Place.Kind) : MapPlaceIcons.Waypoint, corner,
                ShaderHueTranslator.GetHueVector(0));

        int landX = Width - _land.MeasuredSize.X - 4;
        _land.Draw(batcher, x + landX, y + ((Height - _land.MeasuredSize.Y) >> 1));

        if (batcher.ClipBegin(x + TEXT_X, y, Math.Max(1, landX - TEXT_X - GAP), Height))
        {
            _name.Draw(batcher, x + TEXT_X, y + ((Height - _name.MeasuredSize.Y) >> 1));
            batcher.ClipEnd();
        }

        return base.Draw(batcher, x, y);
    }

    /// <inheritdoc/>
    public override void Dispose()
    {
        _name.Dispose();
        _land.Dispose();
        base.Dispose();
    }
}
