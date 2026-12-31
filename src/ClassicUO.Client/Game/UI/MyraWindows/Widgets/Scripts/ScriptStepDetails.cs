#nullable enable
using System;
using System.Collections.Generic;
using ClassicUO.Configuration;
using ClassicUO.Game.GameObjects;
using ClassicUO.LegionScripting.Steps;
using Myra.Graphics2D.UI;

namespace ClassicUO.Game.UI.MyraWindows.Widgets.Scripts;

/// <summary>What can be changed about the chosen step</summary>
public sealed class ScriptStepDetails : VerticalStackPanel
{
    private const int NUMBER_WIDTH = 80;
    private const int TEXT_WIDTH = 220;
    private const float LONGEST_WAIT = 3600;
    private const int MOST_ITEMS = 60000;

    private readonly StepEditor _editor;
    private readonly World _world;
    private readonly GameStepWorld _things;
    private ScriptStep? _shown;
    private (StepAim Aim, uint Serial, uint Destination, bool ToBackpack, StepSpot Spot) _shownWith;
    private bool _wasRecording;
    private Action<object>? _pick;

    /// <summary>Makes the panel</summary>
    /// <param name="editor">Where the chosen step comes from and changes go</param>
    /// <param name="world">Where things can be picked</param>
    public ScriptStepDetails(StepEditor editor, World world)
    {
        _editor = editor;
        _world = world;
        _things = new GameStepWorld(world);
        Spacing = 6;
    }

    /// <summary>
    /// Shows the chosen step. Left alone when the change came from one of its own boxes, which would lose the keyboard.
    /// </summary>
    public void Refresh()
    {
        ScriptStep? step = _editor.IsRecording ? null : _editor.Step;
        var with = step == null ? default : (step.Aim, step.Serial, step.Destination, step.ToBackpack, step.Spot);

        if (ReferenceEquals(step, _shown) && with == _shownWith && _wasRecording == _editor.IsRecording && Widgets.Count > 0)
            return;

        CancelPick();
        _shown = step;
        _shownWith = with;
        _wasRecording = _editor.IsRecording;
        Widgets.Clear();

        if (step == null)
        {
            Say(_editor.IsRecording ? "scriptsteps_details_recording" : "scriptsteps_details_none");

            return;
        }

        AddButtons();
        AddFields(step);
    }

    /// <summary>Takes the target cursor away if it is up for this panel</summary>
    public void CancelPick()
    {
        Action<object>? pick = _pick;
        _pick = null;

        if (_world.TargetManager.IsCurrentTargetingAction(pick))
            _world.TargetManager.CancelTarget();
    }

    private void AddButtons() => Widgets.Add(new HorizontalStackPanel
    {
        Spacing = 2,
        Widgets =
        {
            new MyraButton(TazLang.Get("scriptsteps_up"), () => _editor.Move(-1)),
            new MyraButton(TazLang.Get("scriptsteps_down"), () => _editor.Move(1)),
            new MyraButton(TazLang.Get("scriptsteps_copy"), _editor.Repeat),
            new MyraButton(TazLang.Get("scriptsteps_remove"), _editor.Remove)
        }
    });

    private void AddFields(ScriptStep step)
    {
        switch (step.Kind)
        {
            case ScriptStepKind.Wait:
                AddSeconds(step, "scriptsteps_seconds");

                break;

            case ScriptStepKind.Use or ScriptStepKind.Equip:
                AddAims(step, StepAim.ThisOne, StepAim.AnyOfKind);
                AddPick(step);

                break;

            case ScriptStepKind.Mount or ScriptStepKind.MenuChoice:
                AddPick(step);

                break;

            case ScriptStepKind.Attack:
                AddAims(step, StepAim.ThisOne, StepAim.NearestEnemy, StepAim.LastTarget);
                AddPick(step);

                break;

            case ScriptStepKind.Target:
                AddAims(
                    step,
                    StepAim.ThisOne,
                    StepAim.AnyOfKind,
                    StepAim.Self,
                    StepAim.LastTarget,
                    StepAim.NearestEnemy,
                    StepAim.LetMeChoose
                );
                AddPick(step);
                AddSeconds(step, "scriptsteps_patience_target");

                break;

            case ScriptStepKind.TargetSpot:
                AddAims(step, StepAim.ThisOne, StepAim.SameDirection, StepAim.LetMeChoose);
                Widgets.Add(new MyraButton(TazLang.Get("scriptsteps_pick_spot"), () => Pick(step, picked => PointAtSpot(step, picked))));
                AddSeconds(step, "scriptsteps_patience_target");

                break;

            case ScriptStepKind.Cast or ScriptStepKind.Skill:
                AddText(step.Kind == ScriptStepKind.Cast ? "scriptsteps_spell" : "scriptsteps_skill", step.Name, text => step.Name = text);

                break;

            case ScriptStepKind.Say:
                AddText("scriptsteps_words", step.Text, text => step.Text = text);

                break;

            case ScriptStepKind.Move:
                AddMove(step);

                break;

            case ScriptStepKind.WindowButton:
                AddEntries(step);
                AddSeconds(step, "scriptsteps_patience_window");

                break;

            case ScriptStepKind.ListChoice or ScriptStepKind.GrayListChoice:
                AddSeconds(step, "scriptsteps_patience_window");

                break;

            case ScriptStepKind.Walk:
                Say(step.EndsElsewhere ? "scriptsteps_walk_elsewhere" : "scriptsteps_walk");

                break;
        }
    }

