#nullable enable

using ClassicUO.Assets;
using ClassicUO.Game.GameObjects;
using ClassicUO.Renderer;

namespace ClassicUO.Game.UI.Controls;

/// <summary>Text in the look of the server's painted windows: one line, or wrapped when it has a width</summary>
public sealed class PaintedText : Control
{
    /// <summary>The colours of those windows, as RRGGBB</summary>
    public const int TITLE = 0xEABD6F, NAME = 0xF7FBDE, HELP = 0xDDDDDD, CHOSEN = 0x81DB9F, WARNING = 0xed6060;

    private readonly RenderedText _rendered;
    private readonly TEXT_ALIGN_TYPE _align;
    private readonly int _boxWidth;
    private readonly bool _isBig;
    private string _text;
    private int _colour;

    /// <param name="x">Left edge, or the middle or right edge when aligned there and without a width</param>
    /// <param name="y">Top edge</param>
    /// <param name="text">The text</param>
    /// <param name="colour">Its colour, as RRGGBB</param>
    /// <param name="width">The width to align and wrap it in, or 0</param>
    /// <param name="align">Where it goes in that width</param>
    /// <param name="isBig">For titles</param>
    public PaintedText(int x, int y, string text, int colour = NAME, int width = 0, TEXT_ALIGN_TYPE align = TEXT_ALIGN_TYPE.TS_LEFT, bool isBig = false)
    {
        X = x;
        Y = y;
        _text = text;
        _colour = colour;
        _boxWidth = width;
        _align = align;
        _isBig = isBig;
        _rendered = RenderedText.Create(string.Empty, font: 1, maxWidth: width, align: align, isHTML: true);
        AcceptMouseInput = false;
        WantUpdateSize = false;
        Render();
    }

    /// <summary>The text</summary>
    public string Text
    {
        get => _text;
        set
        {
            if (_text == value)
                return;

            _text = value;
            Render();
        }
    }

    /// <summary>The colour, as RRGGBB</summary>
    public int Colour
    {
        get => _colour;
        set
        {
            if (_colour == value)
                return;

            _colour = value;
            Render();
        }
    }

    private void Render()
    {
        string text = _isBig ? $"<BIG>{_text}</BIG>" : _text;
        _rendered.Text = $"<BASEFONT COLOR=#{_colour:X6}>{text}</BASEFONT>";
        Width = _boxWidth > 0 ? _boxWidth : _rendered.Width;
        Height = _rendered.Height;
    }

    public override bool Draw(UltimaBatcher2D batcher, int x, int y)
    {
        int offset = _boxWidth > 0
            ? 0
            : _align switch
            {
                TEXT_ALIGN_TYPE.TS_CENTER => -_rendered.Width / 2,
                TEXT_ALIGN_TYPE.TS_RIGHT => -_rendered.Width,
                _ => 0
            };

        _rendered.Draw(batcher, x + offset, y);

        return base.Draw(batcher, x, y);
    }

    public override void Dispose()
    {
        base.Dispose();
        _rendered.Destroy();
    }
}
