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
        // Files of the installation record that are missing or have another size: a reinstall repairs them.
        public List<string> ChangedFiles { get; set; } = new List<string>();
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

        private static bool IsRecord(string rel) =>
            rel.Equals(InstallRecord.JsonFile, StringComparison.OrdinalIgnoreCase) || rel.Equals(InstallRecord.TextFile, StringComparison.OrdinalIgnoreCase);

        private string VersionOfDll()
        {
            try { return ModVersion.Find(FileVersionInfo.GetVersionInfo(Full(PluginDll)).FileVersion)?.ToString(); }
            catch (Exception) { return null; }
        }

        private static bool IsLoader(string rel) =>
            LoaderFiles.Any(f => f.Equals(rel, StringComparison.OrdinalIgnoreCase))
            || LoaderFolders.Any(f => rel.StartsWith(f + "\\", StringComparison.OrdinalIgnoreCase));

        public static bool GameRunning() => Process.GetProcessesByName(Path.GetFileNameWithoutExtension(LauncherConfig.GameExe)).Length > 0;

        public InstallStatus Status()
        {
            var record = InstallRecord.Read(Game);
            var installed = File.Exists(Full(PluginDll)) || record != null;
            var status = new InstallStatus
            {
                Installed = installed,
                ByLauncher = record != null,
                DeveloperBuild = File.Exists(Full(DeveloperDll)),
                OtherMods = OtherBepInExMods(),
                LeftoverBackup = Directory.Exists(Full(FileTransaction.BackupFolderName)),
            };
            if (record != null)
                status.ChangedFiles = record.Files
                    .Where(f => !IsSetting(f.Path))
                    .Where(f => { var fi = new FileInfo(Full(f.Path)); return !fi.Exists || fi.Length != f.Size; })
                    .Select(f => f.Path).ToList();
            if (installed)
            {
                status.Version = ModVersion.Find(record?.Version);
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

        // Whether BepInEx was in the game folder before this mod: kept from the record; without one it was there before
        // when the loader is present but the mod is not (another mod brought it).
        private bool BepInExBefore(InstallRecord previous)
        {
            if (previous != null) return previous.BepInExBefore;
            if (File.Exists(Full(PluginDll))) return false; // installed by hand, BepInEx came with the mod's ZIP
            return File.Exists(Full("winhttp.dll")) || Directory.Exists(Full(@"BepInEx\core"));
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
                    var previous = InstallRecord.Read(Game);
                    var record = new InstallRecord
                    {
                        Source = source,
                        InstalledAt = DateTime.Now.ToString("yyyy-MM-dd HH:mm"),
                        LauncherVersion = SelfUpdater.Current?.ToString(),
                        BepInExBefore = BepInExBefore(previous),
                        History = previous?.History ?? new List<string>(),
                    };
                    var oldVersion = previous?.Version ?? (File.Exists(Full(PluginDll)) ? Status().Version?.ToString() : null);
                    if (File.Exists(Full(PluginDll)) || previous != null)
                    {
                        log?.Report(Loc.T("Entferne die alte Version …", "Removing the old version …"));
                        RemoveFiles(tx, removeSettings: false, log, previous);
                    }
                    log?.Report(Loc.T($"Installiere {entries.Count} Dateien …", $"Installing {entries.Count} files …"));
                    foreach (var (entry, rel) in entries)
                    {
                        if (IsSetting(rel) && File.Exists(Full(rel))) continue; // never overwrite the player's settings
                        if (!IsSetting(rel) && IsUserContent(rel)) continue; // nor the own posters
                        if (IsRecord(rel)) continue;
                        tx.BeforeWrite(rel);
                        entry.ExtractToFile(Full(rel), false);
                        record.Files.Add(new InstalledFile { Path = rel, Size = new FileInfo(Full(rel)).Length, Sha256 = GitHubReleases.Sha256(Full(rel)) });
                    }
                    record.Version = version ?? VersionOfDll() ?? "?";
                    var launcher = Loc.T($"Launcher {record.LauncherVersion}", $"launcher {record.LauncherVersion}");
                    record.AddHistory(oldVersion == null
                        ? Loc.T($"{record.Version} installiert ({launcher})", $"installed {record.Version} ({launcher})")
                        : Loc.T($"{oldVersion} → {record.Version} ({launcher})", $"{oldVersion} → {record.Version} ({launcher})"));
                    tx.BeforeWrite(InstallRecord.JsonFile);
                    record.WriteJson(Game);
                    tx.BeforeWrite(InstallRecord.TextFile);
                    record.WriteText(Game, Launcher.PosterFolder.Current(Game));
                    tx.Commit();
                    log?.Report(Loc.T($"ShipbreakerVR {record.Version} ist installiert. Dokumentation: {InstallRecord.TextFile}",
                        $"ShipbreakerVR {record.Version} is installed. Record: {InstallRecord.TextFile}"));
                }
                catch (Exception)
                {
                    log?.Report(Loc.T("Fehler – stelle den vorherigen Zustand wieder her …", "Error – restoring the previous state …"));
                    tx.Rollback();
                    throw;
                }
            }
        }

        // Writes the readable record again, e.g. after the poster folder moved.
        public void RefreshRecordText()
        {
            var record = InstallRecord.Read(Game);
            if (record != null) record.WriteText(Game, Launcher.PosterFolder.Current(Game));
        }

        // --- Uninstall ---

        public void Uninstall(bool removeSettings, IProgress<string> log)
        {
            EnsureGameClosed();
            var tx = new FileTransaction(Game);
            try
            {
                RemoveFiles(tx, removeSettings, log, InstallRecord.Read(Game));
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

        private void RemoveFiles(FileTransaction tx, bool removeSettings, IProgress<string> log, InstallRecord record)
        {
            var keepLoader = OtherBepInExMods() || record?.BepInExBefore == true;
            if (keepLoader)
                log?.Report(Loc.T("BepInEx bleibt installiert (andere BepInEx-Mods, oder es war schon vor der Mod da).",
                    "BepInEx stays installed (other BepInEx mods, or it was there before the mod)."));

            var files = record?.Files.Select(f => f.Path).ToList() ?? HandInstalledFiles.ToList();
            if (record == null && Directory.Exists(Full("images")))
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
            tx.RemoveFile(InstallRecord.JsonFile);
            tx.RemoveFile(InstallRecord.TextFile);
            touched.Add(InstallRecord.JsonFile);

            foreach (var rel in touched) FileOps.DeleteEmptyParents(Full(rel), Game);
        }
    }
}
