using System;
using System.IO;
using System.Linq;

namespace ShipbreakerVR.Launcher
{
    // What a place in the game folder is to the launcher.
    internal enum Place
    {
        // Not the mod's: the game's own files, other mods, anything else. Never written, moved or deleted.
        None,
        // The mod's alone: its plugin folder, its OpenXR files, its documents, its installation record.
        Mod,
        // BepInEx's loader, which other BepInEx mods share: left alone while it is someone else's or others use it.
        Loader,
        // BepInEx\config: created when missing, never overwritten; only the mod's own file is ever deleted, on request.
        Setting,
    }

    // The one place that decides which paths the launcher may touch. Everything that changes the game folder goes
    // through here (FileTransaction asks for every single file and folder), whatever a release ZIP, the installation
    // record or an interrupted run's journal says:
    //  - a path is relative, without drive, "..", wildcards or device names, and stays inside the game folder;
    //  - no folder on the way to it is a junction or symbolic link (a link could lead anywhere on the PC);
    //  - it is one of the mod's places (Place); everything else is refused.
    // So a wrong or tampered list can at worst name the mod's own files.
    internal static class GamePaths
    {
        public const string PluginFolder = @"BepInEx\plugins\ShipbreakerVR";
        public const string OpenXrFolder = @"Shipbreaker_Data\UnitySubsystems\UnityOpenXR";
        public const string CoreFolder = @"BepInEx\core";
        public const string CacheFolder = @"BepInEx\cache";
        public const string ConfigFolder = @"BepInEx\config";
        public const string PosterFolder = @"BepInEx\ShipbreakerVR-Poster";
        public const string BepInExLog = @"BepInEx\LogOutput.log";

        public static readonly string[] LoaderFiles = { "winhttp.dll", "doorstop_config.ini", ".doorstop_version" };

        // The mod's files in folders it shares with the game, by name.
        private static readonly string[] ModFiles =
        {
            @"Shipbreaker_Data\Plugins\x86_64\UnityOpenXR.dll", @"Shipbreaker_Data\Plugins\x86_64\openxr_loader.dll",
            "DISCLAIMER.md", "INSTALL.md", "THIRD-PARTY-NOTICES.md",
            InstallRecord.JsonFile, InstallRecord.TextFile,
        };

        // Folders that go as a whole.
        private static readonly string[] WholeFolders = { PluginFolder, OpenXrFolder, CoreFolder, CacheFolder };

        private static readonly char[] Forbidden = { ':', '*', '?', '"', '<', '>', '|' };
        private static readonly string[] Devices = { "CON", "PRN", "AUX", "NUL", "CLOCK$", "CONIN$", "CONOUT$" };

        private static bool Is(string a, string b) => string.Equals(a, b, StringComparison.OrdinalIgnoreCase);
        private static bool Below(string rel, string folder) => rel.StartsWith(folder + "\\", StringComparison.OrdinalIgnoreCase);

        // A relative path as the launcher writes it (backslashes), or null when it is not a plain path below the game
        // folder: empty, rooted, with a drive or stream (":"), "." or "..", wildcards, control characters, a part ending
        // in a dot or space (Windows drops those, so the name would not be what it says) or a device name.
        public static string Clean(string rel)
        {
            if (string.IsNullOrWhiteSpace(rel) || rel.Length > 400) return null;
            rel = rel.Replace('/', '\\');
            if (rel.IndexOfAny(Forbidden) >= 0 || rel.Any(c => c < ' ')) return null;
            foreach (var part in rel.Split('\\'))
            {
                if (part.Length == 0 || part == "." || part == ".." || part.EndsWith(".") || part.EndsWith(" ") || part.StartsWith(" ")) return null;
                var name = part.Split('.')[0].TrimEnd();
                if (Devices.Any(d => Is(d, name))) return null;
                if (name.Length == 4 && (name.StartsWith("COM", StringComparison.OrdinalIgnoreCase) || name.StartsWith("LPT", StringComparison.OrdinalIgnoreCase)) && char.IsDigit(name[3])) return null;
            }
            return rel;
        }

        // What a clean relative path is to the launcher.
        public static Place PlaceOf(string rel)
        {
            if (rel == null) return Place.None;
            if (LoaderFiles.Any(f => Is(f, rel)) || Below(rel, CoreFolder) || Below(rel, CacheFolder) || Is(rel, BepInExLog)) return Place.Loader;
            if (Below(rel, PluginFolder) || Below(rel, OpenXrFolder) || ModFiles.Any(f => Is(f, rel))) return Place.Mod;
            // The pictures of INSTALL.md: images\<name>.svg, nothing below.
            if (Below(rel, "images") && rel.IndexOf('\\', "images\\".Length) < 0 && rel.EndsWith(".svg", StringComparison.OrdinalIgnoreCase)) return Place.Mod;
            if (Below(rel, ConfigFolder) && rel.IndexOf('\\', ConfigFolder.Length + 1) < 0) return Place.Setting;
            return Place.None;
        }

