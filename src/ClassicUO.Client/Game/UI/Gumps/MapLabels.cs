#nullable enable
using System;
using System.Collections.Generic;
using ClassicUO.Assets;
using ClassicUO.Configuration;
using ClassicUO.Game.UI.Controls;
using ClassicUO.Renderer;
using Microsoft.Xna.Framework;

namespace ClassicUO.Game.UI.Gumps;

/// <summary>
/// The names beside the world map's icons, in the font and size of the player's profile. A name that would cover another
/// is left out, so ask for the important ones first. Owned by the map, which disposes it. Main thread only.
/// </summary>
internal sealed class MapLabels : IDisposable
{
    /// <summary>The smallest text size</summary>
    public const int MIN_SIZE = 10;

    /// <summary>The largest text size</summary>
    public const int MAX_SIZE = 40;

    private const int MAX_CACHED = 600;
    private const int MARGIN = 2;
    private const float BACKGROUND_ALPHA = 0.7f;

    private readonly Dictionary<string, TextBox> _texts = new();
    private readonly List<Rectangle> _taken = [];
    private string _font = string.Empty;
    private int _size;

    /// <summary>The font, by its name in <see cref="TrueTypeLoader"/></summary>
    public static string Font
    {
        get => ProfileManager.CurrentProfile?.WorldMapLabelFont ?? TrueTypeLoader.EMBEDDED_FONT;
        set
        {
            if (ProfileManager.CurrentProfile != null)
                ProfileManager.CurrentProfile.WorldMapLabelFont = value;
        }
    }

    /// <summary>The text size, kept between <see cref="MIN_SIZE"/> and <see cref="MAX_SIZE"/></summary>
    public static int Size
    {
        get => Math.Clamp(ProfileManager.CurrentProfile?.WorldMapLabelFontSize ?? MIN_SIZE, MIN_SIZE, MAX_SIZE);
        set
        {
            if (ProfileManager.CurrentProfile != null)
                ProfileManager.CurrentProfile.WorldMapLabelFontSize = Math.Clamp(value, MIN_SIZE, MAX_SIZE);
        }
    }

    /// <summary>Switches to the next or previous font</summary>
    /// <param name="step">1 or -1</param>
    public static void StepFont(int step)
    {
        (string[] names, _) = TrueTypeLoader.Instance.GetSortedFontNames();

        if (names.Length > 0)
            Font = names[NextIndex(Array.IndexOf(names, Font), step, names.Length)];
    }

    /// <summary>Starts a frame: nothing is taken yet</summary>
    public void Begin()
    {
        _taken.Clear();

        if (_font == Font && _size == Size && _texts.Count <= MAX_CACHED)
            return;

        Dispose();
        _font = Font;
        _size = Size;
    }

    /// <summary>Draws a name above an icon, unless it would cover one drawn before</summary>
    /// <param name="batcher">What draws it</param>
    /// <param name="text">The name</param>
    /// <param name="foot">The middle of the icon's top edge</param>
    public void Draw(UltimaBatcher2D batcher, string text, Point foot)
    {
        TextBox box = GetText(text);
        Rectangle area = AreaOf(box, foot);

        if (!TryTake(_taken, area))
            return;

        box.Draw(batcher, area.X, area.Y);
    }

    /// <summary>Draws the lines under the mouse, over everything else and moved to stay inside the map</summary>
    /// <param name="batcher">What draws it</param>
    /// <param name="text">One or more lines</param>
    /// <param name="foot">The middle of the icon's top edge</param>
    /// <param name="map">The map's area</param>
    public void DrawHovered(UltimaBatcher2D batcher, string text, Point foot, Rectangle map)
    {
        TextBox box = GetText(text);
        Rectangle area = AreaOf(box, foot);
        area.X = Math.Max(map.Left + MARGIN, Math.Min(area.X, map.Right - area.Width - MARGIN));
        area.Y = Math.Max(map.Top + MARGIN, Math.Min(area.Y, map.Bottom - area.Height - MARGIN));

        var background = new Rectangle(area.X - MARGIN, area.Y - MARGIN, area.Width + MARGIN * 2, area.Height + MARGIN * 2);
        batcher.Draw(SolidColorTextureCache.GetTexture(Color.Black), background,
            ShaderHueTranslator.GetHueVector(0, false, BACKGROUND_ALPHA));
        box.Draw(batcher, area.X, area.Y);
    }

    /// <summary>Drops the cached text; the next frame makes it afresh</summary>
    public void Dispose()
    {
        foreach (TextBox box in _texts.Values)
            box.Dispose();

        _texts.Clear();
    }

    /// <summary>Claims an area, if none that is taken overlaps it</summary>
    /// <param name="taken">The areas taken so far, to which it is added</param>
    /// <param name="area">The area</param>
    /// <returns>Whether it was free.</returns>
    internal static bool TryTake(List<Rectangle> taken, Rectangle area)
    {
        foreach (Rectangle other in taken)
            if (other.Intersects(area))
                return false;

        taken.Add(area);

        return true;
    }

    /// <summary>Keeps a name's slashes from being read as text commands</summary>
    /// <param name="name">The name</param>
    /// <returns>The text that shows as the name.</returns>
    internal static string Escape(string name) => name.Replace("/", "//");

    /// <summary>Goes round a list</summary>
    /// <param name="index">Where it is, or -1 for something that isn't in the list</param>
    /// <param name="step">1 or -1</param>
    /// <param name="count">How long the list is</param>
    /// <returns>An index in the list.</returns>
    internal static int NextIndex(int index, int step, int count) =>
        index < 0 ? 0 : (index + step + count) % count;

    private static Rectangle AreaOf(TextBox box, Point foot) => new(
        foot.X - (box.MeasuredSize.X >> 1),
        foot.Y - box.MeasuredSize.Y - 1,
        box.MeasuredSize.X,
        box.MeasuredSize.Y
    );

    private TextBox GetText(string text)
    {
        if (_texts.TryGetValue(text, out TextBox? box))
            return box;

        // The outline is itself a text command, so commands stay on and the name's own slashes are escaped
        var options = new TextBox.RTLOptions { ConvertHtmlColors = false, StrokeEffect = true };

        return _texts[text] = TextBox.GetOne(Escape(text), _font, _size, Color.White, options);
    }
}
