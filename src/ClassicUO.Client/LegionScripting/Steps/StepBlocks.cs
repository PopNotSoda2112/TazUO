#nullable enable
using System.Collections.Generic;

namespace ClassicUO.LegionScripting.Steps;

/// <summary>
/// Finds which <see cref="ScriptStepKind.If"/>, <see cref="ScriptStepKind.Otherwise"/> and
/// <see cref="ScriptStepKind.EndIf"/> steps belong together. All but <see cref="Repair"/> expect repaired steps.
/// </summary>
public static class StepBlocks
{
    /// <summary>Whether a step only marks a place inside or at the end of an "if"</summary>
    /// <param name="step">The step</param>
    /// <returns>True for a step that can't stand without its "if"</returns>
    public static bool IsMarker(ScriptStep step) => step.Kind is ScriptStepKind.Otherwise or ScriptStepKind.EndIf;

    /// <summary>Leaves out markers without an "if", and ends each "if" that doesn't end</summary>
    /// <param name="steps">The steps</param>
    /// <returns>A new list with the same steps</returns>
    public static List<ScriptStep> Repair(IEnumerable<ScriptStep> steps)
    {
        var repaired = new List<ScriptStep>();

        // For each open "if", whether it has its "otherwise"
        var open = new Stack<bool>();

        foreach (ScriptStep step in steps)
        {
            switch (step.Kind)
            {
                case ScriptStepKind.If:
                    open.Push(false);

                    break;

                case ScriptStepKind.Otherwise:
                    if (!open.TryPop(out bool hasOne))
                        continue;

                    open.Push(true);

                    if (hasOne)
                        continue;

                    break;

                case ScriptStepKind.EndIf when !open.TryPop(out _):
                    continue;
            }

            repaired.Add(step);
        }

        for (int i = 0; i < open.Count; i++)
            repaired.Add(new ScriptStep { Kind = ScriptStepKind.EndIf });

        return repaired;
    }

    /// <summary>How far in a step stands, given the one before it</summary>
    /// <param name="before">The step before it, or null for the first</param>
    /// <param name="depth">How far in that one stands</param>
    /// <param name="step">The step</param>
    /// <returns>How many "if" steps it is inside of; markers stand level with their "if"</returns>
    public static int Depth(ScriptStep? before, int depth, ScriptStep step)
    {
        if (before?.Kind is ScriptStepKind.If or ScriptStepKind.Otherwise)
            depth++;

        return IsMarker(step) ? depth - 1 : depth;
    }

    /// <summary>The "if" a marker belongs to</summary>
    /// <param name="steps">The steps</param>
    /// <param name="index">The place of the marker, or of the "if" itself</param>
    /// <returns>Its place</returns>
    public static int Start(IReadOnlyList<ScriptStep> steps, int index)
    {
        int inside = 0;

        for (int i = index; i > 0; i--)
        {
            if (steps[i].Kind == ScriptStepKind.EndIf && i != index)
                inside++;
            else if (steps[i].Kind == ScriptStepKind.If && inside-- == 0)
                return i;
        }

        return 0;
    }

    /// <summary>The last step of an "if"; of any other step, the step itself</summary>
    /// <param name="steps">The steps</param>
    /// <param name="index">The place of the step</param>
    /// <returns>The place of the last step</returns>
    public static int End(IReadOnlyList<ScriptStep> steps, int index) =>
        steps[index].Kind == ScriptStepKind.If ? Marker(steps, index, ScriptStepKind.EndIf) : index;

    /// <summary>The "otherwise" of an "if"</summary>
    /// <param name="steps">The steps</param>
    /// <param name="start">The place of the "if"</param>
    /// <returns>Its place, or -1</returns>
    public static int Otherwise(IReadOnlyList<ScriptStep> steps, int start) => Marker(steps, start, ScriptStepKind.Otherwise);

    /// <summary>Where a step goes when it is moved one place. A marker stays within its "if", and passes others whole.</summary>
    /// <param name="steps">The steps</param>
    /// <param name="index">The place of the step</param>
    /// <param name="down">Which way</param>
    /// <returns>Its new place, the same as <paramref name="index"/> when it can't go further</returns>
    public static int Target(IReadOnlyList<ScriptStep> steps, int index, bool down)
    {
        int next = down ? End(steps, index) + 1 : index - 1;

        if (next < 0 || next >= steps.Count)
            return index;

        if (!IsMarker(steps[index]))
            return down ? index + 1 : next;

        if (down)
            return IsMarker(steps[next]) ? index : End(steps, next);

        return steps[next].Kind switch
        {
            ScriptStepKind.If or ScriptStepKind.Otherwise => index,
            ScriptStepKind.EndIf => Start(steps, next),
            _ => next
        };
    }

    private static int Marker(IReadOnlyList<ScriptStep> steps, int start, ScriptStepKind kind)
    {
        int inside = 0;

        for (int i = start + 1; i < steps.Count; i++)
        {
            if (inside == 0 && steps[i].Kind == kind)
                return i;

            if (steps[i].Kind == ScriptStepKind.If)
                inside++;
            else if (steps[i].Kind == ScriptStepKind.EndIf && inside-- == 0)
                break;
        }

        return -1;
    }
}
