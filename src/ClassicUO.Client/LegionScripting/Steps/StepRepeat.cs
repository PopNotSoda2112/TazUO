#nullable enable
namespace ClassicUO.LegionScripting.Steps;

/// <summary>What ends a <see cref="ScriptStepKind.Loop"/>. Saved by name, like <see cref="ScriptStepKind"/>.</summary>
public enum StepRepeat
{
    /// <summary>The steps have run a number of times</summary>
    Times,

    /// <summary>The condition is no longer met. Looked at before the steps, which may not run at all.</summary>
    While,

    /// <summary>The condition is met. Looked at after the steps, which run at least once.</summary>
    Until
}
