using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;

namespace ShipbreakerVR.Launcher
{
    [DataContract]
    internal sealed class InstallManifest
    {
        [DataMember(Order = 0)] public string Version { get; set; }
        [DataMember(Order = 1)] public string Source { get; set; }
        [DataMember(Order = 2)] public string InstalledAt { get; set; }
        // Every file the launcher put into the game folder, relative to it, with backslashes.
        [DataMember(Order = 3)] public List<string> Files { get; set; } = new List<string>();
    }

    internal sealed class InstallStatus
    {
        public bool Installed { get; set; }
        public ModVersion Version { get; set; }
        // Installed by the launcher (with a list of its files) or by hand from a ZIP.
        public bool ByLauncher { get; set; }
        // A developer build in BepInEx\scripts (loaded by ScriptEngine) would load next to the installed mod.
        public bool DeveloperBuild { get; set; }
        // Other BepInEx plugins or patchers: then BepInEx itself stays when the mod goes.
        public bool OtherMods { get; set; }
        public bool LeftoverBackup { get; set; }
    }

    // Installs, updates and removes the mod in the game folder. A release ZIP holds the files in the game's layout:
    // BepInEx (loader and core), the plugin folder, the OpenXR runtime files in Shipbreaker_Data and a few documents.
    //
    // What always stays: the settings (BepInEx\config, unless the player asks to remove the mod's own config file), the
    // own posters (BepInEx\ShipbreakerVR-Poster) and the save games (they are not in the game folder at all, but in
    // %USERPROFILE%\AppData\LocalLow\Blackbird Interactive). An update is a removal plus an installation in one step:
    // if anything fails, the game folder is put back as it was.
    internal sealed class ModInstaller
    {
        public const string ManifestFile = @"BepInEx\ShipbreakerVR-launcher.json";
        public const string PluginFolder = @"BepInEx\plugins\ShipbreakerVR";
        public const string PluginDll = PluginFolder + @"\ShipbreakerVR.dll";
        public const string PosterFolder = @"BepInEx\ShipbreakerVR-Poster";
        public const string ConfigFolder = @"BepInEx\config";
        public const string DeveloperDll = @"BepInEx\scripts\ShipbreakerVR.dll";

        // Folders that belong to the mod alone and go as a whole.
        private static readonly string[] ModFolders = { PluginFolder, @"Shipbreaker_Data\UnitySubsystems\UnityOpenXR" };

        // BepInEx's loader: stays when other BepInEx mods are installed.
        private static readonly string[] LoaderFiles = { "winhttp.dll", "doorstop_config.ini", ".doorstop_version" };
        private static readonly string[] LoaderFolders = { @"BepInEx\core", @"BepInEx\cache" };
        private static readonly string[] LoaderLeftovers = { @"BepInEx\LogOutput.log" };

        // What the release ZIPs up to 0.34 put into the game folder, for an installation made by hand (no list of files).
        private static readonly string[] HandInstalledFiles =
        {
            "winhttp.dll", "doorstop_config.ini", ".doorstop_version",
            "DISCLAIMER.md", "INSTALL.md", "THIRD-PARTY-NOTICES.md",
            @"Shipbreaker_Data\Plugins\x86_64\UnityOpenXR.dll",
            @"Shipbreaker_Data\Plugins\x86_64\openxr_loader.dll",
            @"Shipbreaker_Data\UnitySubsystems\UnityOpenXR\UnitySubsystemsManifest.json",
            @"BepInEx\core\0Harmony.dll", @"BepInEx\core\0Harmony.xml", @"BepInEx\core\0Harmony20.dll",
            @"BepInEx\core\BepInEx.dll", @"BepInEx\core\BepInEx.xml", @"BepInEx\core\BepInEx.Harmony.dll",
            @"BepInEx\core\BepInEx.Harmony.xml", @"BepInEx\core\BepInEx.Preloader.dll", @"BepInEx\core\BepInEx.Preloader.xml",
            @"BepInEx\core\HarmonyXInterop.dll", @"BepInEx\core\Mono.Cecil.dll", @"BepInEx\core\Mono.Cecil.Mdb.dll",
            @"BepInEx\core\Mono.Cecil.Pdb.dll", @"BepInEx\core\Mono.Cecil.Rocks.dll", @"BepInEx\core\MonoMod.RuntimeDetour.dll",
            @"BepInEx\core\MonoMod.RuntimeDetour.xml", @"BepInEx\core\MonoMod.Utils.dll", @"BepInEx\core\MonoMod.Utils.xml",
        };

        public string Game { get; }

        public ModInstaller(string game)
        {
            Game = game;
        }

        private string Full(string rel) => Path.Combine(Game, rel);