    private void AddMove(ScriptStep step)
    {
        AddAims(step, StepAim.ThisOne, StepAim.AnyOfKind);
        AddPick(step);

        var amount = new IntegerInputBox { MinValue = 0, MaxValue = MOST_ITEMS, Width = NUMBER_WIDTH, Value = step.Amount };
        amount.ValueChanged += (_, args) => _editor.Do(() => step.Amount = args.NewValue, amount);
        AddLabelled("scriptsteps_amount", amount);

        Widgets.Add(new MyraButton(TazLang.Get("scriptsteps_pick_destination"), () => Pick(step, picked =>
        {
            if (picked is Entity target)
                StepRecorder.MoveTo(step, target.Serial, _things);
        })));

        if (!step.ToBackpack)
        {
            Widgets.Add(new MyraButton(TazLang.Get("scriptsteps_to_backpack"), () => _editor.Do(() =>
            {
                step.ToBackpack = true;
                step.Destination = 0;
            })));
        }
    }

    private void AddAims(ScriptStep step, params StepAim[] aims)
    {
        var options = new List<RadioOption<StepAim>>();

        foreach (StepAim aim in aims)
        {
            // Creatures and places have no picture to look for
            if (aim == StepAim.AnyOfKind && step.Graphic == 0)
                continue;

            options.Add(new RadioOption<StepAim>(aim, AimText(step, aim)));
        }

        if (options.Count > 1)
        {
            var choice = new RadioGroup<StepAim>(TazLang.Get("scriptsteps_aim"), step.Aim, [.. options]);
            choice.SelectionChanged += (_, aim) => Later(() => _editor.Do(() => step.Aim = aim));
            Widgets.Add(choice);
        }

        if (step.Aim == StepAim.AnyOfKind)
        {
            Widgets.Add(MyraCheckButton.CreateWithCallback(
                step.SameColour,
                same => _editor.Do(() => step.SameColour = same),
                TazLang.Get("scriptsteps_same_colour")
            ));
        }
    }

    private static string AimText(ScriptStep step, StepAim aim) => aim switch
    {
        StepAim.AnyOfKind => TazLang.Get("scriptsteps_aim_any", [StepDescriber.NameOr(step.Name)]),
        StepAim.Self => TazLang.Get("scriptsteps_aim_self"),
        StepAim.LastTarget => TazLang.Get("scriptsteps_aim_last"),
        StepAim.NearestEnemy => TazLang.Get("scriptsteps_aim_enemy"),
        StepAim.LetMeChoose => TazLang.Get("scriptsteps_aim_choose"),
        StepAim.SameDirection => TazLang.Get("scriptsteps_aim_direction"),
        _ when step.Kind == ScriptStepKind.TargetSpot => TazLang.Get("scriptsteps_aim_spot"),
        _ => TazLang.Get("scriptsteps_aim_this")
    };

    private void AddPick(ScriptStep step) => Widgets.Add(new MyraButton(TazLang.Get("scriptsteps_pick"), () => Pick(step, picked =>
    {
        if (picked is Entity target)
            StepRecorder.PointAt(step, target.Serial, _things);
    })));

    // The step may be gone by the time something is picked
    private void Pick(ScriptStep step, Action<object> use)
    {
        CancelPick();
        _pick = picked =>
        {
            _pick = null;

            if (picked != null && ReferenceEquals(step, _editor.Step))
                _editor.Do(() => use(picked));
        };
        _world.TargetManager.SetTargeting(_pick);
    }

    private void PointAtSpot(ScriptStep step, object picked)
    {
        if (picked is not GameObject target)
            return;

        StepSpot from = _things.Player;
        step.Spot = new StepSpot(target.X, target.Y, target.Z);
        step.Offset = new StepSpot(target.X - from.X, target.Y - from.Y, target.Z - from.Z);
        step.Graphic = target is Static or Multi ? target.Graphic : (ushort)0;

        if (step.Aim == StepAim.LetMeChoose)
            step.Aim = StepAim.ThisOne;
    }

    private void AddSeconds(ScriptStep step, string label)
    {
        var box = new FloatInputBox { MinValue = 0, MaxValue = LONGEST_WAIT, Width = NUMBER_WIDTH, Value = (float)step.Seconds };
        box.ValueChanged += (_, args) => _editor.Do(() => step.Seconds = Math.Round(args.NewValue, 2), box);
        AddLabelled(label, box);
    }

    private void AddText(string label, string text, Action<string> change)
    {
        var box = new MyraInputBox { Text = text, Width = TEXT_WIDTH };
        box.TextChangedByUser += (_, _) => _editor.Do(() => change(box.Text ?? string.Empty), box);
        Say(label);
        Widgets.Add(box);
    }

    private void AddEntries(ScriptStep step)
    {
        for (int i = 0; i < step.Entries.Count; i++)
        {
            int place = i;
            AddText("scriptsteps_typed", step.Entries[i].Text, text => step.Entries[place] = step.Entries[place] with { Text = text });
        }
    }

    private void AddLabelled(string label, Widget box)
    {
        Say(label);
        Widgets.Add(box);
    }

    private void Say(string key) => Widgets.Add(new MyraLabel(TazLang.Get(key), MyraLabel.TextStyle.P));

    // The radio buttons are still handling the click, and the change takes them away
    private static void Later(Action action) => Managers.MainThreadQueue.EnqueueAction(action);
}
