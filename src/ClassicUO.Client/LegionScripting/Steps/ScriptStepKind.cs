#nullable enable
namespace ClassicUO.LegionScripting.Steps;

/// <summary>What a step of a recorded script does. Saved by name, so renaming a value breaks saved scripts.</summary>
public enum ScriptStepKind
{
    Wait,
    Use,
    Target,
    TargetSpot,
    Cast,
    Skill,
    Say,
    Move,
    Equip,
    WindowButton,
    MenuChoice,
    ListChoice,
    GrayListChoice,
    Attack,
    BandageSelf,
    Ability,
    Virtue,
    Mount,
    Dismount,
    Walk,

    /// <summary>The steps up to its <see cref="Otherwise"/> or <see cref="EndIf"/> only run when a condition is met</summary>
    If,

    /// <summary>The steps below it, up to <see cref="EndIf"/>, run when the condition isn't met</summary>
    Otherwise,

    /// <summary>Ends an <see cref="If"/></summary>
    EndIf,

    /// <summary>Ends the script</summary>
    Stop,

    /// <summary>The steps up to its <see cref="EndLoop"/> run again and again</summary>
    Loop,

    /// <summary>Ends a <see cref="Loop"/></summary>
    EndLoop,

    /// <summary>Goes on below the innermost <see cref="Loop"/>. Does nothing outside of one.</summary>
    LeaveLoop
}

/// <summary>How a step finds the thing it acts on. Saved by name, like <see cref="ScriptStepKind"/>.</summary>
public enum StepAim
{
    /// <summary>Exactly the recorded item, creature or spot</summary>
    ThisOne,

    /// <summary>The first item of the same kind that the player carries or has worn</summary>
    AnyOfKind,

    /// <summary>The player's own character</summary>
    Self,

    /// <summary>Whatever was targeted last</summary>
    LastTarget,

    /// <summary>The closest attackable creature</summary>
    NearestEnemy,

    /// <summary>The script waits until the player has clicked a target</summary>
    LetMeChoose,

    /// <summary>The spot at the recorded distance from where the player stands</summary>
    SameDirection
}
