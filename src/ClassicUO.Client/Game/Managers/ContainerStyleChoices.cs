#nullable enable
using ClassicUO.Configuration;
using ClassicUO.Game.Data;
using ClassicUO.Game.GameObjects;
using ClassicUO.Game.UI.Gumps;

namespace ClassicUO.Game.Managers
{
    /// <summary>Decides whether a container opens as a grid or in its original window, and remembers the player's choice</summary>
    /// <remarks>
    /// The backpack and the bank have an option each, which their windows' own switches also set. Any other container
    /// remembers the view it was last switched to, in <see cref="GridContainerSaveData"/>. Corpses only have an option.
    /// </remarks>
    public static class ContainerStyleChoices
    {
        /// <summary>What a container is, as far as the choice of window goes</summary>
        internal enum Kind
        {
            Backpack,
            Bank,
            Corpse,
            Other
        }

        /// <summary>Whether the container opens as a grid. Call it when one opens: it also marks the choice as in use.</summary>
        /// <param name="world">The world the container is in</param>
        /// <param name="container">The container being opened</param>
        /// <returns>True for a grid, false for the original window.</returns>
        public static bool OpensAsGrid(World world, Item container)
        {
            Profile profile = ProfileManager.CurrentProfile;
            Kind kind = GetKind(world, container);
            GridContainerEntry? entry = GridContainerSaveData.Instance.Touch(container.Serial);

            // The backpack and bank used to remember their view like any other container
            if (kind is Kind.Backpack or Kind.Bank && entry?.UseOriginalContainer is { } original)
            {
                if (GetOption(profile, kind) == ContainerStyleOverride.SameAsOthers)
                    SetOption(profile, kind, !original);

                entry.UseOriginalContainer = null;
            }

            return OpensAsGrid(profile, kind, entry?.UseOriginalContainer);
        }

        /// <summary>Remembers the view the player switched a container to. Corpses are not remembered.</summary>
        /// <param name="world">The world the container is in</param>
        /// <param name="container">The container that was switched</param>
        /// <param name="grid">True for the grid, false for the original window</param>
        /// <param name="entry">The entry an open grid container already holds, if any</param>
        public static void Remember(World world, Item container, bool grid, GridContainerEntry? entry = null)
        {
            Kind kind = GetKind(world, container);

            if (kind is Kind.Backpack or Kind.Bank)
                SetOption(ProfileManager.CurrentProfile, kind, grid);
            else if (kind == Kind.Other)
                GridContainerSaveData.Instance.SetOriginalView(container.Serial, !grid, entry);
        }

        /// <summary>The rules, apart from the world</summary>
        /// <param name="profile">The player's options</param>
        /// <param name="kind">What is being opened</param>
        /// <param name="savedOriginal">Whether this container was last switched to its original window, or null</param>
        /// <returns>True for a grid, false for the original window.</returns>
        internal static bool OpensAsGrid(Profile profile, Kind kind, bool? savedOriginal)
        {
            bool others = profile.ContainerStyle == ContainerStyle.Grid && !profile.GridContainersDefaultToOldStyleView;

            if (kind == Kind.Corpse)
            {
                return profile.CorpseContainerStyle switch
                {
                    CorpseContainerStyle.Grid => true,
                    CorpseContainerStyle.Original => false,
                    _ => others
                };
            }

            if (kind == Kind.Other)
                return savedOriginal.HasValue ? !savedOriginal.Value : others;

            return GetOption(profile, kind) switch
            {
                ContainerStyleOverride.Grid => true,
                ContainerStyleOverride.Original => false,
                _ => others
            };
        }

        private static Kind GetKind(World world, Item container)
        {
            if (container.IsCorpse || container.Graphic == 0x0009)
                return Kind.Corpse;

            if (container == world.Player?.Backpack)
                return Kind.Backpack;

            return container == world.Player?.FindItemByLayer(Layer.Bank) ? Kind.Bank : Kind.Other;
        }

        private static ContainerStyleOverride GetOption(Profile profile, Kind kind) =>
            kind == Kind.Backpack ? profile.BackpackContainerStyle : profile.BankContainerStyle;

        private static void SetOption(Profile profile, Kind kind, bool grid)
        {
            ContainerStyleOverride style = grid ? ContainerStyleOverride.Grid : ContainerStyleOverride.Original;

            if (kind == Kind.Backpack)
                profile.BackpackContainerStyle = style;
            else
                profile.BankContainerStyle = style;
        }
    }
}
