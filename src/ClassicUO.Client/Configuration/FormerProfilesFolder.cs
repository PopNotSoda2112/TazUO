#nullable enable
using System;
using System.IO;
using System.Linq;
using System.Threading;
using ClassicUO.Utility.Logging;

namespace ClassicUO.Configuration
{
    /// <summary>
    /// Until 1.0.12 the client forgot its -profilespath after the first start and saved profiles in its own Data/Profiles.
    /// Our launcher and start scripts always name another folder, so this copies what was saved there into it, once.
    /// The originals stay where they are.
    /// </summary>
    internal static class FormerProfilesFolder
    {
        /// <summary>Left in the profiles folder once everything was copied, so it only happens once</summary>
        internal const string MARKER_FILE = "old-profiles-copied.txt";

        private const string LOCK_NAME = "TazUO_FormerProfilesFolder";

        /// <summary>Copies the profiles in the client's own folder to the folder in use. Call it before any are read.</summary>
        public static void CarryOver()
        {
            using var mutex = new Mutex(false, LOCK_NAME);

            if (!RenamedServerData.TryLock(mutex))
            {
                Log.Warn("Another client is still copying the old profiles.");

                return;
            }

            try
            {
                CarryOver(Path.Combine(CUOEnviroment.ExecutablePath, "Data", "Profiles"), ProfileManager.RootPath);
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException)
            {
                // Whatever is missing is tried again on the next start
                Log.Error($"Couldn't copy the old profiles: {e}");
            }
            finally
            {
                mutex.ReleaseMutex();
            }
        }

        /// <param name="former">The client's own profiles folder, holding Account/Server/Character</param>
        /// <param name="current">The profiles folder in use</param>
        /// <returns>Whether the profiles were copied this time.</returns>
        internal static bool CarryOver(string former, string current)
        {
            former = Path.TrimEndingDirectorySeparator(Path.GetFullPath(former));
            current = Path.TrimEndingDirectorySeparator(Path.GetFullPath(current));

            // Without an account there is nothing to copy yet: the client always keeps lastcharacter.json there
            if (former == current || !Directory.Exists(former) || Directory.GetDirectories(former).Length == 0
                || File.Exists(Path.Combine(current, MARKER_FILE)))
                return false;

            CopyNewerFiles(former, current);

            foreach (string account in Directory.GetDirectories(former))
            {
                string currentAccount = Path.Combine(current, Path.GetFileName(account));
                CopyNewerFiles(account, currentAccount);

                foreach (string server in Directory.GetDirectories(account))
                {
                    string currentServer = Path.Combine(currentAccount, Path.GetFileName(server));
                    CopyNewerFiles(server, currentServer);

                    foreach (string character in Directory.GetDirectories(server))
                    {
                        if (!character.EndsWith(RenamedServerData.STAGING_SUFFIX, StringComparison.Ordinal))
                            CopyCharacter(character, Path.Combine(currentServer, Path.GetFileName(character)));
                    }
                }
            }

            File.WriteAllText(Path.Combine(current, MARKER_FILE), $"Copied from {former}");
            Log.Info($"Copied the old profiles in {former}");

            return true;
        }

        /// <summary>
        /// Copies a character's folder as a whole, unless the one in use was saved later. An older one, such as from the
        /// very first start, moves into <see cref="RenamedServerData.REPLACED_FOLDER" />.
        /// </summary>
        private static void CopyCharacter(string source, string target)
        {
            if (Directory.Exists(target) && LastSaved(target) >= LastSaved(source))
                return;

            string staging = target + RenamedServerData.STAGING_SUFFIX;

            // Left by a copy that was cut short. The folder it was replacing may already be in it, so that goes back first
            if (Directory.Exists(staging))
            {
                string replaced = Path.Combine(staging, RenamedServerData.REPLACED_FOLDER);

                if (!Directory.Exists(target) && Directory.Exists(replaced))
                    Directory.Move(replaced, target);

                Directory.Delete(staging, true);
            }

            RenamedServerData.CopyFolder(source, staging);

            if (Directory.Exists(target))
                Directory.Move(target, RenamedServerData.UnusedFolder(Path.Combine(staging, RenamedServerData.REPLACED_FOLDER)));

            Directory.Move(staging, target);
        }

        /// <summary>When a character's folder was last saved: its profile, or any file if it has none</summary>
        private static DateTime LastSaved(string folder)
        {
            string profile = Path.Combine(folder, "profile.json");

            return File.Exists(profile)
                ? File.GetLastWriteTimeUtc(profile)
                : Directory.GetFiles(folder).Select(File.GetLastWriteTimeUtc).DefaultIfEmpty(DateTime.MinValue).Max();
        }

        private static void CopyNewerFiles(string source, string target)
        {
            Directory.CreateDirectory(target);

            foreach (string file in Directory.GetFiles(source))
            {
                string copy = Path.Combine(target, Path.GetFileName(file));

                if (!File.Exists(copy) || File.GetLastWriteTimeUtc(copy) < File.GetLastWriteTimeUtc(file))
                    File.Copy(file, copy, true);
            }
        }
    }
}
