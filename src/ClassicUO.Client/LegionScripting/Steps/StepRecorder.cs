#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace ClassicUO.LegionScripting.Steps;

/// <summary>
/// Turns what <see cref="ScriptRecorder"/> hears into steps. Use a fresh one for each recording.
/// </summary>
/// <param name="world">Looks up names and places while they can still be seen</param>
public sealed class StepRecorder(IStepWorld world)
{
    /// <summary>Longest time a step waits for a cursor or window, unless the player had to wait longer</summary>
    public const double DEFAULT_PATIENCE = 5;

    private const double SHORTEST_WAIT = 0.5;
    private const double EXTRA_PATIENCE = 3;
    private const double MOST_PATIENCE = 120;
    private const uint SAME_MOMENT = 50;
    private const int TILES_PER_SPOT = 8;
    private const uint LONG_STOP = 2000;

    private uint _waited;
    private bool _started;
    private ScriptStep? _last;
    private int _tilesSinceSpot;
    private readonly Dictionary<uint, uint> _dropped = [];

    /// <summary>Whether the player's pauses become steps</summary>
    public bool KeepPauses { get; set; } = true;

    /// <summary>Adds an action to the steps</summary>
    /// <param name="action">What the player did</param>
    /// <param name="steps">The steps to add it to</param>
    /// <param name="position">Where to add it</param>
    /// <returns>Where the next action goes</returns>
    public int Record(RecordedAction action, List<ScriptStep> steps, int position)
    {
        _waited += action.DelayFromPrevious;

        if (action.ActionType == ScriptRecorder.ACTION_JUMP)
        {
            if (_last is { Kind: ScriptStepKind.Walk })
                _last.EndsElsewhere = true;

            return position;
        }

        if (IsWalk(action) && Extend())
        {
            _waited = 0;

            return position;
        }

        if (IsQueuedDrop(action) || Translate(action) is not { } step || IsRepeat(action, step))
            return position;

        double waited = _started ? _waited / 1000.0 : 0;
        _waited = 0;
        _started = true;

        if (WaitsByItself(step.Kind))
            step.Seconds = Math.Clamp(Math.Ceiling(waited + EXTRA_PATIENCE), DEFAULT_PATIENCE, MOST_PATIENCE);
        else if (KeepPauses && waited >= SHORTEST_WAIT)
            steps.Insert(position++, new ScriptStep { Kind = ScriptStepKind.Wait, Seconds = Math.Round(waited, 1) });

        steps.Insert(position++, step);
        _last = step;

        return position;
    }

    /// <summary>Whether a step waits until the game is ready for it</summary>
    /// <param name="kind">The kind of step</param>
    /// <returns>True when a pause before it isn't needed</returns>
    public static bool WaitsByItself(ScriptStepKind kind) =>
        kind is ScriptStepKind.Target or ScriptStepKind.TargetSpot or ScriptStepKind.WindowButton
            or ScriptStepKind.ListChoice or ScriptStepKind.GrayListChoice;

    /// <summary>Makes a step act on something else</summary>
    /// <param name="step">The step to change</param>
    /// <param name="serial">The item or creature</param>
    /// <param name="world">Looks it up</param>
    public static void PointAt(ScriptStep step, uint serial, IStepWorld world)
    {
        StepThing thing = world.Find(serial) ?? new StepThing();

        step.Serial = serial;
        step.Name = thing.Name;
        step.Graphic = thing.Graphic;
        step.Hue = thing.Hue;
        step.Aim = thing.IsPlayer
            ? StepAim.Self
            : thing is { IsCarried: true, IsContainer: false } && step.Kind != ScriptStepKind.Equip && (step.Kind != ScriptStepKind.Move || thing.IsStackable)
                ? StepAim.AnyOfKind
                : StepAim.ThisOne;
    }

