#nullable enable
using System;
using ClassicUO.Configuration;
using ClassicUO.Game.Data;
using ClassicUO.Game.GameObjects;
using ClassicUO.Input;

namespace ClassicUO.Game.Managers
{
    /// <summary>Looting an item by clicking on it, in grid and original container windows alike</summary>
    public static class SingleClickLoot
    {
        // Spellbooks, runebooks and readable books share no tooltip line, only what tile data calls them
        private static readonly string[] _bookWords = ["book", "tome", "datacron"];

        // Tile data has these antiques as containers. A real barrel that can be opened says what it holds.
        private static readonly string[] _antiqueNames = ["barrel", "keg", "statue", "crystal ball"];

        /// <summary>Whether the player's options turn it on for a container</summary>
        /// <param name="world">The world the container is in</param>
        /// <param name="container">The container whose window is open</param>
        /// <returns>True when it is on. Never for the player's own bags and bank, nor what another mobile carries.</returns>
        public static bool IsOnFor(World world, Item? container) =>
            IsOnFor(ProfileManager.CurrentProfile, world, container);

        internal static bool IsOnFor(Profile? profile, World world, Item? container)
        {
            if (container == null || profile == null || world.Items.Get(container.RootContainer) is not { } root)
                return false;

            return root.IsCorpse ? profile.CorpseSingleClickLoot : profile.ContainerSingleClickLoot;
        }

        /// <summary>Sends a clicked item to the player's loot bag, unless it is of a kind the player left out</summary>
        /// <param name="world">The world the item is in</param>
        /// <param name="item">The item that was clicked</param>
        /// <returns>True when the click was used.</returns>
        public static bool TryLoot(World world, Item item)
        {
            if (!CanLoot(item))
                return false;

            // Holding the button down is not a click
            if (Time.Ticks - Mouse.LastLeftButtonClickTime > Mouse.MOUSE_DELAY_DOUBLE_CLICK)
                return false;

            SingleClickLootKinds included = ProfileManager.CurrentProfile.SingleClickLootKinds;

            // Only the tooltip tells a bag from a book, or that an item is unidentified. This also asks the server for it.
            if (
                !world.OPL.Contains(item.Serial)
                && (item.ItemData.IsContainer || !included.HasFlag(SingleClickLootKinds.Unidentified))
            )
            {
                return false;
            }

            SingleClickLootKinds kind = GetKind(world.OPL.GetClilocs(item.Serial), item.ItemData.Name, item.ItemData.IsContainer);

            if ((included & kind) != kind)
                return false;

            if (!QueueLoot(item))
                return false;

            // Otherwise a quick click on this or the next item counts as a double-click, which would use it
            Mouse.LastLeftButtonClickTime = 0;

            return true;
        }

        /// <summary>Whether a double-click loots an item instead of using it</summary>
        /// <param name="world">The world the item is in</param>
        /// <param name="item">The item that was double-clicked</param>
        /// <returns>True when it does. Never for what the player or another mobile carries.</returns>
        public static bool IsDoubleClickLoot(World world, Item item) =>
            CanLoot(item)
            && IsDoubleClickLoot(
                ProfileManager.CurrentProfile,
                world,
                item,
                item.ItemData.Name,
                item.ItemData.IsContainer,
                world.OPL.GetClilocs(item.Serial)
            );

        internal static bool IsDoubleClickLoot(
            Profile? profile,
            World world,
            Item item,
            string? tileName,
            bool flaggedAsContainer,
            int[] clilocs
        )
        {
            if (profile?.DoubleClickToLootInsideContainers != true || world.Items.Get(item.RootContainer) == null)
                return false;

            if (!flaggedAsContainer)
                return true;

            // Double-clicking opens bags and books. Some antiques only share their art, identified or not. Other containers that
            // don't say what they hold still open, such as sacks of holding.
            return GetKind(clilocs, tileName, true) switch
            {
                SingleClickLootKinds.Unidentified => true,
                SingleClickLootKinds.ClosedContainers => clilocs.Length > 0 && IsAntique(tileName),
                _ => false
            };
        }

        private static bool IsAntique(string? tileName) =>
            Array.Exists(_antiqueNames, name => name.Equals(tileName?.Trim(), StringComparison.OrdinalIgnoreCase));

        /// <summary>
        /// Whether an item can be picked up at all, as far as the client knows. The server doesn't say whether an item in
        /// a container is locked down, and going by its art would rule out clocks, rugs and other furniture.
        /// </summary>
        private static bool CanLoot(Item item) =>
            !item.IsDestroyed && item.IsLootable && !(item.OnGround && item.IsLocked);

        /// <summary>
        /// Moves an item to the player's loot bag as soon as the server allows, ahead of any automatic moves. The server
        /// refuses a move that comes too soon after another action, so sending it straight away would lose quick clicks.
        /// </summary>
        /// <param name="item">The item to loot</param>
        /// <returns>False when the player has nowhere to put it.</returns>
        public static bool QueueLoot(Item item)
        {
            uint serial = item.Serial;

            if (ObjectActionQueue.Instance.Any(queued => queued.Serial == serial))
                return true;

            if (ObjectActionQueueItem.QuickLoot(item) is not { } loot)
                return false;

            ObjectActionQueue.Instance.Enqueue(loot, ActionPriority.ManualMoveItem);

            return true;
        }

        /// <summary>
        /// Works out what kind of item this is, for the options. Tile data flags books and more as containers too, so
        /// what tells a real one is the line about its contents that the server puts in the tooltip.
        /// </summary>
        /// <param name="clilocs">The lines of the item's tooltip</param>
        /// <param name="tileName">The name tile data has for its graphic</param>
        /// <param name="flaggedAsContainer">Whether tile data has it as a container</param>
        /// <returns>Its kind, or <see cref="SingleClickLootKinds.None"/> for an ordinary item.</returns>
        internal static SingleClickLootKinds GetKind(int[] clilocs, string? tileName, bool flaggedAsContainer)
        {
            bool isQuiver = false;
            bool showsContents = false;

            foreach (int cliloc in clilocs)
            {
                switch ((ClilocValues)cliloc)
                {
                    case >= ClilocValues.AppraiseFirst and <= ClilocValues.AppraiseLast:
                        return SingleClickLootKinds.Unidentified;

                    case ClilocValues.QuiverArrows or ClilocValues.QuiverBolts:
                        isQuiver = true;
                        break;

                    case ClilocValues.ContentsCount or ClilocValues.ContentsWithWeightLimit or ClilocValues.Contents:
                        showsContents = true;
                        break;
                }
            }

            if (isQuiver)
                return SingleClickLootKinds.Quivers;

            if (showsContents)
                return SingleClickLootKinds.Bags;

            foreach (string word in _bookWords)
            {
                if (tileName?.Contains(word, StringComparison.OrdinalIgnoreCase) == true)
                    return SingleClickLootKinds.Books;
            }

            return flaggedAsContainer ? SingleClickLootKinds.ClosedContainers : SingleClickLootKinds.None;
        }
    }
}
