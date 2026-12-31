#nullable enable
using System.Collections.Generic;
using System.Linq;

namespace ClassicUO.LegionScripting.Steps;

/// <summary>
/// Finds which steps belong together: an <see cref="ScriptStepKind.If"/> or <see cref="ScriptStepKind.Loop"/>, its end,
/// and its <see cref="ScriptStepKind.Otherwise"/>. All but <see cref="Repair"/> expect repaired steps.
/// </summary>
public static class StepBlocks
{
    /// <summary>Whether steps can stand inside a step</summary>
    /// <param name="step">The step</param>
    /// <returns>True for a step that needs an end</returns>
    public static bool Opens(ScriptStep step) => step.Kind is ScriptStepKind.If or ScriptStepKind.Loop;

    /// <summary>Whether a step only marks a place inside or at the end of another</summary>
    /// <param name="step">The step</param>
    /// <returns>True for a step that can't stand alone</returns>
    public static bool IsMarker(ScriptStep step) => step.Kind == ScriptStepKind.Otherwise || Closes(step);

    /// <summary>Leaves out markers that belong to nothing, and adds the ends that are missing</summary>
    /// <param name="steps">The steps</param>
    /// <returns>A new list with the same steps</returns>
    public static List<ScriptStep> Repair(IEnumerable<ScriptStep> steps)
    {
        var repaired = new List<ScriptStep>();
        var open = new Stack<(ScriptStepKind Kind, bool HasOtherwise)>();

        foreach (ScriptStep step in steps)
        {
            if (Opens(step))
                open.Push((step.Kind, false));
            else if (IsMarker(step))
            {
                bool isOtherwise = step.Kind == ScriptStepKind.Otherwise;

                if (isOtherwise ? !open.Contains((ScriptStepKind.If, false)) : !open.Any(block => EndOf(block.Kind) == step.Kind))
                    continue;

                // What is still open inside ends first
                while (isOtherwise ? open.Peek() != (ScriptStepKind.If, false) : EndOf(open.Peek().Kind) != step.Kind)
                    repaired.Add(new ScriptStep { Kind = EndOf(open.Pop().Kind) });

                open.Pop();

                if (isOtherwise)
                    open.Push((ScriptStepKind.If, true));
            }

            repaired.Add(step);
        }

        foreach ((ScriptStepKind kind, _) in open)
            repaired.Add(new ScriptStep { Kind = EndOf(kind) });

        return repaired;
    }

    /// <summary>How far in a step stands, given the one before it</summary>
    /// <param name="before">The step before it, or null for the first</param>
    /// <param name="depth">How far in that one stands</param>
    /// <param name="step">The step</param>
    /// <returns>How many steps it is inside of; markers stand level with the step they belong to</returns>
    public static int Depth(ScriptStep? before, int depth, ScriptStep step)
    {
        if (before != null && (Opens(before) || before.Kind == ScriptStepKind.Otherwise))
            depth++;

        return IsMarker(step) ? depth - 1 : depth;
    }

    /// <summary>The step a marker belongs to</summary>
    /// <param name="steps">The steps</param>
    /// <param name="index">The place of the marker, or of the step itself</param>
    /// <returns>Its place</returns>
    public static int Start(IReadOnlyList<ScriptStep> steps, int index) => Opens(steps[index]) ? index : Around(steps, index);

    /// <summary>The last step of an "if" or loop; of any other step, the step itself</summary>
    /// <param name="steps">The steps</param>
    /// <param name="index">The place of the step</param>
    /// <returns>The place of the last step</returns>
    public static int End(IReadOnlyList<ScriptStep> steps, int index) =>
        Opens(steps[index]) ? Marker(steps, index, EndOf(steps[index].Kind)) : index;

    /// <summary>The "otherwise" of an "if"</summary>
    /// <param name="steps">The steps</param>
    /// <param name="start">The place of the "if"</param>
    /// <returns>Its place, or -1</returns>
    public static int Otherwise(IReadOnlyList<ScriptStep> steps, int start) => Marker(steps, start, ScriptStepKind.Otherwise);

    /// <summary>Whether a place is inside a loop, however deep</summary>
    /// <param name="steps">The steps</param>
    /// <param name="index">The place, which may be right after the last step</param>
    /// <returns>True when a step there would run in a loop</returns>
    public static bool IsInLoop(IReadOnlyList<ScriptStep> steps, int index)
    {
        for (index = Around(steps, index); index >= 0; index = Around(steps, index))
        {
            if (steps[index].Kind == ScriptStepKind.Loop)
                return true;
        }

        return false;
    }

    /// <summary>
    /// Where a step goes when it is moved one place. A marker stays with the step it belongs to, and passes others whole.
    /// </summary>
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

        if (Opens(steps[next]) || steps[next].Kind == ScriptStepKind.Otherwise)
            return index;

        return Closes(steps[next]) ? Start(steps, next) : next;
    }

    private static bool Closes(ScriptStep step) => step.Kind is ScriptStepKind.EndIf or ScriptStepKind.EndLoop;

    private static ScriptStepKind EndOf(ScriptStepKind kind) =>
        kind == ScriptStepKind.Loop ? ScriptStepKind.EndLoop : ScriptStepKind.EndIf;

    // The step that a place is directly inside of, or -1
    private static int Around(IReadOnlyList<ScriptStep> steps, int index)
    {
        int inside = 0;

        for (int i = index - 1; i >= 0; i--)
        {
            if (Closes(steps[i]))
                inside++;
            else if (Opens(steps[i]) && inside-- == 0)
                return i;
        }

        return -1;
    }

    private static int Marker(IReadOnlyList<ScriptStep> steps, int start, ScriptStepKind kind)
    {
        int inside = 0;

        for (int i = start + 1; i < steps.Count; i++)
        {
            if (inside == 0 && steps[i].Kind == kind)
                return i;

            if (Opens(steps[i]))
                inside++;
            else if (Closes(steps[i]) && inside-- == 0)
                break;
        }

        return -1;
    }
}
