#nullable enable
namespace ClassicUO.LegionScripting.Steps;

/// <summary>What an <see cref="ScriptStepKind.If"/> step looks at. Saved by name, like <see cref="ScriptStepKind"/>.</summary>
public enum StepCheck
{
    /// <summary>The player's hit points</summary>
    Health,

    /// <summary>The player's mana</summary>
    Mana,

    /// <summary>The player's stamina</summary>
    Stamina,

    /// <summary>How much the player carries</summary>
    Weight,

    /// <summary>How many of one kind of item the player carries or has worn</summary>
    Carrying,

    /// <summary>Whether something attackable is near</summary>
    EnemyNear,

    /// <summary>Whether the journal has shown some words since the script last looked for them</summary>
    Journal,

    /// <summary>Whether a buff or debuff is on the player</summary>
    Effect,

    /// <summary>Whether the player is poisoned</summary>
    Poisoned,

    /// <summary>Whether the player is hidden</summary>
    Hidden,

    /// <summary>Whether the player is riding</summary>
    Riding
}
