#nullable enable
namespace ClassicUO.LegionScripting.Steps;

/// <summary>What the recorder needs to know about the game while an action is recorded</summary>
public interface IStepWorld
{
    /// <summary>Where the player stands</summary>
    StepSpot Player { get; }

    /// <summary>Looks up an item or creature</summary>
    /// <param name="serial">Its serial</param>
    /// <returns>What is known about it, or null</returns>
    StepThing? Find(uint serial);

    /// <summary>Finds the words beside a button of an open window</summary>
    /// <param name="window">The kind of window</param>
    /// <param name="button">The button</param>
    /// <returns>The words, or an empty text</returns>
    string ButtonText(uint window, int button);

    /// <summary>Finds an entry of the open right-click menu</summary>
    /// <param name="serial">Whose menu it is</param>
    /// <param name="entry">The entry's number</param>
    /// <returns>The entry's words, or an empty text</returns>
    string MenuText(uint serial, int entry);
}

/// <summary>An item or creature as the recorder sees it</summary>
public sealed record StepThing
{
    /// <summary>What the player calls it</summary>
    public string Name { get; init; } = string.Empty;

    /// <summary>An item's picture; 0 for a creature</summary>
    public ushort Graphic { get; init; }

    /// <summary>An item's colour</summary>
    public ushort Hue { get; init; }

    /// <summary>Whether it is the player's own character</summary>
    public bool IsPlayer { get; init; }

    /// <summary>Whether it is the player's own backpack</summary>
    public bool IsBackpack { get; init; }

    /// <summary>Whether the player carries or wears it</summary>
    public bool IsCarried { get; init; }

    /// <summary>Whether it holds other items</summary>
    public bool IsContainer { get; init; }

    /// <summary>What an item lies in; 0 on the ground</summary>
    public uint Container { get; init; }

    /// <summary>Whether several of them lie in one pile</summary>
    public bool IsStackable { get; init; }

    /// <summary>Whether all of a pile is meant, rather than a part picked up from it</summary>
    public bool IsWhole { get; init; }
}
