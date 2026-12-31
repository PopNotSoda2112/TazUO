#nullable enable
using System.Globalization;
using System.Text.RegularExpressions;

namespace ClassicUO.LegionScripting.Steps;

/// <summary>What an <see cref="ScriptStepKind.If"/> or <see cref="ScriptStepKind.Loop"/> looks at, and how that is written in Python</summary>
public static class StepConditions
{
    /// <summary>The Python functions the conditions call. They need the ones of <see cref="StepScriptWriter"/>.</summary>
    public const string HELPERS =
        """
        def unset():
            raise Halt(UNSET)

        def share(now, most):
            return now * 100.0 / max(most, 1)

        def amount(graphic, hue):
            settle()
            found = 0
            for place in (API.Backpack, API.Player.Serial):
                for item in API.FindTypeAll(graphic, place, hue=hue):
                    found += max(item.Amount, 1)
            return found

        def heard(words):
            if not API.InJournal(words):
                return False
            API.ClearJournal(words)
            return True

        """;

    private const int HALF = 50;
    private const int NEARLY_FULL = 90;
    private const int FEW = 10;
    private const int NEAR = 10;

    /// <summary>Whether a step has a condition</summary>
    /// <param name="step">The step</param>
    /// <returns>False for a loop that only counts, too</returns>
    public static bool IsOn(ScriptStep step) =>
        step.Kind == ScriptStepKind.If || (step.Kind == ScriptStepKind.Loop && step.Repeat != StepRepeat.Times);

    /// <summary>Whether a check has a maximum to take a percentage of</summary>
    /// <param name="check">The check</param>
    /// <returns>True when <see cref="ScriptStep.Percent"/> counts</returns>
    public static bool HasMaximum(StepCheck check) =>
        check is StepCheck.Health or StepCheck.Mana or StepCheck.Stamina or StepCheck.Weight;

    /// <summary>Whether a check compares a number, rather than being true or not</summary>
    /// <param name="check">The check</param>
    /// <returns>True when <see cref="ScriptStep.Below"/> counts instead of <see cref="ScriptStep.Not"/></returns>
    public static bool Compares(StepCheck check) => HasMaximum(check) || check == StepCheck.Carrying;

    /// <summary>Makes a step look at something else, with numbers that suit it</summary>
    /// <param name="step">The step to change</param>
    /// <param name="check">What to look at</param>
    public static void Choose(ScriptStep step, StepCheck check)
    {
        step.Check = check;
        step.Not = false;
        step.Percent = true;
        step.Below = check != StepCheck.Weight;
        step.Level = check switch
        {
            StepCheck.Weight => NEARLY_FULL,
            StepCheck.Carrying => FEW,
            StepCheck.EnemyNear => NEAR,
            _ => HALF
        };
    }

    /// <summary>Writes a step's condition</summary>
    /// <param name="step">The step</param>
    /// <returns>A Python expression</returns>
    public static string Write(ScriptStep step)
    {
        // Never being met, it could keep a loop going for good
        if (IsUnset(step))
            return "unset()";

        string value = step.Check switch
        {
            StepCheck.Health => Level(step, "Hits", "HitsMax"),
            StepCheck.Mana => Level(step, "Mana", "ManaMax"),
            StepCheck.Stamina => Level(step, "Stamina", "StaminaMax"),
            StepCheck.Weight => Level(step, "Weight", "WeightMax"),
            StepCheck.Carrying => $"amount({step.Graphic}, {(step.SameColour ? step.Hue : ushort.MaxValue)})",
            StepCheck.EnemyNear => $"enemy({step.Level.ToString(CultureInfo.InvariantCulture)}) is not None",
            // A pattern, since plain words would have to match in capitals too
            StepCheck.Journal => $"heard({StepScriptWriter.Quote("$(?i)" + Regex.Escape(step.Text.Trim()))})",
            StepCheck.Effect => $"API.BuffExists({StepScriptWriter.Quote(step.Text.Trim())})",
            StepCheck.Poisoned => "API.Player.IsPoisoned",
            StepCheck.Hidden => "API.Player.IsHidden",
            StepCheck.Riding => "API.Player.IsMounted",
            _ => "False"
        };

        if (Compares(step.Check))
            return $"{value} {(step.Below ? "<" : ">=")} {step.Level.ToString(CultureInfo.InvariantCulture)}";

        return step.Not ? $"not ({value})" : value;
    }

    private static bool IsUnset(ScriptStep step) => step.Check switch
    {
        StepCheck.Journal or StepCheck.Effect => string.IsNullOrWhiteSpace(step.Text),
        StepCheck.Carrying => step.Graphic == 0,
        _ => false
    };

    private static string Level(ScriptStep step, string now, string most) =>
        step.Percent ? $"share(API.Player.{now}, API.Player.{most})" : $"API.Player.{now}";
}
