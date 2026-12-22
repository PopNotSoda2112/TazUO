#nullable enable

using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using ClassicUO.Configuration;
using ClassicUO.Utility.Logging;

namespace ClassicUO.Game.Data
{
    /// <summary>
    /// Spell schools a shard adds beyond the official ones, read from <see cref="FILE_NAME"/>. Each spell is cast with
    /// the standard cast-spell request under its ID, so a server that already handles those numbers needs no change.
    /// A custom spell shadows an official spell with the same ID everywhere spells are looked up.
    /// </summary>
    /// <remarks>
    /// <see cref="Load"/> runs on the main thread and publishes a complete, never-modified snapshot, so readers on other
    /// threads (the spell range loader) can enumerate while a reconnect reloads.
    /// </remarks>
    public static class SpellsCustom
    {
        #region Public accessors

        public const string FILE_NAME = "spellschools.json";

        /// <summary>The loaded schools in file order, each with its spells in file order</summary>
        public static IReadOnlyList<CustomSpellSchool> Schools => _current.Schools;

        /// <summary>Every custom spell, school by school</summary>
        public static IEnumerable<SpellDefinition> AllSpells
        {
            get
            {
                foreach (CustomSpellSchool school in _current.Schools)
                    foreach (SpellDefinition spell in school.Spells)
                        yield return spell;
            }
        }

        #endregion

        #region Private members

        private static volatile Snapshot _current = new Snapshot(
            new Dictionary<int, SpellDefinition>(),
            new Dictionary<int, CustomSpellIcon[]>(),
            new Dictionary<(int, string), SpellDefinition>(),
            new List<CustomSpellSchool>()
        );

        #endregion

        #region Public methods

        /// <summary>Whether a custom spell uses this ID</summary>
        /// <param name="id">The ID the client casts with</param>
        /// <returns>True when a custom spell has the ID.</returns>
        public static bool Contains(int id) => _current.ById.ContainsKey(id);

        /// <summary>Finds the custom spell with this ID</summary>
        /// <param name="id">The ID the client casts with</param>
        /// <param name="spell">The spell, or null when there is none</param>
        /// <returns>True when a custom spell has the ID.</returns>
        public static bool TryGet(int id, out SpellDefinition? spell) => _current.ById.TryGetValue(id, out spell);

        /// <summary>
        /// Finds the custom spell a server window pictures with this icon and labels with this name. Schools reuse
        /// each other's icons, so the icon alone doesn't identify a spell.
        /// </summary>
        /// <param name="gumpIcon">The picture's gump graphic</param>
        /// <param name="name">The picture's label, compared ignoring case</param>
        /// <param name="spell">The spell, or null when there is none</param>
        /// <returns>True when a custom spell has both this icon and this name.</returns>
        public static bool TryGetPictured(int gumpIcon, string name, out SpellDefinition? spell) =>
            _current.ByPicture.TryGetValue((gumpIcon, name.ToLowerInvariant()), out spell);

        /// <summary>
        /// The icon to draw a spell with on action bars, floating spell icons and spell search. For a custom spell
        /// that is the picture this character's own spellbook last showed it with (<see cref="SpellIconMemory"/>),
        /// else its first listed icon; for any other spell, its small icon untinted.
        /// </summary>
        /// <param name="spell">The spell; null gives no icon</param>
        /// <returns>The gump graphic and client hue; graphic 0 when there is none.</returns>
        public static CustomSpellIcon GetIcon(SpellDefinition? spell)
        {
            if (spell == null)
                return default;

            if (!_current.IconsById.TryGetValue(spell.ID, out CustomSpellIcon[]? icons) || icons.Length == 0)
                return new CustomSpellIcon((ushort)spell.GumpIconSmallID, 0);

            if (icons.Length > 1 && SpellIconMemory.TryGet(spell.ID, out int remembered))
            {
                foreach (CustomSpellIcon icon in icons)
                {
                    if (icon.Graphic == remembered)
                        return icon;
                }
            }

            return icons[0];
        }

        /// <summary>
        /// Replaces the loaded schools with the ones in the client's Data folder and then the game data folder, the
        /// same places and order as spelldef.json. Main thread only. See <see cref="LoadFrom"/> for how files combine.
        /// </summary>
        public static void Load()
        {
            string gameData = Settings.GlobalSettings.ResolvedUltimaOnlineDirectory;

            LoadFrom(
                Path.Combine(CUOEnviroment.ExecutablePath, "Data", FILE_NAME),
                string.IsNullOrEmpty(gameData) ? string.Empty : Path.Combine(gameData, FILE_NAME)
            );
        }

