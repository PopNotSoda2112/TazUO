#nullable enable

using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;
using ClassicUO.Configuration;
using ClassicUO.Utility.Logging;

namespace ClassicUO.Game.Data
{
    /// <summary>
    /// Which of a custom spell's icons this character's own spellbook shows, for spells whose look depends on the
    /// book (an elemental school's air, earth, fire and water books). Kept per character in <see cref="FILE_NAME"/>
    /// in the profile folder; <see cref="SpellsCustom.GetIcon"/> reads it. Main thread only.
    /// </summary>
    internal static class SpellIconMemory
    {
        #region Private members

        private const string FILE_NAME = "spellschool_icons.json";

        // The profile folder _icons belongs to; another character's login loads that character's file
        private static string? _profilePath;
        private static Dictionary<int, int> _icons = new Dictionary<int, int>();

        #endregion

        #region Public methods

        /// <summary>The icon this character's book last showed the spell with</summary>
        /// <param name="spellId">The ID the client casts the spell with</param>
        /// <param name="graphic">The gump graphic, or 0 when none is remembered</param>
        /// <returns>True when one is remembered.</returns>
        public static bool TryGet(int spellId, out int graphic)
        {
            EnsureLoaded();
            return _icons.TryGetValue(spellId, out graphic);
        }

        /// <summary>Remembers the icon a spellbook just showed the spell with; saves only when it changed</summary>
        /// <param name="spellId">The ID the client casts the spell with</param>
        /// <param name="graphic">The picture's gump graphic</param>
        public static void Remember(int spellId, int graphic)
        {
            EnsureLoaded();

            if (_profilePath == null || (_icons.TryGetValue(spellId, out int known) && known == graphic))
                return;

            bool hadOld = _icons.TryGetValue(spellId, out int old);
            _icons[spellId] = graphic;

            // A failed write is retried the next time the book shows the icon
            if (Save())
                return;

            if (hadOld)
                _icons[spellId] = old;
            else
                _icons.Remove(spellId);
        }

        #endregion

        #region Private methods

        private static void EnsureLoaded()
        {
            string? path = string.IsNullOrEmpty(ProfileManager.ProfilePath) ? null : ProfileManager.ProfilePath;

            if (path == _profilePath)
                return;

            _profilePath = path;
            _icons = new Dictionary<int, int>();

            string? file = FilePath();

            if (file == null || !File.Exists(file))
                return;

            try
            {
                SpellIconMemoryFile? read = JsonSerializer.Deserialize(
                    File.ReadAllText(file),
                    SpellIconMemoryJsonContext.Default.SpellIconMemoryFile
                );

                if (read?.Icons != null)
                    _icons = read.Icons;
            }
            catch (Exception e)
            {
                Log.Error($"Could not read remembered spell icons from {file}: {e.Message}");
            }
        }

        private static bool Save()
        {
            string? file = FilePath();

            if (file == null)
                return false;

            try
            {
                var data = new SpellIconMemoryFile { Icons = _icons };
                File.WriteAllText(file, JsonSerializer.Serialize(data, SpellIconMemoryJsonContext.Default.SpellIconMemoryFile));
                return true;
            }
            catch (Exception e)
            {
                Log.Error($"Could not save remembered spell icons to {file}: {e.Message}");
                return false;
            }
        }

        private static string? FilePath() => _profilePath == null ? null : Path.Combine(_profilePath, FILE_NAME);

        #endregion
    }

    /// <summary>The shape of the file <see cref="SpellIconMemory"/> keeps: spell ID to gump graphic</summary>
    internal sealed class SpellIconMemoryFile
    {
        public Dictionary<int, int>? Icons { get; set; }
    }

    [JsonSourceGenerationOptions(PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase)]
    [JsonSerializable(typeof(SpellIconMemoryFile))]
    internal partial class SpellIconMemoryJsonContext : JsonSerializerContext
    {
    }
}
