#nullable enable
using System;
using ClassicUO.Common;
using ClassicUO.Common.Enums;
using ClassicUO.Configuration;
using ClassicUO.Game.Managers;
using ClassicUO.Game.Managers.MapEditing;
using ClassicUO.Game.UI.Controls;
using ClassicUO.Game.UI.Controls.ResizableComponents;
using ClassicUO.Game.UI.MyraWindows.Theme;
using ClassicUO.Game.UI.MyraWindows.Widgets;
using ClassicUO.Game.UI.MyraWindows.Widgets.Scripts;
using ClassicUO.LegionScripting;
using ClassicUO.LegionScripting.Steps;
using ClassicUO.Utility.Debounce;
using Microsoft.Xna.Framework;
using Myra.Graphics2D;
using Myra.Graphics2D.Brushes;
using Myra.Graphics2D.UI;
using Myra.Graphics2D.UI.WrapPanel;
using Runner = ClassicUO.LegionScripting.LegionScripting;

namespace ClassicUO.Game.UI.MyraWindows;

/// <summary>Records scripts and edits them step by step. Scripts written by hand open in the code editor instead.</summary>
public sealed class ScriptStepsWindow : MyraControl
{
    private const int LIST_WIDTH = 190;
    private const int DETAILS_WIDTH = 270;
    private const int LOOP_TIMES = 10;
    private const int SAVE_SIZE_AFTER = 350;
    private const int MOST_ROUNDS = 100000;
    private static readonly Point _defaultSize = new(1030, 570);
    private static readonly Point _smallestSize = new(790, 440);
    private static readonly SolidBrush _openFill = new(new Color(70, 100, 140, 160));
    private static readonly Color _recordingText = new(255, 110, 90);
    private static readonly Color _playingText = new(120, 220, 120);

    // Kept while the client runs, like the choice in the window
    private static bool _keepPauses = true;

    private readonly World _world;
    private readonly StepScriptStore _store;
    private readonly StepEditor _editor;
    private readonly VerticalStackPanel _scripts = new() { Spacing = 1 };
    private readonly ScriptStepList _steps;
    private readonly ScriptStepDetails _details;
    private readonly MyraGrid _stepPart = new();
    private readonly VerticalStackPanel _codePart = new() { Spacing = 6, Visible = false };
    private readonly MyraLabel _codeText = new(string.Empty, MyraLabel.TextStyle.P);
    private readonly MyraLabel _title = new(string.Empty, MyraLabel.TextStyle.H3);
    private readonly MyraLabel _message = new(string.Empty, MyraLabel.TextStyle.P);
    private readonly MyraButton _record;
    private readonly MyraButton _play;
    private readonly MyraButton _undo;
    private readonly IntegerInputBox _rounds;
    private readonly MyraCheckButton _forever;
    private readonly Debounce<Point?> _sizeDebounce;

    private ScriptFile? _script;
    private string _contents = string.Empty;
    private bool _updating;
    private bool _dirty = true;
    private bool _listDirty = true;

    private ScriptStepsWindow(World world) : base(TazLang.Get("scriptsteps_window_title"))
    {
        _world = world;
        _store = new StepScriptStore(world);
        _editor = new StepEditor(new GameStepWorld(world), Save);
        _steps = new ScriptStepList(_editor);
        _details = new ScriptStepDetails(_editor, world);
        _record = new MyraButton(TazLang.Get("scriptsteps_record"), ToggleRecording);
        _play = new MyraButton(TazLang.Get("scriptsteps_play"), TogglePlaying);
        _undo = new MyraButton(TazLang.Get("scriptsteps_undo"), _editor.Undo);
        _rounds = new IntegerInputBox { MinValue = 1, MaxValue = MOST_ROUNDS, Width = 70, Value = 1 };
        _rounds.ValueChanged += (_, _) => ChangeRounds();
        _forever = MyraCheckButton.CreateWithCallback(false, _ => ChangeRounds(), TazLang.Get("scriptsteps_forever"));
        _sizeDebounce = new Debounce<Point?>(size => MainThreadQueue.EnqueueAction(() => KeepSize(size)), SAVE_SIZE_AFTER);

        // The lists scroll by themselves
        _rootWindow.Props.Resize.ScrollerMode = ScrollViewerMode.None;
        _rootWindow.Props.Resize.MinWidth = _smallestSize.X;
        _rootWindow.Props.Resize.MinHeight = _smallestSize.Y;
        _rootWindow.MinWidth = _smallestSize.X;
        _rootWindow.MinHeight = _smallestSize.Y;
        SetRootContent(Build());
        RestorePlace();

        Runner.LoadScriptsFromFile();
        Runner.ScriptStarted += OnScriptStarted;
        Runner.ScriptStopped += OnScriptStopped;
        _editor.Changed += MarkDirty;

        if (StepScriptStore.List() is [var first, ..] && StepScriptFile.HasSteps(first.FileContents))
            Open(first);
    }

