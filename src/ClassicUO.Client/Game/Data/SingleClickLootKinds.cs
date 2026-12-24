#nullable enable
using System;

namespace ClassicUO.Game.Data
{
    /// <summary>The less usual kinds of item that single-click looting can include or leave alone. Saved in the profile.</summary>
    [Flags]
    public enum SingleClickLootKinds
    {
        /// <summary>None of them, only ordinary items</summary>
        None = 0,

        /// <summary>Spellbooks, runebooks and other books</summary>
        Books = 1 << 0,

        /// <summary>Quivers, whatever they hold</summary>
        Quivers = 1 << 1,

        /// <summary>Items that still have to be identified</summary>
        Unidentified = 1 << 2,

        /// <summary>Containers that don't say what they hold, such as locked boxes, jars and game boards</summary>
        ClosedContainers = 1 << 3,

        /// <summary>Bags, and boxes that aren't locked</summary>
        Bags = 1 << 4
    }
}
