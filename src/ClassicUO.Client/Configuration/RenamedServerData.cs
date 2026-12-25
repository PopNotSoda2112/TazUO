#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using ClassicUO.Game;
using ClassicUO.LegionScripting;
using ClassicUO.Utility;
using ClassicUO.Utility.Logging;

namespace ClassicUO.Configuration
{
    /// <summary>
    /// Player data is filed under the server's name, so a renamed server would greet everyone with default settings.
    /// This copies what was saved under a server's former name to its new one, once, and leaves the originals alone.
    /// </summary>
    internal static class RenamedServerData
    {
        /// <summary>Left in every folder that was carried over, so it only happens once</summary>
        internal const string MARKER_FILE = "carried-over.txt";

        /// <summary>Holds what a folder had under the new name before the older settings replaced it</summary>
        internal const string REPLACED_FOLDER = "replaced-settings";

        internal const string STAGING_SUFFIX = ".carrying-over";
        private const string LOCK_NAME = "TazUO_RenamedServerData";
        private const int LOCK_TIMEOUT_MS = 15000;

        /// <summary>New server name to former name. Hardcoded: the server list only carries the current name</summary>
        private static readonly Dictionary<string, string> _formerNames = new()
        {
            ["Ultima: Unforgotten"] = "Ultima: Frost and Ember"
        };

        /// <summary>The name <paramref name="serverName" /> had before it was renamed, or null</summary>
        public static string? FormerName(string? serverName) =>
            serverName != null && _formerNames.TryGetValue(serverName.Trim(), out string? former) ? former : null;

        /// <summary>
        /// Carries over everything saved under the server's former name. Call it before any of the server's settings
        /// are loaded. A failure is logged and never stops the login; whatever is missing is tried again next time.
        /// </summary>
        /// <param name="serverName">The server being logged into</param>
        public static void CarryOver(string serverName)
        {
            if (FormerName(serverName) is not { } former)
                return;

            using var mutex = new Mutex(false, LOCK_NAME);

            // Several clients can log in at once; the later ones must wait for the finished copy
            if (!TryLock(mutex))
            {
                Log.Warn("Another client is still carrying over the renamed server's settings.");

                return;
            }

            try
            {
                if (CarryOver(former, serverName, JsonSaveLocationHelper.DataDirectory, ProfileManager.RootPath))
                    PersistentVars.CopyServer(former, serverName);
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException)
            {
                Log.Error($"Couldn't look for the renamed server's settings: {e}");
            }
            finally
            {
                mutex.ReleaseMutex();
            }
        }

        /// <summary>Carries over the server's own folder and each character's profile folder</summary>
        /// <param name="former">The server's former name</param>
        /// <param name="current">The server's current name</param>
        /// <param name="dataFolder">The folder holding the server's folder</param>
        /// <param name="profilesRoot">The folder holding Account/Server/Character</param>
        /// <returns>Whether the server's own folder was carried over this time.</returns>
        internal static bool CarryOver(string former, string current, string dataFolder, string profilesRoot)
        {
            string formerFolder = FileSystemHelper.RemoveInvalidChars(former.Trim());
            string currentFolder = FileSystemHelper.RemoveInvalidChars(current.Trim());

            if (Directory.Exists(profilesRoot))
            {
                foreach (string account in Directory.GetDirectories(profilesRoot))
                {
                    string characters = Path.Combine(account, formerFolder);

                    if (!Directory.Exists(characters))
                        continue;

                    foreach (string character in Directory.GetDirectories(characters))
                        CarryOverFolder(character, Path.Combine(account, currentFolder, Path.GetFileName(character)));
                }
            }

            return CarryOverFolder(Path.Combine(dataFolder, formerFolder), Path.Combine(dataFolder, currentFolder));
        }

        /// <summary>
        /// Copies <paramref name="source" /> to <paramref name="target" /> unless that was done before. A target
        /// without the marker holds the defaults an older client made after the rename, so it moves into
        /// <see cref="REPLACED_FOLDER" /> instead of winning.
        /// </summary>
        /// <returns>Whether the folder was carried over this time.</returns>
        private static bool CarryOverFolder(string source, string target)
        {
            if (!Directory.Exists(source) || File.Exists(Path.Combine(target, MARKER_FILE)))
                return false;

            string staging = target + STAGING_SUFFIX;

            try
            {
                // The marker is written last, so a staging folder without it is an unfinished copy
                if (!File.Exists(Path.Combine(staging, MARKER_FILE)))
                {
                    if (Directory.Exists(staging))
                        Directory.Delete(staging, true);

                    CopyFolder(source, staging);
                    File.WriteAllText(Path.Combine(staging, MARKER_FILE), $"Copied from {source}");
                }

                if (Directory.Exists(target))
                    Directory.Move(target, UnusedFolder(Path.Combine(staging, REPLACED_FOLDER)));

                Directory.Move(staging, target);
                Log.Info($"Carried over the settings in {source}");

                return true;
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException)
            {
                Log.Error($"Couldn't carry over the settings in {source}: {e}");

                return false;
            }
        }

        /// <summary>An older client can recreate the target after a cut-short run already set one aside</summary>
        internal static string UnusedFolder(string folder)
        {
            string unused = folder;

            for (int i = 2; Directory.Exists(unused); i++)
                unused = $"{folder}-{i}";

            return unused;
        }

        internal static void CopyFolder(string source, string target)
        {
            Directory.CreateDirectory(target);

            foreach (string file in Directory.GetFiles(source))
                File.Copy(file, Path.Combine(target, Path.GetFileName(file)));

            foreach (string folder in Directory.GetDirectories(source))
                CopyFolder(folder, Path.Combine(target, Path.GetFileName(folder)));
        }

        internal static bool TryLock(Mutex mutex)
        {
            try
            {
                return mutex.WaitOne(LOCK_TIMEOUT_MS);
            }
            catch (AbandonedMutexException)
            {
                // The client holding it closed midway; the staging folder's marker says how far it got
                return true;
            }
        }
    }
}