    /// <summary>Opens the window, or brings the open one to the front</summary>
    /// <param name="world">The world being played in</param>
    public static void Show(World world)
    {
        if (Find() is { } window)
        {
            window.SetInScreen();
            window.BringOnTop();
        }
        else
            UIManager.Add(new ScriptStepsWindow(world));
    }

    /// <summary>Has the window, when it is open, show scripts that were added, renamed or deleted elsewhere</summary>
    public static void RefreshList() => Find()?.MarkListDirty();

    /// <inheritdoc />
    public override void Update()
    {
        base.Update();

        if (IsDisposed)
            return;

        if (_dirty)
        {
            _dirty = false;
            Refresh();
        }
        else
            _steps.Follow();
    }

    /// <inheritdoc />
    public override void Dispose()
    {
        if (IsDisposed || IsClosing)
            return;

        Runner.ScriptStarted -= OnScriptStarted;
        Runner.ScriptStopped -= OnScriptStopped;
        _editor.Changed -= MarkDirty;
        _editor.Dispose();
        _rootWindow.LocationChanged -= OnMoved;
        _sizeDebounce.Flush();
        _sizeDebounce.Dispose();
        _steps.Release();
        _details.CancelPick();
        base.Dispose();
    }

    private static ScriptStepsWindow? Find()
    {
        foreach (IGui gui in UIManager.Gumps)
        {
            if (gui is ScriptStepsWindow { IsDisposed: false, IsClosing: false } window)
                return window;
        }

        return null;
    }

    private MyraGrid Build()
    {
        var grid = new MyraGrid { ColumnSpacing = 8 };
        grid.AddColumn(new Proportion(ProportionType.Pixels, LIST_WIDTH));
        grid.AddColumn(new Proportion(ProportionType.Fill));
        grid.AddRow();
        grid.AddRow(new Proportion(ProportionType.Fill));

        grid.AddWidget(Bar(
            new MyraButton(TazLang.Get("scriptsteps_new"), New),
            new MyraButton(TazLang.Get("scriptsteps_all"), ScriptManagerWindow.Show)
        ), 0, 0);
        grid.AddWidget(new ScrollViewer { Content = _scripts, ShowHorizontalScrollBar = false }, 1, 0);
        grid.AddWidget(_title, 0, 1);
        BuildSteps();
        grid.AddWidget(_stepPart, 1, 1);

        _codePart.Widgets.Add(_codeText);
        _codePart.Widgets.Add(Bar(
            new MyraButton(TazLang.Get("scriptsteps_code"), OpenCode),
            new MyraButton(TazLang.Get("scriptsteps_rename"), Rename),
            new DangerButton(TazLang.Get("scriptsteps_delete"), Delete)
        ));
        grid.AddWidget(_codePart, 1, 1);

        return grid;
    }

