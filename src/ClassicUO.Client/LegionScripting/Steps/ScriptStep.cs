#nullable enable
using System.Collections.Generic;

namespace ClassicUO.LegionScripting.Steps;

/// <summary>One step of a recorded script. Which properties count depends on <see cref="Kind"/>.</summary>
public sealed class ScriptStep
{
    /// <summary>What the step does</summary>
    public ScriptStepKind Kind { get; set; }

    /// <summary>How it finds its item, creature or spot</summary>
    public StepAim Aim { get; set; }

    /// <summary>The recorded item or creature</summary>
    public uint Serial { get; set; }

    /// <summary>The recorded item's picture; 0 for a creature or bare ground</summary>
    public ushort Graphic { get; set; }

    /// <summary>The recorded item's colour</summary>
    public ushort Hue { get; set; }

    /// <summary>Whether <see cref="StepAim.AnyOfKind"/> only takes items of the same colour</summary>
    public bool SameColour { get; set; } = true;

    /// <summary>What the player calls it: an item, creature, spell, skill, menu entry or button</summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>What is said, looked for by <see cref="Check"/>, or the ability or virtue used</summary>
    public string Text { get; set; } = string.Empty;

    /// <summary>For <see cref="ScriptStepKind.Say"/>, how it is said: one of <see cref="StepScriptWriter.Voices"/></summary>
    public string Voice { get; set; } = string.Empty;

    /// <summary>Length of a wait, or the longest time to wait for a cursor or window</summary>
    public double Seconds { get; set; }

    /// <summary>The button of a window, or the place of a menu entry</summary>
    public int Button { get; set; }

    /// <summary>The kind of window a button belongs to</summary>
    public uint Window { get; set; }

    /// <summary>The boxes ticked in the window</summary>
    public List<uint> Switches { get; set; } = [];

    /// <summary>The text typed in the window</summary>
    public List<StepEntry> Entries { get; set; } = [];

    /// <summary>Where an item is moved to: a container or creature, or 0 for the ground</summary>
    public uint Destination { get; set; }

    /// <summary>What the player calls <see cref="Destination"/></summary>
    public string DestinationName { get; set; } = string.Empty;

    /// <summary>Whether the item goes to the backpack of whoever runs the script</summary>
    public bool ToBackpack { get; set; }

    /// <summary>How many to move; 0 for all of them</summary>
    public int Amount { get; set; }

    /// <summary>The recorded spot</summary>
    public StepSpot Spot { get; set; }

    /// <summary>The recorded spot, counted from where the player stood</summary>
    public StepSpot Offset { get; set; }

    /// <summary>The spots a walk passes through, ending where it stops</summary>
    public List<StepSpot> Path { get; set; } = [];

    /// <summary>How many tiles were walked</summary>
    public int Tiles { get; set; }

    /// <summary>Whether the walk ends on something that takes the player elsewhere, such as a teleporter</summary>
    public bool EndsElsewhere { get; set; }

    /// <summary>For <see cref="ScriptStepKind.Loop"/>, what ends it</summary>
    public StepRepeat Repeat { get; set; }

    /// <summary>For <see cref="StepRepeat.Times"/>, how often the steps run</summary>
    public int Times { get; set; }

    /// <summary>For steps with a condition, what it looks at</summary>
    public StepCheck Check { get; set; }

    /// <summary>What <see cref="Check"/> is compared with, or the distance in tiles for <see cref="StepCheck.EnemyNear"/></summary>
    public int Level { get; set; }

    /// <summary>Whether the condition is met below <see cref="Level"/>, rather than from it upwards</summary>
    public bool Below { get; set; }

    /// <summary>Whether <see cref="Level"/> is a percentage of the player's maximum</summary>
    public bool Percent { get; set; }

    /// <summary>Whether the condition is met when <see cref="Check"/> isn't so; for checks without a number</summary>
    public bool Not { get; set; }
}

/// <summary>A spot in the world, or the distance to one</summary>
/// <param name="X">East</param>
/// <param name="Y">South</param>
/// <param name="Z">Height</param>
public readonly record struct StepSpot(int X, int Y, int Z);

/// <summary>Text typed in a window</summary>
/// <param name="Id">The window's number for the field</param>
/// <param name="Text">What was typed</param>
public readonly record struct StepEntry(int Id, string Text);
