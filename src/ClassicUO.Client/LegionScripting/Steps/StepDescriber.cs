#nullable enable
using System.Globalization;
using ClassicUO.Configuration;

namespace ClassicUO.LegionScripting.Steps;

/// <summary>Says what steps do, in the player's language</summary>
public static class StepDescriber
{
    /// <summary>What a step does, as a sentence</summary>
    /// <param name="step">The step</param>
    /// <returns>The sentence</returns>
    public static string Describe(ScriptStep step) => step.Kind switch
    {
        ScriptStepKind.Wait => Text("wait", Seconds(step)),
        ScriptStepKind.Use => Text("use", Thing(step)),
        ScriptStepKind.Target => step.Aim == StepAim.LetMeChoose ? Text("target_choose") : Text("target", Thing(step)),
        ScriptStepKind.TargetSpot => Spot(step),
        ScriptStepKind.Cast => Text("cast", step.Name),
        ScriptStepKind.Skill => Text("skill", step.Name),
        ScriptStepKind.Say => Text("say_" + (StepScriptWriter.Voices.ContainsKey(step.Voice) ? step.Voice : "say"), step.Text),
        ScriptStepKind.Move => Move(step),
        ScriptStepKind.Equip => Text("equip", Thing(step)),
        ScriptStepKind.WindowButton => Button(step),
        ScriptStepKind.MenuChoice => step.Text.Length > 0
            ? Text("menu", step.Text, Thing(step))
            : Text("menu_number", (step.Button + 1).ToString(CultureInfo.InvariantCulture), Thing(step)),
        ScriptStepKind.ListChoice or ScriptStepKind.GrayListChoice => Text("list", step.Button.ToString(CultureInfo.InvariantCulture)),
        ScriptStepKind.Attack => Text("attack", Thing(step)),
        ScriptStepKind.BandageSelf => Text("bandage"),
        ScriptStepKind.Ability => Text(step.Text == "secondary" ? "ability_secondary" : "ability_primary"),
        ScriptStepKind.Virtue => Text("virtue", CultureInfo.InvariantCulture.TextInfo.ToTitleCase(step.Text)),
        ScriptStepKind.Mount => Text("mount", Thing(step)),
        ScriptStepKind.Dismount => Text("dismount"),
        ScriptStepKind.Walk => Text(step.EndsElsewhere ? "walk_elsewhere" : "walk", step.Tiles.ToString(CultureInfo.InvariantCulture)),
        ScriptStepKind.If => Text("if", Condition(step)),
        ScriptStepKind.Otherwise => Text("otherwise"),
        ScriptStepKind.EndIf => Text("endif"),
        ScriptStepKind.Stop => Text("stop"),
        ScriptStepKind.Loop => step.Repeat switch
        {
            StepRepeat.Times => Text("loop_times", step.Times.ToString(CultureInfo.CurrentCulture)),
            StepRepeat.While => Text("loop_while", Condition(step)),
            _ => Text("loop_until", Condition(step))
        },
        ScriptStepKind.EndLoop => Text("endloop"),
        ScriptStepKind.LeaveLoop => Text("leaveloop"),
        _ => step.Kind.ToString()
    };

    /// <summary>The words <see cref="StepScriptWriter"/> needs</summary>
    /// <returns>The words, in the player's language</returns>
    public static StepScriptWords Words() => new(
        Describe,
        TazLang.Get("scriptsteps_stop_noneleft"),
        TazLang.Get("scriptsteps_stop_notfound"),
        TazLang.Get("scriptsteps_stop_noway"),
        TazLang.Get("scriptsteps_stop_dead"),
        TazLang.Get("scriptsteps_stop_unset"),
        number => TazLang.Get("scriptsteps_stop_step", [number.ToString(CultureInfo.CurrentCulture)])
    );

    /// <summary>The name of a step's item or creature, or a stand-in when it has none</summary>
    /// <param name="name">The name</param>
    /// <returns>Never empty</returns>
    public static string NameOr(string name) => name.Length > 0 ? name : TazLang.Get("scriptsteps_something");

    private static string Thing(ScriptStep step) => step.Aim switch
    {
        StepAim.AnyOfKind => Text("thing_any", NameOr(step.Name)),
        StepAim.Self => Text("thing_self"),
        StepAim.LastTarget => Text("thing_last"),
        StepAim.NearestEnemy => Text("thing_enemy"),
        _ => NameOr(step.Name)
    };

    private static string Condition(ScriptStep step)
    {
        string key = "when_" + step.Check.ToString().ToLowerInvariant();
        string level = step.Level.ToString(CultureInfo.CurrentCulture);

        if (StepConditions.HasMaximum(step.Check))
            return Text(key + (step.Below ? "_below" : "_from"), step.Percent ? Text("when_percent", level) : level);

        if (step.Check == StepCheck.Carrying)
            return Text(key + (step.Below ? "_below" : "_from"), level, NameOr(step.Name));

        key += step.Not ? "_not" : string.Empty;

        return step.Check switch
        {
            StepCheck.EnemyNear => Text(key, level),
            StepCheck.Journal or StepCheck.Effect => Text(key, step.Text),
            _ => Text(key)
        };
    }

    private static string Spot(ScriptStep step) => step.Aim switch
    {
        StepAim.LetMeChoose => Text("target_choose"),
        StepAim.SameDirection => Text("target_direction", Direction(step.Offset)),
        _ => Text("target_spot", $"{step.Spot.X}, {step.Spot.Y}")
    };

    private static string Direction(StepSpot offset)
    {
        if (offset is { X: 0, Y: 0 })
            return Text("direction_here");

        string north = offset.Y == 0 ? string.Empty : Text(offset.Y < 0 ? "direction_north" : "direction_south", Count(offset.Y));
        string east = offset.X == 0 ? string.Empty : Text(offset.X > 0 ? "direction_east" : "direction_west", Count(offset.X));

        return north.Length > 0 && east.Length > 0 ? $"{north}, {east}" : north + east;
    }

    private static string Move(ScriptStep step)
    {
        string what = step.Amount > 0 ? $"{step.Amount} x {Thing(step)}" : Thing(step);

        if (step.ToBackpack)
            return Text("move_pack", what);

        return step.Destination == 0 ? Text("move_ground", what) : Text("move", what, NameOr(step.DestinationName));
    }

    private static string Button(ScriptStep step)
    {
        if (step.Button == 0)
            return Text("window_close");

        return step.Name.Length > 0
            ? Text("window_button", step.Name)
            : Text("window_number", step.Button.ToString(CultureInfo.InvariantCulture));
    }

    private static string Count(int tiles) => System.Math.Abs(tiles).ToString(CultureInfo.InvariantCulture);

    private static string Seconds(ScriptStep step) => step.Seconds.ToString("0.##", CultureInfo.CurrentCulture);

    private static string Text(string key, params string[] parts) =>
        parts.Length == 0 ? TazLang.Get("scriptsteps_do_" + key) : TazLang.Get("scriptsteps_do_" + key, parts);
}
