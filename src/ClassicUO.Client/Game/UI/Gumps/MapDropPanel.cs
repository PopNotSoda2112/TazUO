#nullable enable
using System;
using ClassicUO.Game.UI.Controls;
using Microsoft.Xna.Framework.Graphics;

namespace ClassicUO.Game.UI.Gumps;

/// <summary>A button at the left of the world map that opens a list beside it</summary>
internal abstract class MapDropPanel : MapOverlay
{
    /// <summary>Width and height of the button</summary>
    public const int BUTTON_SIZE = 24;

    private const int GAP = 4;

    /// <summary>The space around the list</summary>
    protected const int PADDING = 5;

    private readonly int _buttonTop;
    private readonly int _listWidth;
    private readonly int _headerHeight;
    private readonly MapToolButton _button;
    private readonly AlphaBlendControl _background = new(0.75f);

    // Where it was last told to fit
    private int _bottom;
    private int _top;

    /// <summary>The list; its rows are <see cref="RowWidth"/> wide</summary>
    protected ScrollArea List { get; }

    /// <summary>Where the list and its header start, from the left</summary>
    protected static int ListX => BUTTON_SIZE + GAP + PADDING;

    /// <summary>How wide a row is</summary>
    protected int RowWidth => _listWidth - PADDING - ScrollArea.SCROLLBAR_WIDTH;

    /// <summary>Where the header goes, from the top</summary>
    protected int HeaderY => PADDING;

    /// <summary>The height of all rows together</summary>
    protected abstract int RowsHeight { get; }

    /// <summary>Whether the list is open</summary>
    public bool IsOpen { get; private set; }

    /// <summary>How far the list reaches beyond the button when it is open</summary>
    public int OpenWidth => GAP + _listWidth;

    /// <summary>Raised after the list opened</summary>
    public event Action? Opened;

    /// <summary>Makes the panel, to be placed on the map</summary>
    /// <param name="icon">The button's picture</param>
    /// <param name="tooltip">What the button does</param>
    /// <param name="buttonTop">Where the button goes, from the top of the map</param>
    /// <param name="listWidth">How wide the list is</param>
    /// <param name="headerHeight">The space to leave above the list</param>
    protected MapDropPanel(Texture2D icon, string tooltip, int buttonTop, int listWidth, int headerHeight = 0)
    {
        _buttonTop = buttonTop;
        _listWidth = listWidth;
        _headerHeight = headerHeight;
        AcceptMouseInput = false;

        _button = new MapToolButton(BUTTON_SIZE, icon, () => SetOpen(!IsOpen));
        _button.SetTooltip(tooltip);
        Add(_button);

        _background.X = BUTTON_SIZE + GAP;
        _background.Width = listWidth;
        _background.AcceptMouseInput = true;
        Add(_background);

        List = new ScrollArea(ListX, 0, listWidth - PADDING, 0, true) { ScrollStep = MapFilterRow.HEIGHT };
        Add(List);
        _background.IsVisible = List.IsVisible = false;
    }

    /// <summary>Opens or closes the list</summary>
    /// <param name="isOpen">Whether to open it</param>
    public void SetOpen(bool isOpen)
    {
        if (IsOpen == isOpen)
            return;

        IsOpen = isOpen;
        _background.IsVisible = List.IsVisible = isOpen;
        OnOpenChanged();
        FitInto(_bottom, _top);

        if (isOpen)
            Opened?.Invoke();
    }

    /// <summary>Fits the panel to the map; a list that doesn't fit beside the button moves up, then scrolls</summary>
    /// <param name="bottom">The lowest it may reach, from the top of the map</param>
    /// <param name="top">The highest it may reach</param>
    public void FitInto(int bottom, int top)
    {
        _bottom = bottom;
        _top = top;
        Width = BUTTON_SIZE;
        Height = BUTTON_SIZE;
        Y = _buttonTop;
        _button.Y = 0;

        if (!IsOpen)
            return;

        int around = _headerHeight + PADDING * 2;
        int least = around + MapFilterRow.HEIGHT;
        int height = Math.Clamp(bottom - top, least, Math.Max(least, around + RowsHeight));

        // Clicks only reach children inside this control, so it moves and the button stays where it was
        Y = Math.Clamp(bottom - height, Math.Min(top, _buttonTop), _buttonTop);
        _button.Y = _buttonTop - Y;
        _background.Height = height;
        List.Y = PADDING + _headerHeight;
        List.SetHeight(height - around);
        Width = BUTTON_SIZE + GAP + _listWidth;
        Height = Math.Max(_button.Y + BUTTON_SIZE, height);
    }

    /// <summary>Fits the panel again, after its rows changed</summary>
    protected void Refit() => FitInto(_bottom, _top);

    /// <summary>Called when the list was opened or closed, before it is fitted</summary>
    protected virtual void OnOpenChanged()
    {
    }
}
