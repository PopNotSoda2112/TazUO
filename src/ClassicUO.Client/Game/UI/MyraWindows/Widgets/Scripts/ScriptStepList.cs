#nullable enable
using System;
using System.Collections.Generic;
using ClassicUO.Configuration;
using ClassicUO.LegionScripting.Steps;
using Microsoft.Xna.Framework;
using Myra.Graphics2D.UI;

namespace ClassicUO.Game.UI.MyraWindows.Widgets.Scripts;

/// <summary>The steps of a script, one below the other</summary>
public sealed class ScriptStepList : ScrollViewer
{
    private readonly StepEditor _editor;
    private readonly VerticalStackPanel _lines = new() { Spacing = 1, HorizontalAlignment = HorizontalAlignment.Stretch };
    private readonly MyraLabel _empty = new(string.Empty, MyraLabel.TextStyle.P);
    private readonly List<ScriptStepRow> _rows = [];
    private int _shown = -1;

    /// <summary>Makes the list</summary>
    /// <param name="editor">What it shows, and where a click chooses</param>
    public ScriptStepList(StepEditor editor)
    {
        _editor = editor;
        Content = _lines;
        ShowHorizontalScrollBar = false;
        _lines.Widgets.Add(_empty);
    }

    /// <summary>Shows the steps as they are now</summary>
    public void Refresh()
    {
        List<ScriptStep> steps = _editor.Script.Steps;

        while (_rows.Count < steps.Count)
        {
            var row = new ScriptStepRow(_rows.Count, _editor.Choose);
            _rows.Add(row);
            _lines.Widgets.Add(row);
        }

        while (_rows.Count > steps.Count)
        {
            _rows[^1].Release();
            _lines.Widgets.Remove(_rows[^1]);
            _rows.RemoveAt(_rows.Count - 1);
        }

        int depth = 0;

        for (int i = 0; i < steps.Count; i++)
        {
            depth = StepBlocks.Depth(i > 0 ? steps[i - 1] : null, depth, steps[i]);
            _rows[i].Show(steps[i], i == _editor.Chosen, depth);
        }

        _empty.Visible = steps.Count == 0;
        _empty.Text = TazLang.Get(_editor.IsRecording ? "scriptsteps_empty_recording" : "scriptsteps_empty");
    }

    /// <summary>Scrolls to the chosen step when another one was chosen. Needs the lines laid out, so call it each frame.</summary>
    public void Follow()
    {
        if (_shown == _editor.Chosen)
            return;

        if (_editor.Chosen < 0 || _editor.Chosen >= _rows.Count)
        {
            _shown = _editor.Chosen;

            return;
        }

        Rectangle line = _rows[_editor.Chosen].ContainerBounds;

        // A new line has no place yet
        if (line.Height == 0)
            return;

        _shown = _editor.Chosen;
        int top = ScrollPosition.Y;
        int height = ActualBounds.Height;

        if (line.Y < top)
            top = line.Y;
        else if (line.Bottom > top + height)
            top = line.Bottom - height;

        ScrollPosition = new Point(0, Math.Clamp(top, 0, Math.Max(0, ScrollMaximum.Y)));
    }

    /// <summary>Frees the pictures</summary>
    public void Release()
    {
        foreach (ScriptStepRow row in _rows)
            row.Release();
    }
}