    /// <summary>Makes a step move its item somewhere else</summary>
    /// <param name="step">The step to change</param>
    /// <param name="serial">The container or creature</param>
    /// <param name="world">Looks it up</param>
    public static void MoveTo(ScriptStep step, uint serial, IStepWorld world)
    {
        StepThing? thing = world.Find(serial);

        // Dropping onto a pile names the pile, which may be used up by the next time
        if (thing is { IsContainer: false, Container: not 0 })
        {
            serial = thing.Container;
            thing = world.Find(serial);
        }

        step.Destination = serial;
        step.DestinationName = thing?.Name ?? string.Empty;
        step.ToBackpack = thing is { IsBackpack: true } or { IsPlayer: true };
    }

    private static bool IsWalk(RecordedAction action) => action.ActionType is "walk" or "run";

    // One click can be heard twice: by the code that uses an item or casts a spell, and by the macro that asked for it
    private bool IsRepeat(RecordedAction action, ScriptStep step)
    {
        // A queued mount uses the creature when its turn comes
        if (step.Kind == ScriptStepKind.Use && _last is { Kind: ScriptStepKind.Mount } && _last.Serial == step.Serial)
            return true;

        if (_last == null || action.DelayFromPrevious >= SAME_MOMENT)
            return false;

        return step.Kind switch
        {
            ScriptStepKind.Cast => _last.Kind == ScriptStepKind.Cast && _last.Name.Equals(step.Name, StringComparison.OrdinalIgnoreCase),
            ScriptStepKind.Use or ScriptStepKind.Mount => _last.Kind == ScriptStepKind.Use && _last.Serial == step.Serial,
            _ => false
        };
    }

    // With queued moves on, a drop by hand is heard once more when its turn comes, then without an amount
    private bool IsQueuedDrop(RecordedAction action)
    {
        if (action.ActionType != "dragdrop")
            return false;

        uint item = Serial(action, "from");
        uint to = Serial(action, "to");

        if (action.Parameters.ContainsKey("amount"))
        {
            _dropped[item] = to;

            return false;
        }

        return _dropped.Remove(item, out uint before) && before == to;
    }

    // Goes on with the walk of the step before. A short pause in the middle isn't worth a step of its own.
    private bool Extend()
    {
        if (_last is not { Kind: ScriptStepKind.Walk, EndsElsewhere: false } walk || KeepPauses && _waited >= LONG_STOP)
            return false;

        walk.Tiles++;

        if (++_tilesSinceSpot > TILES_PER_SPOT)
        {
            walk.Path.Add(world.Player);
            _tilesSinceSpot = 1;
        }
        else
            walk.Path[^1] = world.Player;

        return true;
    }

    private ScriptStep? Translate(RecordedAction action)
    {
        switch (action.ActionType)
        {
            case "walk" or "run":
                _tilesSinceSpot = 1;

                return new ScriptStep { Kind = ScriptStepKind.Walk, Path = [world.Player], Tiles = 1 };

            case "useitem": return On(ScriptStepKind.Use, Serial(action, "serial"));
            case "target": return On(ScriptStepKind.Target, Serial(action, "serial"));
            case "attack": return On(ScriptStepKind.Attack, Serial(action, "serial"));
            case "equipitem": return On(ScriptStepKind.Equip, Serial(action, "serial"));
            case "mount": return On(ScriptStepKind.Mount, Serial(action, "serial"), StepAim.ThisOne);
            case "dismount": return new ScriptStep { Kind = ScriptStepKind.Dismount };
            case "bandageself": return new ScriptStep { Kind = ScriptStepKind.BandageSelf };
            case "cast": return new ScriptStep { Kind = ScriptStepKind.Cast, Name = Text(action, "spell") };
            case "useskill": return new ScriptStep { Kind = ScriptStepKind.Skill, Name = Text(action, "skill") };
            case "ability": return new ScriptStep { Kind = ScriptStepKind.Ability, Text = Text(action, "ability") };
            case "virtue": return new ScriptStep { Kind = ScriptStepKind.Virtue, Text = Text(action, "virtue") };

            case "say" or "partymsg" or "guildmsg" or "allymsg" or "whispermsg" or "yellmsg" or "emotemsg":
                return new ScriptStep { Kind = ScriptStepKind.Say, Voice = action.ActionType, Text = Text(action, "message") };

            case "targetlocation": return Spot(action);
            case "dragdrop": return Drop(action);
            case "replygump": return WindowButton(action);

            case "contextmenu":
            {
                ScriptStep step = On(ScriptStepKind.MenuChoice, Serial(action, "serial"), StepAim.ThisOne);
                step.Button = Number(action, "index");
                step.Text = world.MenuText(step.Serial, step.Button);

                return step;
            }

            case "menuresponse":
                return new ScriptStep
                {
                    Kind = ScriptStepKind.ListChoice,
                    Button = Number(action, "index"),
                    Graphic = (ushort)Number(action, "itemgraphic"),
                    Hue = (ushort)Number(action, "itemhue")
                };

            case "graymenuresponse": return new ScriptStep { Kind = ScriptStepKind.GrayListChoice, Button = Number(action, "index") };

            // Windows opening and closing by themselves: the steps that use them wait for them
            default: return null;
        }
    }

