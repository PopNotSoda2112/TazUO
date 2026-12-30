#nullable enable
using System;
using System.Collections.Generic;
using ClassicUO.Assets;
using ClassicUO.Configuration;
using ClassicUO.Game.UI.Controls;
using Microsoft.Xna.Framework;

namespace ClassicUO.Game.UI.Gumps;

/// <summary>What the world map tells about the selected place or marker, with what can be done with it</summary>
internal sealed class MapDetailsCard : MapOverlay
{
    /// <summary>How wide it is</summary>
    public const int WIDTH = 250;

    private const int PADDING = 8;
    private const int LINE_GAP = 3;
    private const int BUTTON_GAP = 5;
    private const int TITLE_SIZE = 19;
    private const int TEXT_SIZE = 15;
    private const int CLOSE_SPACE = 26;
    private const long WAY_INTERVAL = 500;

    private readonly WorldMapGump _map;
    private readonly TextBox _way;
    private long _nextWay;

    /// <summary>What it shows</summary>
    public MapTarget Target { get; }

    /// <summary>Makes a card for one target; another target needs another card</summary>
    /// <param name="map">The map it lies on</param>
    /// <param name="target">What to show</param>
    /// <param name="buttons">What each button says and does</param>
    public MapDetailsCard(WorldMapGump map, MapTarget target, IEnumerable<(string Text, Action OnClick)> buttons)
    {
        _map = map;
        Target = target;
        Width = WIDTH;
        AcceptMouseInput = true;

        var background = new AlphaBlendControl(0.8f) { Width = WIDTH };
        Add(background);

        int y = PADDING;
        AddText(target.Name, TITLE_SIZE, Color.Gold, WIDTH - PADDING - CLOSE_SPACE, ref y);
        AddText(target.DescribeKind(), TEXT_SIZE, Color.White, WIDTH - PADDING * 2, ref y);
        AddText(target.Marker?.Note ?? target.Mark?.Note ?? string.Empty, TEXT_SIZE, Color.Wheat, WIDTH - PADDING * 2, ref y);
        AddText(map.DescribePosition(target), TEXT_SIZE, Color.LightGray, WIDTH - PADDING * 2, ref y);
        _way = AddText(map.DescribeWayTo(target), TEXT_SIZE, Color.LightGray, WIDTH - PADDING * 2, ref y);

        AddButtons(buttons, ref y);
        Height = background.Height = y;

        var close = new MapTextButton("x", () => _map.Select(null));
        close.X = WIDTH - close.Width - 3;
        close.Y = 3;
        Add(close);
    }

    /// <inheritdoc/>
    public override void Update()
    {
        base.Update();

        if (IsDisposed || Time.Ticks < _nextWay)
            return;

        _nextWay = Time.Ticks + WAY_INTERVAL;
        string way = _map.DescribeWayTo(Target);

        if (_way.Text != way)
            _way.Text = way;
    }

    private TextBox AddText(string text, int size, Color color, int width, ref int y)
    {
        // Players write names and notes, so nothing in them is a command
        var options = new TextBox.RTLOptions { Width = width, ConvertHtmlColors = false, SupportsCommands = false, MultiLine = true };
        TextBox box = TextBox.GetOne(text, TrueTypeLoader.EMBEDDED_FONT, size, color, options);
        box.X = PADDING;
        box.Y = y;
        Add(box);

        if (text.Length > 0)
            y += box.MeasuredSize.Y + LINE_GAP;

        return box;
    }

    private void AddButtons(IEnumerable<(string Text, Action OnClick)> buttons, ref int y)
    {
        int x = PADDING;
        y += LINE_GAP;

        foreach ((string text, Action onClick) in buttons)
        {
            var button = new MapTextButton(text, onClick);

            if (x > PADDING && x + button.Width > WIDTH - PADDING)
            {
                x = PADDING;
                y += MapTextButton.HEIGHT + BUTTON_GAP;
            }

            button.X = x;
            button.Y = y;
            Add(button);
            x += button.Width + BUTTON_GAP;
        }

        y += MapTextButton.HEIGHT + PADDING;
    }
}