    private void BuildSteps()
    {
        _stepPart.ColumnSpacing = 8;
        _stepPart.AddColumn(new Proportion(ProportionType.Fill));
        _stepPart.AddColumn(new Proportion(ProportionType.Pixels, DETAILS_WIDTH));
        _stepPart.AddRow(count: 2);
        _stepPart.AddRow(new Proportion(ProportionType.Fill));
        _stepPart.AddRow(count: 2);

        _stepPart.AddWidget(Bar(
            _record,
            _play,
            _undo,
            new MyraButton(TazLang.Get("scriptsteps_hotkey"), () => WithScript(script => _ = new ScriptHotkeyWindow(script))),
            new MyraButton(TazLang.Get("scriptsteps_rename"), Rename),
            new MyraButton(TazLang.Get("scriptsteps_code"), OpenCode),
            new DangerButton(TazLang.Get("scriptsteps_delete"), Delete)
        ), 0, 0, colspan: 2);
        _stepPart.AddWidget(Bar(
            new MyraButton(TazLang.Get("scriptsteps_add_wait"), () => Add(new ScriptStep { Kind = ScriptStepKind.Wait, Seconds = 1 })),
            new MyraButton(TazLang.Get("scriptsteps_add_say"), () => Add(new ScriptStep { Kind = ScriptStepKind.Say, Voice = "say" })),
            new MyraButton(TazLang.Get("scriptsteps_add_if"), AddIf),
            new MyraButton(TazLang.Get("scriptsteps_add_loop"), AddLoop),
            new MyraButton(TazLang.Get("scriptsteps_add_leaveloop"), AddLeaveLoop),
            new MyraButton(TazLang.Get("scriptsteps_add_stop"), () => Add(new ScriptStep { Kind = ScriptStepKind.Stop }))
        ), 1, 0, colspan: 2);
        _stepPart.AddWidget(_steps, 2, 0);
        _stepPart.AddWidget(new ScrollViewer { Content = _details, ShowHorizontalScrollBar = false }, 2, 1);
        _stepPart.AddWidget(Bar(
            new MyraLabel(TazLang.Get("scriptsteps_rounds"), MyraLabel.TextStyle.P),
            _rounds,
            _forever,
            MyraCheckButton.CreateWithCallback(_keepPauses, keep => _keepPauses = keep, TazLang.Get("scriptsteps_pauses"))
        ), 3, 0, colspan: 2);
        _stepPart.AddWidget(_message, 4, 0, colspan: 2);
    }

    private static WrapPanel Bar(params Widget[] widgets)
    {
        var bar = new WrapPanel
        {
            UniformSizing = false,
            Orientation = Orientation.Horizontal,
            HorizontalSpacing = 4,
            VerticalSpacing = 4
        };

        foreach (Widget widget in widgets)
            bar.Widgets.Add(widget);

        return bar;
    }

    private void Open(ScriptFile script)
    {
        // Ends a recording in the script it belongs to
        _editor.StopRecording();
        _script = script;
        Read();
        _message.Text = string.Empty;
    }

    private void Read()
    {
        _contents = _script == null ? string.Empty : StepScriptStore.Read(_script);
        ScriptSteps? steps = _script is null or ZipScriptFile ? null : StepScriptFile.Read(_contents);
        _codePart.Visible = _script != null && steps == null;
        _stepPart.Visible = !_codePart.Visible;
        _codeText.Text = TazLang.Get(StepScriptFile.HasSteps(_script?.FileContents) ? "scriptsteps_changed_by_hand" : "scriptsteps_by_hand");

        // Nothing may be saved over a script without readable steps
        ScriptFile? open = _script;
        _script = steps == null ? null : open;
        _editor.Open(steps ?? new ScriptSteps());
        _script = open;
        MarkListDirty();
    }

    private bool Save(ScriptSteps steps)
    {
        if (_script == null || !_stepPart.Visible)
            return false;

        // Both changes are kept: the other one where it is, and these steps in a script of their own
        if (StepScriptStore.Read(_script) != _contents && _store.Create(TazLang.Get("scriptsteps_new_name")) is { } copy)
        {
            _message.Text = TazLang.Get("scriptsteps_changed_elsewhere", [StepScriptStore.NameOf(_script), StepScriptStore.NameOf(copy)]);
            _script = copy;
            ScriptsChanged();
        }

        if (StepScriptStore.Save(_script, steps, out string written))
        {
            _contents = written;

            return true;
        }

        _message.Text = TazLang.Get("scriptsteps_not_saved");

        return false;
    }