        public static bool IsSetting(string rel) => rel.StartsWith(ConfigFolder + "\\", StringComparison.OrdinalIgnoreCase);

        private static bool IsUserContent(string rel) =>
            IsSetting(rel) || rel.Equals(PosterFolder, StringComparison.OrdinalIgnoreCase)
            || rel.StartsWith(PosterFolder + "\\", StringComparison.OrdinalIgnoreCase);

        private static bool IsLoader(string rel) =>
            LoaderFiles.Any(f => f.Equals(rel, StringComparison.OrdinalIgnoreCase))
            || LoaderFolders.Any(f => rel.StartsWith(f + "\\", StringComparison.OrdinalIgnoreCase));

        public static bool GameRunning() => Process.GetProcessesByName(Path.GetFileNameWithoutExtension(LauncherConfig.GameExe)).Length > 0;

        public InstallStatus Status()
        {
            var manifest = ReadManifest();
            var installed = File.Exists(Full(PluginDll));
            var status = new InstallStatus
            {
                Installed = installed,
                ByLauncher = installed && manifest != null,
                DeveloperBuild = File.Exists(Full(DeveloperDll)),
                OtherMods = OtherBepInExMods(),
                LeftoverBackup = Directory.Exists(Full(FileTransaction.BackupFolderName)),
            };
            if (installed)
            {
                status.Version = ModVersion.Find(manifest?.Version);
                if (status.Version == null)
                {
                    try { status.Version = ModVersion.Find(FileVersionInfo.GetVersionInfo(Full(PluginDll)).FileVersion); }
                    catch (Exception) { }
                }
            }
            return status;
        }

        // Anything in BepInEx's plugin, patcher or script folders that is not this mod.
        public bool OtherBepInExMods()
        {
            bool Any(string rel, Func<string, bool> ours)
            {
                var dir = Full(rel);
                return Directory.Exists(dir) && Directory.EnumerateFileSystemEntries(dir).Any(e => !ours(Path.GetFileName(e)));
            }
            return Any(@"BepInEx\plugins", n => n.Equals("ShipbreakerVR", StringComparison.OrdinalIgnoreCase))
                || Any(@"BepInEx\patchers", n => false)
                || Any(@"BepInEx\scripts", n => false);
        }

        private InstallManifest ReadManifest()
        {
            var file = Full(ManifestFile);
            if (!File.Exists(file)) return null;
            try
            {
                using (var stream = File.OpenRead(file))
                    return (InstallManifest)new DataContractJsonSerializer(typeof(InstallManifest)).ReadObject(stream);
            }
            catch (Exception) { return null; }
        }

        private void WriteManifest(InstallManifest manifest)
        {
            using (var stream = File.Create(Full(ManifestFile)))
            using (var writer = JsonReaderWriterFactory.CreateJsonWriter(stream, System.Text.Encoding.UTF8, true, true))
                new DataContractJsonSerializer(typeof(InstallManifest)).WriteObject(writer, manifest);
        }

        private void EnsureGameClosed()
        {
            if (GameRunning())
                throw new LauncherException(Loc.T("Hardspace: Shipbreaker läuft noch. Bitte erst das Spiel beenden.",
                    "Hardspace: Shipbreaker is still running. Please quit the game first."));
        }

        // --- Release ZIP ---

