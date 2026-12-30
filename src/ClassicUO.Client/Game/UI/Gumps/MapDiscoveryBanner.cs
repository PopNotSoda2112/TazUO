#nullable enable
using System;
using System.Collections.Generic;
using ClassicUO.Assets;
using ClassicUO.Configuration;
using ClassicUO.Game.Managers;
using ClassicUO.Game.UI.Controls;
using ClassicUO.Renderer;
using Microsoft.Xna.Framework;

namespace ClassicUO.Game.UI.Gumps;

/// <summary>Names a place the character has just discovered, at the top of the game window, then fades. Takes no clicks.</summary>
internal sealed class MapDiscoveryBanner : Gump
{
    private const string NAME_FONT = "alagard";
    private const int WIDTH = 460;
    private const int HEIGHT = 74;
    private const int TOP = 70;
    private const float BACKGROUND_ALPHA = 0.55f;
    private const long FADE_IN = 300, SHOWN = 3200, FADE_OUT = 900;

    private readonly Queue<MapPlace> _next = new();
    private MapPlace _place;
    private TextBox _title, _name;
    private long _start;

    /// <summary>Shows a place, after any that are still to be shown</summary>
    /// <param name="world">The world</param>
    /// <param name="place">The place</param>
    public static void Show(World world, MapPlace place)
    {
        if (UIManager.GetGump<MapDiscoveryBanner>() is { } banner)
            banner._next.Enqueue(place);
        else
            UIManager.Add(new MapDiscoveryBanner(world, place));
    }

    private MapDiscoveryBanner(World world, MapPlace place) : base(world, 0, 0)
    {
        AcceptMouseInput = false;
        CanMove = false;
        CanCloseWithEsc = false;
        WantUpdateSize = false;
        Width = WIDTH;
        Height = HEIGHT;

        _title = CreateText(TazLang.Get("map_discovered"), 16, Color.Goldenrod, TrueTypeLoader.EMBEDDED_FONT);
        _place = place;
        _name = CreateName(place);
        _start = Time.Ticks;
    }

    /// <summary>How visible the banner is</summary>
    /// <param name="elapsed">Milliseconds since it appeared</param>
    /// <returns>From 0 to 1.</returns>
    internal static float Visibility(long elapsed)
    {
        if (elapsed < FADE_IN)
            return Math.Max(0f, elapsed / (float)FADE_IN);

        return Math.Clamp((FADE_IN + SHOWN + FADE_OUT - elapsed) / (float)FADE_OUT, 0f, 1f);
    }

    /// <inheritdoc/>
    public override void Update()
    {
        base.Update();

        if (IsDisposed)
            return;

        Rectangle view = Client.Game.Scene.Camera.Bounds;
        X = view.X + ((view.Width - WIDTH) >> 1);
        Y = view.Y + TOP;

        if (Time.Ticks - _start < FADE_IN + SHOWN + FADE_OUT)
            return;

        if (!_next.TryDequeue(out MapPlace? place))
        {
            Dispose();
            return;
        }

        _name.Dispose();
        _place = place;
        _name = CreateName(place);
        _start = Time.Ticks;
    }

    /// <inheritdoc/>
    public override bool Draw(UltimaBatcher2D batcher, int x, int y)
    {
        if (IsDisposed)
            return false;

        float alpha = Visibility(Time.Ticks - _start);
        batcher.Draw(SolidColorTextureCache.GetTexture(Color.Black), new Rectangle(x, y, WIDTH, HEIGHT),
            ShaderHueTranslator.GetHueVector(0, false, BACKGROUND_ALPHA * alpha));

        _title.Alpha = _name.Alpha = alpha;
        _title.Draw(batcher, x, y + 8);
        _name.Draw(batcher, x, y + 32);

        // Beside the title, which is centred
        var icon = new Vector2(x + ((WIDTH - _title.MeasuredSize.X) >> 1) - 28, y + 8);
        batcher.Draw(MapPlaceIcons.Get(_place.Kind), icon, ShaderHueTranslator.GetHueVector(0, false, alpha));

        return true;
    }

    /// <inheritdoc/>
    public override void Dispose()
    {
        _title.Dispose();
        _name.Dispose();
        base.Dispose();
    }

    private static TextBox CreateName(MapPlace place) => CreateText(place.Label, 28, Color.White, NAME_FONT);

    private static TextBox CreateText(string text, int size, Color color, string font) =>
        TextBox.GetOne(text, font, size, color, TextBox.RTLOptions.DefaultCentered(WIDTH).DisableCommands());
}