        public static bool IsWholeFolder(string rel) => rel != null && WholeFolders.Any(f => Is(f, rel));

        // The mod's documents and their pictures: names that are not the mod's alone (the game folder's INSTALL.md,
        // images\...), so one that is there without having been the mod's stays someone else's.
        public static bool IsDocument(string rel) => rel != null && PlaceOf(rel) == Place.Mod
            && (Below(rel, "images") || (rel.IndexOf('\\') < 0 && rel.EndsWith(".md", StringComparison.OrdinalIgnoreCase)));

        public static bool IsPoster(string rel) => rel != null && (Is(rel, PosterFolder) || Below(rel, PosterFolder));

        // The game folder itself: a folder of its own, never a drive, Windows, the programs folder or the user's folder.
        public static string Root(string game)
        {
            if (string.IsNullOrWhiteSpace(game)) throw Refused(game, "no game folder");
            var root = Path.GetFullPath(game).TrimEnd('\\');
            if (root.Length < 4 || Is(Path.GetPathRoot(root).TrimEnd('\\'), root)) throw Refused(root, "a whole drive");
            foreach (var folder in new[] { Environment.SpecialFolder.Windows, Environment.SpecialFolder.System, Environment.SpecialFolder.SystemX86 })
            {
                var system = Trimmed(folder);
                if (system != null && (Is(root, system) || Below(root, system) || Below(system, root))) throw Refused(root, "a Windows folder");
            }
            foreach (var folder in new[] { Environment.SpecialFolder.ProgramFiles, Environment.SpecialFolder.ProgramFilesX86, Environment.SpecialFolder.CommonApplicationData,
                         Environment.SpecialFolder.UserProfile, Environment.SpecialFolder.DesktopDirectory, Environment.SpecialFolder.MyDocuments,
                         Environment.SpecialFolder.ApplicationData, Environment.SpecialFolder.LocalApplicationData })
            {
                var own = Trimmed(folder);
                if (own != null && (Is(root, own) || Below(own, root))) throw Refused(root, "not a game's own folder");
            }
            return root;
        }

        private static string Trimmed(Environment.SpecialFolder folder)
        {
            var path = Environment.GetFolderPath(folder);
            return string.IsNullOrEmpty(path) ? null : Path.GetFullPath(path).TrimEnd('\\');
        }

        // The full path of one of the mod's places, checked: clean, one of the mod's places (or a whole folder of them),
        // inside the game folder, and reached through real folders only. Throws for anything else.
        public static string Checked(string game, string rel, out string clean, out Place place)
        {
            var root = Root(game);
            clean = Clean(rel);
            if (clean == null) throw Refused(rel, "not a plain path inside the game folder");
            place = IsWholeFolder(clean) ? PlaceOf(clean + "\\x") : PlaceOf(clean);
            if (place == Place.None) throw Refused(clean, "not one of the mod's places");
            var full = Path.GetFullPath(Path.Combine(root, clean));
            if (!Below(full, root)) throw Refused(clean, "outside the game folder");
            // No link on the way: each folder between the game folder and the file.
            var parts = clean.Split('\\');
            var at = root;
            for (var i = 0; i < parts.Length - 1; i++)
            {
                at = Path.Combine(at, parts[i]);
                if (Directory.Exists(at) && FileOps.IsLink(at)) throw Refused(clean, $"'{string.Join("\\", parts.Take(i + 1))}' is a link to another place");
            }
            return full;
        }

        private static LauncherException Refused(string what, string why) => new LauncherException(Loc.T(
            $"Aus Sicherheitsgründen nicht angefasst: {what} ({German(why)}).",
            $"Left alone for safety: {what} ({why})."));

        private static string German(string why)
        {
            switch (why)
            {
                case "no game folder": return "kein Spielordner";
                case "a whole drive": return "ein ganzes Laufwerk";
                case "a Windows folder": return "ein Windows-Ordner";
                case "not a game's own folder": return "kein eigener Ordner eines Spiels";
                case "not a plain path inside the game folder": return "kein einfacher Pfad im Spielordner";
                case "not one of the mod's places": return "kein Ort der Mod";
                case "outside the game folder": return "außerhalb des Spielordners";
                default: return why.EndsWith("is a link to another place") ? why.Replace("is a link to another place", "ist eine Verknüpfung an einen anderen Ort") : why;
            }
        }
    }
}
