#nullable enable
using System;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Nodes;
using ClassicUO.Game;
using ClassicUO.IO;
using ClassicUO.Utility.Logging;

namespace ClassicUO.Configuration
{
    /// <summary>
    /// A starting profile a server's client package can ship in <c>Data/DefaultProfile</c> next to the executable:
    /// its <c>profile.json</c> (settings; keys it leaves out keep their defaults) and <c>gumps.xml</c> (windows already
    /// open, such as an action bar), or any other per-character file. A new character's profile folder starts as a
    /// copy of it.
    /// </summary>
    internal static class ShippedDefaultProfile
    {
        /// <summary>The folder name under the executable's <c>Data</c></summary>
        public const string FOLDER_NAME = "DefaultProfile";

        private const string PROFILE_FILE = "profile.json";
        private const string PLAYER_DEFAULT_FILE = "default.json";

        /// <summary>
        /// Seeds a new character's profile folder from the shipped folder. A character counts as new when it has
        /// neither a <c>profile.json</c> nor a backup of one. The other files go first and <c>profile.json</c> last, so
        /// a failed copy leaves the character new and the next login tries again. Files the folder has are never
        /// replaced.
        /// </summary>
        /// <remarks>
        /// The player's <c>default.json</c> (Options' "set as default") holds every setting, so when it sets any key
        /// the shipped <c>profile.json</c> sets it wins outright: nothing is seeded and the character starts from it.
        /// A partial one that sets none of them, such as a launcher's single switch, is merged into the shipped
        /// settings instead.
        /// </remarks>
        /// <param name="profileFolder">The character's profile folder</param>
        /// <param name="profilesRoot">The profiles root, where the player's <c>default.json</c> lives</param>
        /// <param name="shippedFolder">The shipped <c>Data/DefaultProfile</c> folder; absent means nothing to seed</param>
        /// <returns>Whether the character's <c>profile.json</c> was written.</returns>
        public static bool Seed(string profileFolder, string profilesRoot, string shippedFolder)
        {
            string profileFile = Path.Combine(profileFolder, PROFILE_FILE);

            if (File.Exists(profileFile) || !Directory.Exists(shippedFolder))
                return false;

            // Anything unreadable or unwritable leaves the character on the normal defaults rather than stopping login
            try
            {
                if (HasProfileBackup(profileFolder))
                    return false;

                JsonObject? settings = BuildSettings(
                    Path.Combine(shippedFolder, PROFILE_FILE),
                    Path.Combine(profilesRoot, PLAYER_DEFAULT_FILE)
                );

                if (settings == null)
                    return false;

                foreach (string file in Directory.GetFiles(shippedFolder))
                {
                    string target = Path.Combine(profileFolder, Path.GetFileName(file));

                    if (Path.GetFileName(file) != PROFILE_FILE && !File.Exists(target))
                        PublishNew(target, File.ReadAllText(file));
                }

                PublishNew(profileFile, settings.ToJsonString(new JsonSerializerOptions { WriteIndented = true }));

                return true;
            }
            catch (Exception e)
            {
                Log.Warn($"Couldn't set up the starting profile in {profileFolder}: {e.Message}");

                return false;
            }
        }

        /// <summary>
        /// The shipped settings with a partial player default merged in, or <see langword="null" /> when the player's
        /// default sets a shipped key (it then wins) or the shipped folder has no <c>profile.json</c>
        /// </summary>
        /// <exception cref="JsonException">Either file isn't a JSON object.</exception>
        private static JsonObject? BuildSettings(string shippedFile, string playerDefaultFile)
        {
            if (!File.Exists(shippedFile))
                return null;

            JsonObject settings = ReadObject(shippedFile);

            if (!File.Exists(playerDefaultFile))
                return settings;

            JsonObject playerDefault = ReadObject(playerDefaultFile);

            if (playerDefault.Any(entry => settings.ContainsKey(entry.Key)))
                return null;

            foreach (var entry in playerDefault)
                settings[entry.Key] = entry.Value?.DeepClone();

            return settings;
        }

        private static JsonObject ReadObject(string file) =>
            JsonNode.Parse(File.ReadAllText(file)) as JsonObject
            ?? throw new JsonException($"{Path.GetFileName(file)} isn't a JSON object");

        /// <summary>A killed client can leave only a backup behind; that character isn't new</summary>
        private static bool HasProfileBackup(string profileFolder)
        {
            string backups = Path.Combine(profileFolder, Constants.BACKUP_FOLDER);

            return Directory.Exists(backups) && Directory.EnumerateFiles(backups, PROFILE_FILE + ".*").Any();
        }

        /// <summary>
        /// Writes <paramref name="contents" /> to <paramref name="file" /> whole or not at all, without replacing a
        /// file that appeared meanwhile
        /// </summary>
        /// <exception cref="IOException"><paramref name="file" /> exists, or the write failed.</exception>
        private static void PublishNew(string file, string contents)
        {
            string staged = AtomicFile.Stage(file, contents);

            try
            {
                File.Move(staged, file, false);
            }
            finally
            {
                AtomicFile.Delete(staged);
            }
        }
    }
}