        /// <summary>
        /// Replaces the loaded schools with the ones in these files, read in order. Schools with the same name merge;
        /// a spell ID met again replaces the earlier spell, in its new school. Main thread only.
        /// </summary>
        /// <param name="paths">Files to read; missing or unreadable ones (and empty paths) are skipped</param>
        internal static void LoadFrom(params string[] paths)
        {
            // The previous spells' mantras leave the shared table before the new definitions add theirs
            SpellDefinition.UnwatchSpells(AllSpells);

            var builder = new Builder();

            foreach (string path in paths)
                LoadFile(path, builder);

            _current = builder.Build();

            // A definition replaced during the merge registered its mantra when it was built; dropping it can also drop
            // a key a surviving spell shares, so the survivors register theirs again
            SpellDefinition.UnwatchSpells(builder.Replaced);
            SpellDefinition.WatchSpells(AllSpells);
        }

        /// <summary>The custom spells first, then the given official spells whose ID no custom spell uses</summary>
        /// <param name="official">Official spells; null entries are skipped</param>
        /// <returns>A new array, built from one snapshot so a concurrent reload can't mix two.</returns>
        internal static SpellDefinition[] MergeWith(IEnumerable<SpellDefinition> official)
        {
            Snapshot snapshot = _current;
            var all = new List<SpellDefinition>();

            foreach (CustomSpellSchool school in snapshot.Schools)
                all.AddRange(school.Spells);

            foreach (SpellDefinition spell in official)
            {
                if (spell != null && !snapshot.ById.ContainsKey(spell.ID))
                    all.Add(spell);
            }

            return all.ToArray();
        }

        #endregion

        #region Private methods

        private static void LoadFile(string path, Builder builder)
        {
            if (string.IsNullOrEmpty(path) || !File.Exists(path))
                return;

            SpellSchoolsFile? file;

            try
            {
                file = JsonSerializer.Deserialize(File.ReadAllText(path), SpellSchoolsJsonContext.Default.SpellSchoolsFile);
            }
            catch (Exception e)
            {
                Log.Error($"Could not read custom spell schools from {path}: {e.Message}");
                return;
            }

            if (file?.Schools == null)
                return;

            foreach (SpellSchoolJson? school in file.Schools)
            {
                if (school == null || string.IsNullOrWhiteSpace(school.Name) || school.Spells == null)
                    continue;

                foreach (CustomSpellJson? spell in school.Spells)
                {
                    if (spell == null || string.IsNullOrWhiteSpace(spell.Name) || spell.Id < 1 || spell.Id > ushort.MaxValue)
                    {
                        Log.Warn($"Skipped a spell in {path}, school {school.Name}: it needs a name and an ID from 1 to {ushort.MaxValue}.");
                        continue;
                    }

                    CustomSpellIcon[] icons = ReadIcons(spell.Icons);
                    builder.Add(school.Name, ToDefinition(spell, icons), icons);
                }
            }

            Log.Trace($"Loaded custom spell schools from {path}");
        }

        // Pictures with no graphic, or one beyond the gump range, are dropped
        private static CustomSpellIcon[] ReadIcons(List<SpellIconJson?>? icons)
        {
            var read = new List<CustomSpellIcon>();

            if (icons == null)
                return read.ToArray();

            foreach (SpellIconJson? icon in icons)
            {
                if (icon != null && icon.Gump > 0 && icon.Gump <= ushort.MaxValue)
                    read.Add(new CustomSpellIcon((ushort)icon.Gump, ToClientHue(icon.Hue)));
            }

            return read.ToArray();
        }

        // The hue a server gumppic with this hue is drawn in (GumpPic's parsing: one more, and 2 or less is none)
        private static ushort ToClientHue(int serverHue) =>
            serverHue <= 1 || serverHue >= ushort.MaxValue ? (ushort)0 : (ushort)(serverHue + 1);

