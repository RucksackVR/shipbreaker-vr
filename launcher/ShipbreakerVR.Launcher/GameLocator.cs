using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Microsoft.Win32;

namespace ShipbreakerVR.Launcher
{
    internal enum GameStore { Steam, Gog, Epic, Manual }

    internal sealed class GameLocation
    {
        public string Folder { get; }
        public GameStore Store { get; }

        public GameLocation(string folder, GameStore store)
        {
            Folder = folder;
            Store = store;
        }
    }

    // Finds Hardspace: Shipbreaker on this computer: Steam (every library), GOG and Epic. The Xbox / Game Pass version
    // keeps its files in a protected folder and cannot take mods.
    internal static class GameLocator
    {
        public static bool IsGameFolder(string folder) =>
            !string.IsNullOrWhiteSpace(folder)
            && File.Exists(Path.Combine(folder, LauncherConfig.GameExe))
            && Directory.Exists(Path.Combine(folder, "Shipbreaker_Data", "Managed"));

        public static bool IsProtectedStoreFolder(string folder) =>
            folder != null && folder.IndexOf(@"\WindowsApps\", StringComparison.OrdinalIgnoreCase) >= 0;

        // A folder the launcher may work in at all (GamePaths.Root): never a drive, Windows or one of its subfolders,
        // the programs folder itself or the user's folders. A game folder there is refused, wherever it came from.
        public static bool IsAllowedGameFolder(string folder)
        {
            try { GamePaths.Root(folder); return true; }
            catch (Exception) { return false; }
        }

        // Whether a folder the user picked is the game folder, or holds it one level down.
        public static string Normalize(string folder)
        {
            if (string.IsNullOrWhiteSpace(folder)) return null;
            folder = folder.Trim().Trim('"').TrimEnd('\\', '/');
            if (File.Exists(folder) && string.Equals(Path.GetFileName(folder), LauncherConfig.GameExe, StringComparison.OrdinalIgnoreCase))
                folder = Path.GetDirectoryName(folder);
            if (IsGameFolder(folder)) return Path.GetFullPath(folder);
            var below = Path.Combine(folder, "Hardspace Shipbreaker");
            return IsGameFolder(below) ? Path.GetFullPath(below) : null;
        }

        public static List<GameLocation> FindAll()
        {
            var found = new List<GameLocation>();
            void Add(string folder, GameStore store)
            {
                if (!IsGameFolder(folder) || IsProtectedStoreFolder(folder) || !IsAllowedGameFolder(folder)) return;
                var full = Path.GetFullPath(folder).TrimEnd('\\');
                if (found.Any(f => string.Equals(f.Folder, full, StringComparison.OrdinalIgnoreCase))) return;
                found.Add(new GameLocation(full, store));
            }

            foreach (var folder in SafeEnum(SteamFolders)) Add(folder, GameStore.Steam);
            foreach (var folder in SafeEnum(GogFolders)) Add(folder, GameStore.Gog);
            foreach (var folder in SafeEnum(EpicFolders)) Add(folder, GameStore.Epic);
            foreach (var drive in SafeEnum(() => DriveInfo.GetDrives().Where(d => d.DriveType == DriveType.Fixed && d.IsReady).Select(d => d.RootDirectory.FullName)))
            {
                Add(Path.Combine(drive, @"Program Files (x86)\Steam\steamapps\common\Hardspace Shipbreaker"), GameStore.Steam);
                Add(Path.Combine(drive, @"SteamLibrary\steamapps\common\Hardspace Shipbreaker"), GameStore.Steam);
                Add(Path.Combine(drive, @"GOG Games\Hardspace Shipbreaker"), GameStore.Gog);
                Add(Path.Combine(drive, @"GOG Games\Hardspace - Shipbreaker"), GameStore.Gog);
                Add(Path.Combine(drive, @"Program Files (x86)\GOG Galaxy\Games\Hardspace Shipbreaker"), GameStore.Gog);
                Add(Path.Combine(drive, @"Program Files (x86)\GOG Galaxy\Games\Hardspace - Shipbreaker"), GameStore.Gog);
                Add(Path.Combine(drive, @"Program Files\Epic Games\HardspaceShipbreaker"), GameStore.Epic);
            }
            return found;
        }

        public static GameStore GuessStore(string folder)
        {
            if (folder.IndexOf(@"\steamapps\common\", StringComparison.OrdinalIgnoreCase) >= 0) return GameStore.Steam;
            if (Directory.GetFiles(folder, "goggame-*.info").Any()) return GameStore.Gog;
            if (Directory.Exists(Path.Combine(folder, ".egstore"))) return GameStore.Epic;
            return GameStore.Manual;
        }

        private static IEnumerable<string> SafeEnum(Func<IEnumerable<string>> source)
        {
            try { return source().ToList(); }
            catch (Exception) { return Enumerable.Empty<string>(); }
        }

        // --- Steam ---

        private static IEnumerable<string> SteamFolders()
        {
            var roots = new List<string>();
            roots.Add(RegistryValue(RegistryHive.CurrentUser, RegistryView.Default, @"Software\Valve\Steam", "SteamPath"));
            roots.Add(RegistryValue(RegistryHive.LocalMachine, RegistryView.Registry32, @"SOFTWARE\Valve\Steam", "InstallPath"));
            roots.Add(RegistryValue(RegistryHive.LocalMachine, RegistryView.Registry64, @"SOFTWARE\Valve\Steam", "InstallPath"));
            var libraries = new List<string>();
            foreach (var root in roots.Where(r => !string.IsNullOrEmpty(r)).Select(r => r.Replace('/', '\\')))
            {
                libraries.Add(root);
                var vdf = Path.Combine(root, "steamapps", "libraryfolders.vdf");
                if (File.Exists(vdf)) libraries.AddRange(SteamLibraries(File.ReadAllText(vdf)));
            }
            foreach (var library in libraries.Distinct(StringComparer.OrdinalIgnoreCase))
            {
                var manifest = Path.Combine(library, "steamapps", "appmanifest_" + LauncherConfig.SteamAppId + ".acf");
                var installDir = File.Exists(manifest) ? VdfValue(File.ReadAllText(manifest), "installdir") : null;
                yield return Path.Combine(library, "steamapps", "common", installDir ?? "Hardspace Shipbreaker");
            }
        }

        // The "path" entries of Steam's libraryfolders.vdf (both the old and the new layout).
        internal static IEnumerable<string> SteamLibraries(string vdf) =>
            Regex.Matches(vdf, "\"path\"\\s+\"((?:[^\"\\\\]|\\\\.)*)\"", RegexOptions.IgnoreCase)
                .Cast<Match>()
                .Select(m => m.Groups[1].Value.Replace(@"\\", @"\"))
                .Concat(Regex.Matches(vdf, "\"\\d+\"\\s+\"([A-Za-z]:(?:[^\"\\\\]|\\\\.)*)\"").Cast<Match>().Select(m => m.Groups[1].Value.Replace(@"\\", @"\")));

        internal static string VdfValue(string vdf, string key)
        {
            var m = Regex.Match(vdf, "\"" + Regex.Escape(key) + "\"\\s+\"((?:[^\"\\\\]|\\\\.)*)\"", RegexOptions.IgnoreCase);
            return m.Success ? m.Groups[1].Value.Replace(@"\\", @"\") : null;
        }

        // --- GOG ---

        private static IEnumerable<string> GogFolders()
        {
            foreach (var view in new[] { RegistryView.Registry32, RegistryView.Registry64 })
            {
                using (var hive = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, view))
                using (var games = hive.OpenSubKey(@"SOFTWARE\GOG.com\Games"))
                {
                    if (games == null) continue;
                    foreach (var id in games.GetSubKeyNames())
                    {
                        using (var game = games.OpenSubKey(id))
                        {
                            var name = game?.GetValue("gameName") as string;
                            var path = game?.GetValue("path") as string;
                            if (name != null && path != null && (name.IndexOf("Shipbreaker", StringComparison.OrdinalIgnoreCase) >= 0 || name.IndexOf("Hardspace", StringComparison.OrdinalIgnoreCase) >= 0))
                                yield return path;
                        }
                    }
                }
            }
        }

        // --- Epic ---

        private static IEnumerable<string> EpicFolders()
        {
            var manifests = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), @"Epic\EpicGamesLauncher\Data\Manifests");
            if (!Directory.Exists(manifests)) yield break;
            foreach (var item in Directory.GetFiles(manifests, "*.item"))
            {
                var json = File.ReadAllText(item);
                var location = EpicInstallLocation(json);
                if (location != null) yield return location;
            }
        }

        internal static string EpicInstallLocation(string json)
        {
            var name = Regex.Match(json, "\"DisplayName\"\\s*:\\s*\"([^\"]*)\"");
            if (!name.Success || name.Groups[1].Value.IndexOf("Shipbreaker", StringComparison.OrdinalIgnoreCase) < 0) return null;
            var location = Regex.Match(json, "\"InstallLocation\"\\s*:\\s*\"((?:[^\"\\\\]|\\\\.)*)\"");
            return location.Success ? location.Groups[1].Value.Replace(@"\\", @"\").Replace("/", @"\") : null;
        }

        private static string RegistryValue(RegistryHive hive, RegistryView view, string key, string name)
        {
            try
            {
                using (var root = RegistryKey.OpenBaseKey(hive, view))
                using (var sub = root.OpenSubKey(key))
                    return sub?.GetValue(name) as string;
            }
            catch (Exception) { return null; }
        }
    }
}