    private void New()
    {
        _editor.StopRecording();

        if (_store.Create(TazLang.Get("scriptsteps_new_name")) is { } script)
        {
            Open(script);
            ScriptsChanged();
        }
        else
            _message.Text = TazLang.Get("scriptsteps_not_saved");
    }

    private void AddIf()
    {
        var step = new ScriptStep { Kind = ScriptStepKind.If };
        StepConditions.Choose(step, StepCheck.Health);
        Add(step);
    }

    private void AddLoop()
    {
        var step = new ScriptStep { Kind = ScriptStepKind.Loop, Times = LOOP_TIMES };
        StepConditions.Choose(step, StepCheck.EnemyNear);
        Add(step);
    }

    private void AddLeaveLoop()
    {
        if (StepBlocks.IsInLoop(_editor.Script.Steps, _editor.Chosen + 1))
            Add(new ScriptStep { Kind = ScriptStepKind.LeaveLoop });
        else
            _message.Text = TazLang.Get("scriptsteps_no_loop");
    }

    private void Add(ScriptStep step)
    {
        _message.Text = string.Empty;

        if (_script == null)
            New();

        if (_script != null)
            _editor.Add(step);
    }

    private void ToggleRecording()
    {
        if (_editor.IsRecording)
        {
            _editor.StopRecording();

            return;
        }

        if (_script == null)
            New();

        if (_script == null)
            return;

        // Otherwise it would record itself
        if (_script.IsPlaying)
            Runner.StopScript(_script);

        _message.Text = string.Empty;
        _editor.StartRecording(_keepPauses);
    }

    private void TogglePlaying() => WithScript(script =>
    {
        _editor.StopRecording();

        if (script.IsPlaying)
            Runner.StopScript(script);
        else if (_editor.Script.Steps.Count > 0)
            Runner.PlayScript(script);
    });

    private void ChangeRounds()
    {
        if (_updating)
            return;

        int rounds = _forever.IsChecked ? 0 : _rounds.Value;

        if (_script != null)
            _editor.Do(() => _editor.Script.Rounds = rounds, _rounds);

        _rounds.Enabled = !_forever.IsChecked;
    }

    private void OpenCode() => WithScript(script =>
    {
        _editor.StopRecording();
        _ = new ScriptEditorWindow(script);
    });

    private void Rename() => WithScript(script =>
    {
        if (script is ZipScriptFile)
        {
            ScriptManagerWindow.Show();

            return;
        }

        var name = new MyraInputBox { Text = StepScriptStore.NameOf(script), Width = 240 };

        _ = new MyraDialog(TazLang.Get("scriptsteps_rename"), name, confirmed =>
        {
            string typed = name.Text?.Trim() ?? string.Empty;

            if (!confirmed)
                return;

            // A leading _ hides a script from the client
            if (!TemplateStore.IsValidName(typed) || typed[0] == '_')
                _message.Text = TazLang.Get("scriptsteps_bad_name");
            else if (!StepScriptStore.Rename(script, typed))
                _message.Text = TazLang.Get("scriptsteps_name_taken");

            ScriptsChanged();
        });
    });

    private void Delete() => WithScript(script =>
    {
        if (script is ZipScriptFile)
        {
            ScriptManagerWindow.Show();

            return;
        }

        _editor.StopRecording();
        string question = TazLang.Get("scriptsteps_delete_confirm", [StepScriptStore.NameOf(script)]);

        _ = new MyraDialog(TazLang.Get("scriptsteps_delete"), new MyraLabel(question, MyraLabel.TextStyle.P), confirmed =>
        {
            if (!confirmed)
                return;

            if (!StepScriptStore.Delete(script))
                _message.Text = TazLang.Get("scriptsteps_not_deleted");
            else if (_script == script)
            {
                _script = null;
                Read();
            }

            ScriptsChanged();
        });
    });