        private static SpellDefinition ToDefinition(CustomSpellJson spell, CustomSpellIcon[] icons) => new SpellDefinition(
            spell.Name!,
            spell.Id,
            icons.Length > 0 ? icons[0].Graphic : 0,
            icons.Length > 0 ? icons[0].Graphic : 0,
            spell.PowerWords ?? string.Empty,
            spell.ManaCost,
            spell.MinSkill,
            spell.TithingCost,
            spell.TargetType,
            0,
            Reagents.None
        );

        #endregion

        private sealed class Snapshot
        {
            public Snapshot(
                Dictionary<int, SpellDefinition> byId,
                Dictionary<int, CustomSpellIcon[]> iconsById,
                Dictionary<(int, string), SpellDefinition> byPicture,
                List<CustomSpellSchool> schools
            )
            {
                ById = byId;
                IconsById = iconsById;
                ByPicture = byPicture;
                Schools = schools;
            }

            public Dictionary<int, SpellDefinition> ById { get; }

            public Dictionary<int, CustomSpellIcon[]> IconsById { get; }

            // Keyed by (icon, lower-case name)
            public Dictionary<(int, string), SpellDefinition> ByPicture { get; }

            public List<CustomSpellSchool> Schools { get; }
        }

        // Collects spells while files load; a school name keeps the position it was first seen at
        private sealed class Builder
        {
            private readonly Dictionary<int, SpellDefinition> _byId = new Dictionary<int, SpellDefinition>();
            private readonly Dictionary<int, CustomSpellIcon[]> _iconsById = new Dictionary<int, CustomSpellIcon[]>();
            private readonly Dictionary<int, string> _schoolOfId = new Dictionary<int, string>();
            private readonly List<(string Name, List<SpellDefinition> Spells)> _schools = new List<(string, List<SpellDefinition>)>();

            /// <summary>Definitions a later one with the same ID replaced</summary>
            public List<SpellDefinition> Replaced { get; } = new List<SpellDefinition>();

            public void Add(string schoolName, SpellDefinition spell, CustomSpellIcon[] icons)
            {
                if (_schoolOfId.TryGetValue(spell.ID, out string? oldSchool))
                {
                    Replaced.Add(_byId[spell.ID]);
                    SpellsOf(oldSchool).RemoveAll(s => s.ID == spell.ID);
                }

                _byId[spell.ID] = spell;
                _iconsById[spell.ID] = icons;
                _schoolOfId[spell.ID] = schoolName;
                SpellsOf(schoolName).Add(spell);
            }

            public Snapshot Build()
            {
                var schools = new List<CustomSpellSchool>();
                var byPicture = new Dictionary<(int, string), SpellDefinition>();

                foreach ((string name, List<SpellDefinition> spells) in _schools)
                {
                    // A school whose every spell moved elsewhere would be an empty menu
                    if (spells.Count > 0)
                        schools.Add(new CustomSpellSchool(name, spells.ToArray()));

                    foreach (SpellDefinition spell in spells)
                    {
                        foreach (CustomSpellIcon icon in _iconsById[spell.ID])
                            byPicture.TryAdd((icon.Graphic, spell.Name.ToLowerInvariant()), spell);
                    }
                }

                return new Snapshot(
                    new Dictionary<int, SpellDefinition>(_byId),
                    new Dictionary<int, CustomSpellIcon[]>(_iconsById),
                    byPicture,
                    schools
                );
            }

            private List<SpellDefinition> SpellsOf(string schoolName)
            {
                foreach ((string name, List<SpellDefinition> spells) in _schools)
                {
                    if (string.Equals(name, schoolName, StringComparison.OrdinalIgnoreCase))
                        return spells;
                }

                var created = new List<SpellDefinition>();
                _schools.Add((schoolName, created));
                return created;
            }
        }
    }

    /// <summary>A gump graphic and the client hue to draw it in (0 for none)</summary>
    public readonly struct CustomSpellIcon
    {
        public CustomSpellIcon(ushort graphic, ushort hue)
        {
            Graphic = graphic;
            Hue = hue;
        }

        public ushort Graphic { get; }

        public ushort Hue { get; }
    }

    /// <summary>A custom school's display name and spells, in file order; never modified once loaded</summary>
    public sealed class CustomSpellSchool
    {
        public CustomSpellSchool(string name, IReadOnlyList<SpellDefinition> spells)
        {
            Name = name;
            Spells = spells;
        }

        public string Name { get; }

        public IReadOnlyList<SpellDefinition> Spells { get; }
    }
}