        // The ZIP's files, relative to the game folder. Older ZIPs put everything into one top folder
        // (ShipbreakerVR-0.23.0\...); that folder is left out.
        internal static List<(ZipArchiveEntry entry, string rel)> ReleaseEntries(ZipArchive zip)
        {
            var files = zip.Entries.Where(e => e.FullName.Length > 0 && !e.FullName.EndsWith("/") && !e.FullName.EndsWith("\\")).ToList();
            var names = files.Select(e => e.FullName.Replace('/', '\\')).ToList();
            var prefix = "";
            if (!names.Any(n => n.StartsWith(@"BepInEx\", StringComparison.OrdinalIgnoreCase)))
            {
                var first = names.FirstOrDefault()?.Split('\\')[0];
                if (first != null && names.All(n => n.StartsWith(first + "\\", StringComparison.OrdinalIgnoreCase))) prefix = first + "\\";
            }
            var result = new List<(ZipArchiveEntry, string)>();
            for (var i = 0; i < files.Count; i++)
            {
                var rel = names[i].Substring(prefix.Length);
                if (rel.Length == 0 || Path.IsPathRooted(rel) || rel.Contains(":") || rel.Split('\\').Any(p => p == ".." || p == "."))
                    throw new LauncherException(Loc.T($"Die ZIP-Datei enthält einen ungültigen Pfad: {names[i]}", $"The ZIP file contains an invalid path: {names[i]}"));
                result.Add((files[i], rel));
            }
            if (!result.Any(r => r.Item2.Equals(PluginDll, StringComparison.OrdinalIgnoreCase)))
                throw new LauncherException(Loc.T("Das ist keine ShipbreakerVR-Release-ZIP (ShipbreakerVR.dll fehlt).",
                    "This is not a ShipbreakerVR release ZIP (ShipbreakerVR.dll is missing)."));
            return result;
        }

        // --- Install / update ---

        public void Install(string zipPath, string version, string source, IProgress<string> log)
        {
            EnsureGameClosed();
            using (var zip = ZipFile.OpenRead(zipPath))
            {
                var entries = ReleaseEntries(zip);
                var tx = new FileTransaction(Game);
                try
                {
                    if (File.Exists(Full(PluginDll)) || File.Exists(Full(ManifestFile)))
                    {
                        log?.Report(Loc.T("Entferne die alte Version …", "Removing the old version …"));
                        RemoveFiles(tx, removeSettings: false, log);
                    }
                    log?.Report(Loc.T($"Installiere {entries.Count} Dateien …", $"Installing {entries.Count} files …"));
                    var manifest = new InstallManifest { Source = source, InstalledAt = DateTime.Now.ToString("s") };
                    foreach (var (entry, rel) in entries)
                    {
                        if (IsSetting(rel) && File.Exists(Full(rel))) continue; // never overwrite the player's settings
                        if (!IsSetting(rel) && IsUserContent(rel)) continue; // nor the own posters
                        tx.BeforeWrite(rel);
                        entry.ExtractToFile(Full(rel), false);
                        manifest.Files.Add(rel);
                    }
                    manifest.Version = version ?? Status().Version?.ToString() ?? "?";
                    tx.BeforeWrite(ManifestFile);
                    WriteManifest(manifest);
                    tx.Commit();
                    log?.Report(Loc.T($"ShipbreakerVR {manifest.Version} ist installiert.", $"ShipbreakerVR {manifest.Version} is installed."));
                }
                catch (Exception)
                {
                    log?.Report(Loc.T("Fehler – stelle den vorherigen Zustand wieder her …", "Error – restoring the previous state …"));
                    tx.Rollback();
                    throw;
                }
            }
        }

        // --- Uninstall ---

        public void Uninstall(bool removeSettings, IProgress<string> log)
        {
            EnsureGameClosed();
            var tx = new FileTransaction(Game);
            try
            {
                RemoveFiles(tx, removeSettings, log);
                tx.Commit();
                log?.Report(Loc.T("ShipbreakerVR ist entfernt.", "ShipbreakerVR has been removed."));
            }
            catch (Exception)
            {
                log?.Report(Loc.T("Fehler – stelle den vorherigen Zustand wieder her …", "Error – restoring the previous state …"));
                tx.Rollback();
                throw;
            }
        }

        private void RemoveFiles(FileTransaction tx, bool removeSettings, IProgress<string> log)
        {
            var manifest = ReadManifest();
            var keepLoader = OtherBepInExMods();
            if (keepLoader)
                log?.Report(Loc.T("Andere BepInEx-Mods gefunden: BepInEx selbst bleibt installiert.", "Other BepInEx mods found: BepInEx itself stays installed."));

            var files = new List<string>(manifest?.Files ?? HandInstalledFiles.ToList());
            if (manifest == null && Directory.Exists(Full("images")))
                files.AddRange(Directory.GetFiles(Full("images"), "*.svg").Select(f => @"images\" + Path.GetFileName(f)));

            var touched = new List<string>();
            foreach (var rel in files.Distinct(StringComparer.OrdinalIgnoreCase))
            {
                if (IsUserContent(rel)) continue;
                if (keepLoader && IsLoader(rel)) continue;
                if (ModFolders.Any(f => rel.StartsWith(f + "\\", StringComparison.OrdinalIgnoreCase))) continue; // goes with its folder
                tx.RemoveFile(rel);
                touched.Add(rel);
            }
            foreach (var folder in ModFolders)
            {
                tx.RemoveFolder(folder);
                touched.Add(folder);
            }
            if (!keepLoader)
            {
                foreach (var folder in LoaderFolders) { tx.RemoveFolder(folder); touched.Add(folder); }
                foreach (var file in LoaderLeftovers) { tx.RemoveFile(file); touched.Add(file); }
            }
            if (removeSettings)
            {
                var cfg = Path.Combine(ConfigFolder, LauncherConfig.ConfigFile);
                tx.RemoveFile(cfg);
                touched.Add(cfg);
                log?.Report(Loc.T("Die Einstellungen der Mod werden mit entfernt.", "The mod's settings are removed too."));
            }
            tx.RemoveFile(ManifestFile);

            foreach (var rel in touched) FileOps.DeleteEmptyParents(Full(rel), Game);
        }
    }
}