    private void WithScript(Action<ScriptFile> action)
    {
        if (_script != null)
            action(_script);
    }

    private void Refresh()
    {
        // While recording it stays, and the next step goes into a script of its own
        if (_listDirty && _script != null && !_editor.IsRecording && !Runner.LoadedScripts.Contains(_script))
        {
            _script = null;
            Read();
        }

        bool recording = _editor.IsRecording;
        bool playing = _script?.IsPlaying == true;

        _title.Text = _script == null
            ? TazLang.Get("scriptsteps_welcome")
            : StepScriptStore.NameOf(_script) + (recording ? TazLang.Get("scriptsteps_is_recording") : playing ? TazLang.Get("scriptsteps_is_playing") : string.Empty);
        _title.TextColor = recording ? _recordingText : playing ? _playingText : Color.White;
        _record.Text = TazLang.Get(recording ? "scriptsteps_record_stop" : "scriptsteps_record");
        _play.Text = TazLang.Get(playing ? "scriptsteps_play_stop" : "scriptsteps_play");
        _undo.Enabled = _editor.CanUndo;

        _updating = true;
        _forever.IsChecked = _editor.Script.Rounds == 0;
        _rounds.Enabled = !_forever.IsChecked;

        if (_editor.Script.Rounds > 0)
            _rounds.Value = _editor.Script.Rounds;

        _updating = false;
        _steps.Refresh();
        _details.Refresh();

        if (_listDirty)
        {
            _listDirty = false;
            ShowScripts();
        }
    }

    private void ShowScripts()
    {
        _scripts.Widgets.Clear();

        foreach (ScriptFile script in StepScriptStore.List())
        {
            var name = new MyraLabel(StepScriptStore.NameOf(script), MyraLabel.TextStyle.P)
            {
                HorizontalAlignment = HorizontalAlignment.Stretch,
                Background = script == _script ? _openFill : null,
                Tooltip = script.RelativePath
            };

            if (script.IsPlaying)
                name.TextColor = _playingText;
            else if (!StepScriptFile.HasSteps(script.FileContents))
                name.TextColor = MyraTheme.Current.DisabledText;

            name.TouchDown += (_, _) =>
            {
                if (script != _script)
                    Defer(() => Open(script));
            };
            _scripts.Widgets.Add(name);
        }
    }

    private void MarkDirty() => _dirty = true;

    private void MarkListDirty() => _dirty = _listDirty = true;

    private void ScriptsChanged()
    {
        MarkListDirty();
        ScriptManagerWindow.Instance?.Refresh();
    }

    // Both are raised on the thread that starts or stops the script
    private void OnScriptStarted(object? sender, ScriptFile script) => MainThreadQueue.EnqueueAction(() =>
    {
        if (!IsDisposed && script == _script)
            _editor.StopRecording();

        MarkListDirty();
    });

    private void OnScriptStopped(object? sender, ScriptFile script) => MainThreadQueue.EnqueueAction(MarkListDirty);

    private void RestorePlace()
    {
        _rootWindow.Props.InitialSizeStore = new Accessor<Point?>(
            () => ProfileManager.CurrentProfile?.ScriptStepsWindowSize is { X: > 0, Y: > 0 } size ? size : _defaultSize,
            size => _sizeDebounce.Invoke(size)
        );

        if (ProfileManager.CurrentProfile?.ScriptStepsWindowPosition is { } place && place != Point.Zero)
        {
            SetPosition(place.X, place.Y);
            SetInScreen();
        }
        else
            CenterInViewPort();

        _rootWindow.LocationChanged += OnMoved;
    }

    private static void KeepSize(Point? size) =>
        ProfileManager.CurrentProfile?.ScriptStepsWindowSize = size is { X: > 0, Y: > 0 } kept ? kept : Point.Zero;

    private void OnMoved(object? sender, EventArgs e) =>
        ProfileManager.CurrentProfile?.ScriptStepsWindowPosition = new Point(_rootWindow.Left, _rootWindow.Top);
}
