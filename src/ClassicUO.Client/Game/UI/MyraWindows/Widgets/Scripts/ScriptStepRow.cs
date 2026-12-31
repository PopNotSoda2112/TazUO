#nullable enable
using System;
using ClassicUO.Game.UI.MyraWindows.Theme;
using ClassicUO.Game.UI.MyraWindows.Widgets.ArtTexture;
using ClassicUO.LegionScripting.Steps;
using Microsoft.Xna.Framework;
using Myra.Events;
using Myra.Graphics2D;
using Myra.Graphics2D.Brushes;
using Myra.Graphics2D.UI;

namespace ClassicUO.Game.UI.MyraWindows.Widgets.Scripts;

/// <summary>One line of the step list: number, picture and what the step does. Reused for whichever step is on its line.</summary>
public sealed class ScriptStepRow : HorizontalStackPanel
{
    private const int NUMBER_WIDTH = 36;
    private const int PICTURE_SIZE = 28;
    private const int INDENT = 18;
    private const int MOST_INDENTS = 12;
    private static readonly SolidBrush _chosenFill = new(new Color(70, 100, 140, 160));

    private readonly Action<int> _choose;
    private readonly int _index;
    private readonly MyraLabel _text = new(string.Empty, MyraLabel.TextStyle.P);
    private readonly Panel _picture = new() { Width = PICTURE_SIZE, Height = PICTURE_SIZE };
    private MyraArtTexture? _art;
    private (ushort Graphic, ushort Hue) _shown;

    /// <summary>Makes an empty line</summary>
    /// <param name="index">Its place in the list</param>
    /// <param name="choose">Called with <paramref name="index"/> when it is clicked</param>
    public ScriptStepRow(int index, Action<int> choose)
    {
        _index = index;
        _choose = choose;
        Spacing = 4;
        Padding = new Thickness(2);
        HorizontalAlignment = HorizontalAlignment.Stretch;
        Widgets.Add(new MyraLabel((index + 1).ToString(), MyraLabel.TextStyle.P)
        {
            Width = NUMBER_WIDTH,
            TextColor = MyraTheme.Current.DisabledText
        });
        Widgets.Add(_picture);
        Widgets.Add(_text);
        StackPanel.SetProportionType(_text, ProportionType.Fill);
    }

    /// <summary>Shows a step</summary>
    /// <param name="step">The step</param>
    /// <param name="chosen">Whether it is the chosen one</param>
    /// <param name="depth">How many "if" steps it is inside of</param>
    public void Show(ScriptStep step, bool chosen, int depth)
    {
        string text = StepDescriber.Describe(step);

        if (_text.Text != text)
            _text.Text = text;

        Background = chosen ? _chosenFill : null;
        int indent = Math.Min(depth, MOST_INDENTS) * INDENT;
        _picture.Margin = new Thickness(indent, 0, 0, 0);

        // A width counts the margin
        _picture.Width = PICTURE_SIZE + indent;
        bool hasPicture = StepBlocks.Opens(step)
            ? StepConditions.IsOn(step) && step.Check == StepCheck.Carrying
            : step.Aim is StepAim.ThisOne or StepAim.AnyOfKind;
        ShowPicture(hasPicture ? step.Graphic : (ushort)0, step.Hue);
    }

    /// <summary>Frees the picture; for a line that is taken out</summary>
    public void Release() => ShowPicture(0, 0);

    /// <summary>Takes clicks beside the text too, which a line without a background would let through</summary>
    /// <inheritdoc />
    public override bool InputFallsThrough(Point localPos) => false;

    /// <inheritdoc />
    public override void OnTouchDown(TouchEventArgs args)
    {
        base.OnTouchDown(args);
        _choose(_index);
    }

    private void ShowPicture(ushort graphic, ushort hue)
    {
        if (_shown == (graphic, hue))
            return;

        _shown = (graphic, hue);
        _picture.Widgets.Clear();
        _art?.Dispose();
        _art = null;

        if (graphic == 0)
            return;

        _art = new MyraArtTexture(graphic, hue, PICTURE_SIZE)
        {
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center
        };
        _picture.Widgets.Add(_art);
    }
}