    private ScriptStep On(ScriptStepKind kind, uint serial, StepAim? aim = null)
    {
        var step = new ScriptStep { Kind = kind };
        PointAt(step, serial, world);

        if (aim is { } fixedAim)
            step.Aim = fixedAim;

        return step;
    }

    private ScriptStep Spot(RecordedAction action)
    {
        var spot = new StepSpot(Number(action, "x"), Number(action, "y"), Number(action, "z"));
        StepSpot from = world.Player;

        return new ScriptStep
        {
            Kind = ScriptStepKind.TargetSpot,
            Spot = spot,
            Offset = new StepSpot(spot.X - from.X, spot.Y - from.Y, spot.Z - from.Z),
            Graphic = (ushort)Number(action, "graphic")
        };
    }

    private ScriptStep Drop(RecordedAction action)
    {
        ScriptStep step = On(ScriptStepKind.Move, Serial(action, "from"));
        step.Amount = world.Find(step.Serial) is { IsWhole: true } ? 0 : Math.Max(0, Number(action, "amount"));
        uint to = Serial(action, "to");

        if (to is 0 or uint.MaxValue)
        {
            StepSpot from = world.Player;
            step.Spot = new StepSpot(Number(action, "x"), Number(action, "y"), from.Z);
            step.Offset = new StepSpot(step.Spot.X - from.X, step.Spot.Y - from.Y, 0);
        }
        else
            MoveTo(step, to, world);

        return step;
    }

    private ScriptStep WindowButton(RecordedAction action)
    {
        var step = new ScriptStep
        {
            Kind = ScriptStepKind.WindowButton,
            Window = Serial(action, "gumpid"),
            Button = Number(action, "button")
        };

        step.Name = world.ButtonText(step.Window, step.Button);

        if (action.Parameters.TryGetValue(ScriptRecorder.RAW_SWITCHES, out object? switches) && switches is uint[] ticked)
            step.Switches = [.. ticked];

        if (action.Parameters.TryGetValue(ScriptRecorder.RAW_ENTRIES, out object? entries) && entries is Tuple<ushort, string>[] typed)
            step.Entries = [.. typed.Select(entry => new StepEntry(entry.Item1, entry.Item2 ?? string.Empty))];

        return step;
    }

    private static uint Serial(RecordedAction action, string key) =>
        action.Parameters.TryGetValue(key, out object? value) ? Convert.ToUInt32(value, CultureInfo.InvariantCulture) : 0;

    private static int Number(RecordedAction action, string key) =>
        action.Parameters.TryGetValue(key, out object? value) ? Convert.ToInt32(value, CultureInfo.InvariantCulture) : 0;

    private static string Text(RecordedAction action, string key) =>
        action.Parameters.TryGetValue(key, out object? value) ? value?.ToString() ?? string.Empty : string.Empty;
}
