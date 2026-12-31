#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;

namespace ClassicUO.LegionScripting.Steps;

/// <summary>Writes steps as a Python script that runs without this client's step editor</summary>
public static class StepScriptWriter
{
    private const int FIRST_PRINTABLE = 32;
    private const int LAST_PRINTABLE = 126;

    private const string HELPERS =
        """
        class Halt(Exception):
            pass

        def settle():
            for tick in range(200):
                if not API.IsProcessingUseItemQueue():
                    return
                API.Pause(0.05)

        def carried(graphic, hue, name):
            item = API.FindType(graphic, API.Backpack, hue=hue) or API.FindType(graphic, API.Player.Serial, hue=hue)
            if not item:
                raise Halt(NONE_LEFT.replace("{0}", name))
            return item.Serial

        def seen(serial, name):
            if serial != API.Player.Serial and not API.FindItem(serial) and not API.FindMobile(serial):
                raise Halt(NOT_FOUND.replace("{0}", name))
            return serial

        def enemy():
            return API.NearestMobile([API.Notoriety.Gray, API.Notoriety.Criminal, API.Notoriety.Enemy, API.Notoriety.Murderer], 10)

        def away(x, y):
            return max(abs(API.Player.X - x), abs(API.Player.Y - y))

        def walk(spots, elsewhere):
            for x, y, z in spots[:-1]:
                if away(x, y) > 1:
                    API.Pathfind(x, y, z, 1, True, 15)
            x, y, z = spots[-1]
            before = (API.Player.X, API.Player.Y)
            if away(x, y) > 0:
                API.Pathfind(x, y, z, 0, True, 15)
            if elsewhere:
                API.Pause(1)
                if before != (x, y) and before == (API.Player.X, API.Player.Y):
                    raise Halt(NO_WAY)
            elif away(x, y) > 1:
                raise Halt(NO_WAY)

        def choose(respond, seconds):
            end = int(seconds * 10)
            while not respond() and end > 0:
                API.Pause(0.1)
                end -= 1

        """;

    /// <summary>The ways a <see cref="ScriptStepKind.Say"/> step can speak, by the script command that does it</summary>
    public static IReadOnlyDictionary<string, string> Voices { get; } = new Dictionary<string, string>
    {
        ["say"] = "Msg",
        ["whispermsg"] = "WhisperMsg",
        ["yellmsg"] = "YellMsg",
        ["emotemsg"] = "EmoteMsg",
        ["partymsg"] = "PartyMsg",
        ["guildmsg"] = "GuildMsg",
        ["allymsg"] = "AllyMsg"
    };

    /// <summary>Writes the script</summary>
    /// <param name="script">The steps</param>
    /// <param name="words">What the script tells the player, and how it names its steps</param>
    /// <returns>Python code, with \n between lines</returns>
    public static string Write(ScriptSteps script, StepScriptWords words)
    {
        var code = new StringBuilder();
        code.Append("import API\n\n");
        code.Append($"NONE_LEFT = {Quote(words.NoneLeft)}\nNOT_FOUND = {Quote(words.NotFound)}\n");
        code.Append($"NO_WAY = {Quote(words.NoWay)}\n\n");
        code.Append(HELPERS.ReplaceLineEndings("\n"));
        code.Append("\ndef run_steps():\n");

        for (int i = 0; i < script.Steps.Count; i++)
        {
            code.Append($"    # {i + 1}. {OneLine(words.Describe(script.Steps[i]))}\n");

            foreach (string line in Lines(script.Steps[i]))
                code.Append("    ").Append(line).Append('\n');
        }

        code.Append("    return\n\ntry:\n");
        code.Append(script.Rounds > 0 ? $"    for turn in range({script.Rounds}):\n" : "    while not API.StopRequested:\n");
        code.Append($"        if API.Player.IsDead:\n            raise Halt({Quote(words.Dead)})\n");
        code.Append("        run_steps()\n        settle()\n        API.Pause(0.25)\n");
        code.Append("except Halt as reason:\n    API.SysMsg(str(reason), 32)\n");

        return code.ToString();
    }

    private static IEnumerable<string> Lines(ScriptStep step) => step.Kind switch
    {
        ScriptStepKind.Wait => [$"API.Pause({Number(step.Seconds)})"],
        ScriptStepKind.Use => ["settle()", $"API.UseObject({Thing(step)}, False)", "settle()"],
        ScriptStepKind.Target => Target(step),
        ScriptStepKind.TargetSpot => TargetSpot(step),
        ScriptStepKind.Cast => [$"API.CastSpell({Quote(step.Name)})"],
        ScriptStepKind.Skill => [$"API.UseSkill({Quote(step.Name)})"],
        ScriptStepKind.Say => [$"API.{Voices.GetValueOrDefault(step.Voice, "Msg")}({Quote(step.Text)})"],
        ScriptStepKind.Move => Move(step),
        ScriptStepKind.Equip => ["settle()", $"API.EquipItem({Thing(step)})", "settle()"],
        ScriptStepKind.WindowButton => WindowButton(step),
        ScriptStepKind.MenuChoice => MenuChoice(step),
        ScriptStepKind.ListChoice =>
            [$"choose(lambda: API.MenuResponseCurrent({step.Button}, {step.Graphic}, {step.Hue}), {Number(step.Seconds)})"],
        ScriptStepKind.GrayListChoice => [$"choose(lambda: API.GrayMenuResponseCurrent({step.Button}), {Number(step.Seconds)})"],
        ScriptStepKind.Attack => Attack(step),
        ScriptStepKind.BandageSelf => ["settle()", "API.BandageSelf()"],
        ScriptStepKind.Ability => [$"API.ToggleAbility({Quote(step.Text)})"],
        ScriptStepKind.Virtue => [$"API.Virtue({Quote(step.Text)})"],
        ScriptStepKind.Mount => ["settle()", $"API.Mount({Thing(step)}, False)", "settle()"],
        ScriptStepKind.Dismount => ["settle()", "API.Dismount(False)", "settle()"],
        ScriptStepKind.Walk when step.Path.Count > 0 =>
            [$"walk([{string.Join(", ", step.Path.Select(spot => $"({spot.X}, {spot.Y}, {spot.Z})"))}], {(step.EndsElsewhere ? "True" : "False")})"],
        _ => ["pass"]
    };

    private static string Thing(ScriptStep step) => step.Aim switch
    {
        StepAim.AnyOfKind => $"carried({step.Graphic}, {(step.SameColour ? step.Hue : ushort.MaxValue)}, {Quote(step.Name)})",
        StepAim.Self => "API.Player.Serial",
        StepAim.LastTarget => "API.LastTargetSerial",
        _ => $"seen({step.Serial}, {Quote(step.Name)})"
    };

    private static IEnumerable<string> Target(ScriptStep step)
    {
        yield return "settle()";
        yield return $"if API.WaitForTarget(\"any\", {Number(step.Seconds)}):";

        switch (step.Aim)
        {
            case StepAim.LetMeChoose:
                yield return "    while API.HasTarget():";
                yield return "        API.Pause(0.1)";

                break;

            case StepAim.NearestEnemy:
                yield return "    found = enemy()";
                yield return "    if found:";
                yield return "        API.Target(found.Serial)";
                yield return "    else:";
                yield return "        API.CancelTarget()";

                break;

            default:
                yield return $"    API.Target({Thing(step)})";

                break;
        }
    }

    private static IEnumerable<string> TargetSpot(ScriptStep step)
    {
        yield return "settle()";
        yield return $"if API.WaitForTarget(\"any\", {Number(step.Seconds)}):";

        if (step.Aim == StepAim.LetMeChoose)
        {
            yield return "    while API.HasTarget():";
            yield return "        API.Pause(0.1)";
        }
        else if (step.Aim != StepAim.SameDirection)
            yield return $"    API.Target({step.Spot.X}, {step.Spot.Y}, {step.Spot.Z}{(step.Graphic > 0 ? $", {step.Graphic}" : string.Empty)})";
        else if (step.Graphic == 0)
            yield return $"    API.TargetLandRel({step.Offset.X}, {step.Offset.Y})";
        else
        {
            // Leaves the cursor up when nothing stands there
            yield return $"    API.TargetTileRel({step.Offset.X}, {step.Offset.Y})";
            yield return "    if API.HasTarget():";
            yield return $"        API.TargetLandRel({step.Offset.X}, {step.Offset.Y})";
        }
    }

    private static IEnumerable<string> Move(ScriptStep step)
    {
        yield return "settle()";

        if (step.ToBackpack)
            yield return $"API.QueueMoveItem({Thing(step)}, API.Backpack, {step.Amount})";
        else if (step.Destination != 0)
            yield return $"API.QueueMoveItem({Thing(step)}, seen({step.Destination}, {Quote(step.DestinationName)}), {step.Amount})";
        else
            yield return $"API.QueueMoveItemOffset({Thing(step)}, {step.Amount}, {step.Offset.X}, {step.Offset.Y}, OSI=True)";

        yield return "settle()";
    }

    private static IEnumerable<string> WindowButton(ScriptStep step)
    {
        // The command takes signed numbers and sends the same 32 bits
        string switches = string.Join(", ", step.Switches.Select(id => unchecked((int)id)));
        string entries = string.Join(", ", step.Entries.Select(entry => $"[{entry.Id}, {Quote(entry.Text)}]"));

        yield return $"if API.WaitForGump({step.Window}, {Number(step.Seconds)}):";
        yield return $"    API.ReplyGump({step.Button}, {step.Window}, [{switches}], [{entries}])";
    }

    private static IEnumerable<string> MenuChoice(ScriptStep step)
    {
        yield return "settle()";
        yield return step.Text.Length > 0
            ? $"API.ContextMenu({Thing(step)}, {Quote(step.Text)}, 5.0)"
            : $"API.ContextMenu({Thing(step)}, {step.Button})";
    }

    private static IEnumerable<string> Attack(ScriptStep step) => step.Aim == StepAim.NearestEnemy
        ? ["found = enemy()", "if found:", "    API.Attack(found.Serial)"]
        : [$"API.Attack({Thing(step)})"];

    private static string Number(double value) => value.ToString("0.0##", CultureInfo.InvariantCulture);

    private static string OneLine(string text) => string.Concat(text.Select(letter => char.IsControl(letter) || letter is '\u2028' or '\u2029' ? ' ' : letter));

    private static string Quote(string text)
    {
        var quoted = new StringBuilder("\"");

        foreach (char letter in text)
        {
            if (letter is '"' or '\\')
                quoted.Append('\\').Append(letter);
            else if (letter is < (char)FIRST_PRINTABLE or > (char)LAST_PRINTABLE)
                quoted.Append($"\\u{(int)letter:x4}");
            else
                quoted.Append(letter);
        }

        return quoted.Append('"').ToString();
    }
}

/// <summary>The words <see cref="StepScriptWriter"/> puts in a script</summary>
/// <param name="Describe">Names a step</param>
/// <param name="NoneLeft">Said when an item has run out; {0} is its name</param>
/// <param name="NotFound">Said when an item or creature is gone; {0} is its name</param>
/// <param name="NoWay">Said when a spot can't be reached</param>
/// <param name="Dead">Said when the player has died</param>
public sealed record StepScriptWords(Func<ScriptStep, string> Describe, string NoneLeft, string NotFound, string NoWay, string Dead);
