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
    //
    // Safety comes first (Raik, 2026-12-19: "there must be no way to delete a Windows system file by accident", and
    // nothing other mods use). Which paths may be touched at all is decided in one place, GamePaths, and enforced by
    // FileTransaction for every single step: only the mod's own places inside the game folder, never through a link.
    // A release ZIP with a file anywhere else is refused before anything changes; entries of the installation record
    // that name anything else are passed over; a BepInEx that was there before or that other mods use is neither
    // replaced nor removed.
    internal sealed class ModInstaller
    {
        public const string PluginFolder = GamePaths.PluginFolder;
        public const string PluginDll = PluginFolder + @"\ShipbreakerVR.dll";
        public const string PosterFolder = GamePaths.PosterFolder;
        public const string ConfigFolder = GamePaths.ConfigFolder;
        public const string DeveloperDll = @"BepInEx\scripts\ShipbreakerVR.dll";

        // Folders that belong to the mod alone and go as a whole.
        private static readonly string[] ModFolders = { PluginFolder, GamePaths.OpenXrFolder };

        // BepInEx's loader: stays when other BepInEx mods are installed.
        private static readonly string[] LoaderFolders = { GamePaths.CoreFolder, GamePaths.CacheFolder };
        private static readonly string[] LoaderLeftovers = { GamePaths.BepInExLog };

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

        private static readonly string[] HandInstalledImages = { "body", "charges", "cutter", "flying", "grapple", "hands", "menus", "station", "tools" };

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

        private static bool IsLoader(string rel) => GamePaths.PlaceOf(rel) == Place.Loader;

        public static bool GameRunning() => Process.GetProcessesByName(Path.GetFileNameWithoutExtension(LauncherConfig.GameExe)).Length > 0;

        // The installation record, with only the entries that name one of the mod's places: the file lies in the game
        // folder, where anything can write. An entry with a drive, "..", or a path of the game or another mod is
        // dropped here and so never removed (FileTransaction would refuse it too). `dropped`: how many.
        private InstallRecord ReadRecord(out int dropped)
        {
            dropped = 0;
            var record = InstallRecord.Read(Game);
            if (record == null) return null;
            var kept = new List<InstalledFile>();
            foreach (var file in record.Files)
            {
                var clean = file != null ? GamePaths.Clean(file.Path) : null;
                if (clean == null || GamePaths.PlaceOf(clean) == Place.None)
                {
                    dropped++;
                    continue;
                }
                file.Path = clean;
                kept.Add(file);
            }
            record.Files = kept;
            return record;
        }

        public InstallStatus Status()
        {
            var record = ReadRecord(out _);
            var installed = File.Exists(Full(PluginDll)) || record != null;
            var status = new InstallStatus
            {
                Installed = installed,
                ByLauncher = record != null,
                DeveloperBuild = File.Exists(Full(DeveloperDll)),
                OtherMods = OtherBepInExMods(),
                LeftoverBackup = FileTransaction.Interrupted(Game),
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
                var rel = GamePaths.Clean(names[i].Substring(prefix.Length));
                if (rel == null)
                    throw new LauncherException(Loc.T($"Die ZIP-Datei enthält einen ungültigen Pfad: {names[i]}", $"The ZIP file contains an invalid path: {names[i]}"));
                // Only the places a release has: a ZIP that would put a file anywhere else (the game's own files, another
                // mod's folder) is not installed at all. Posters and the record are in no release and are passed over.
                if (GamePaths.PlaceOf(rel) == Place.None && !GamePaths.IsPoster(rel))
                    throw new LauncherException(Loc.T(
                        $"Die ZIP-Datei enthält eine Datei, die nicht zu einer ShipbreakerVR-Release gehört: {rel}\nSie wird nicht installiert. Ist es eine neuere Release, bitte zuerst den Launcher aktualisieren.",
                        $"The ZIP file contains a file that does not belong to a ShipbreakerVR release: {rel}\nIt is not installed. If it is a newer release, please update the launcher first."));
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
            using (Alone())
            using (var zip = ZipFile.OpenRead(zipPath))
            {
                // Read and checked as a whole before anything in the game folder changes.
                var entries = ReleaseEntries(zip);
                PutBack(log);
                var tx = new FileTransaction(Game);
                try
                {
                    var previous = ReadRecord(out var dropped);
                    if (dropped > 0) log?.Report(Loc.T($"{dropped} Einträge der Installationsdokumentation nennen keinen Ort der Mod und werden übergangen.",
                        $"{dropped} entries of the installation record name no place of the mod and are passed over."));
                    // BepInEx that is not the mod's alone (it was there before, or other mods use it) stays as it is:
                    // its files are not replaced by the ZIP's, only missing ones are added.
                    var sharedLoader = OtherBepInExMods() || BepInExBefore(previous);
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
                        RemoveFiles(tx, removeSettings: false, log, previous, sharedLoader);
                    }
                    log?.Report(Loc.T($"Installiere {entries.Count} Dateien …", $"Installing {entries.Count} files …"));
                    var keptLoader = 0;
                    var keptForeign = 0;
                    foreach (var (entry, rel) in entries)
                    {
                        if (IsSetting(rel) && File.Exists(Full(rel))) continue; // never overwrite the player's settings
                        if (!IsSetting(rel) && IsUserContent(rel)) continue; // nor the own posters
                        if (IsRecord(rel)) continue;
                        if (sharedLoader && IsLoader(rel) && File.Exists(Full(rel)))
                        {
                            // Someone else's, or shared: left as it is. What an earlier record listed stays listed.
                            keptLoader++;
                            var listed = previous?.Files.FirstOrDefault(f => f.Path.Equals(rel, StringComparison.OrdinalIgnoreCase));
                            if (listed != null) record.Files.Add(listed);
                            continue;
                        }
                        // A document or picture of that name that is still there was not the mod's (its own went with
                        // the old version above): someone else's INSTALL.md or images\... stays, unless it is the very
                        // same file. It is then not listed either, so a later removal leaves it too.
                        if (GamePaths.IsDocument(rel) && File.Exists(Full(rel)) && !SameContent(entry, Full(rel)))
                        {
                            keptForeign++;
                            continue;
                        }
                        var target = tx.BeforeWrite(rel);
                        entry.ExtractToFile(target, false);
                        record.Files.Add(new InstalledFile { Path = rel, Size = new FileInfo(target).Length, Sha256 = GitHubReleases.Sha256(target) });
                    }
                    if (keptLoader > 0)
                        log?.Report(Loc.T($"BepInEx war schon da oder wird von anderen Mods benutzt: {keptLoader} seiner Dateien bleiben, wie sie sind.",
                            $"BepInEx was there already or is used by other mods: {keptLoader} of its files stay as they are."));
                    if (keptForeign > 0)
                        log?.Report(Loc.T($"{keptForeign} Dokument(e) oder Bild(er) gleichen Namens lagen schon im Spielordner und gehören nicht zur Mod: Sie bleiben, wie sie sind.",
                            $"{keptForeign} document(s) or picture(s) of the same name were in the game folder already and are not the mod's: they stay as they are."));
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

        // Whether a ZIP entry and a file hold the same bytes.
        private static bool SameContent(ZipArchiveEntry entry, string file)
        {
            if (new FileInfo(file).Length != entry.Length) return false;
            using (var sha = System.Security.Cryptography.SHA256.Create())
            using (var stream = entry.Open())
            {
                var hash = sha.ComputeHash(stream);
                return string.Equals(string.Concat(hash.Select(b => b.ToString("x2"))), GitHubReleases.Sha256(file), StringComparison.OrdinalIgnoreCase);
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
            using (Alone())
            {
                UninstallAlone(removeSettings, log);
            }
        }

        private void UninstallAlone(bool removeSettings, IProgress<string> log)
        {
            PutBack(log);
            var tx = new FileTransaction(Game);
            try
            {
                var record = ReadRecord(out var dropped);
                if (dropped > 0) log?.Report(Loc.T($"{dropped} Einträge der Installationsdokumentation nennen keinen Ort der Mod und werden übergangen.",
                    $"{dropped} entries of the installation record name no place of the mod and are passed over."));
                RemoveFiles(tx, removeSettings, log, record, OtherBepInExMods() || record?.BepInExBefore == true);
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

        // A run that was cut short is put back first, so every change starts from a whole game folder; what finished
        // runs left in the backup folder goes.
        private void PutBack(IProgress<string> log)
        {
            if (!FileTransaction.Interrupted(Game))
            {
                FileTransaction.Sweep(Game);
                return;
            }
            log?.Report(Loc.T("Ein früherer Vorgang wurde unterbrochen – stelle zuerst den Zustand davor wieder her …",
                "An earlier run was interrupted – putting the game folder back as it was before it first …"));
            FileTransaction.Recover(Game);
        }

        // For the window: undoes runs that were cut short. Not while the game runs.
        public int Recover()
        {
            EnsureGameClosed();
            using (Alone()) return FileTransaction.Recover(Game);
        }

        // One launcher at a time changes a game folder: a second window (or a second launcher) must not undo or cross
        // what the first is doing. Held for the length of one change, on the thread that does it.
        private sealed class Turn : IDisposable
        {
            private System.Threading.Mutex mutex;
            public Turn(System.Threading.Mutex mutex) => this.mutex = mutex;
            public void Dispose()
            {
                if (mutex == null) return;
                mutex.ReleaseMutex();
                mutex.Dispose();
                mutex = null;
            }
        }

        private IDisposable Alone()
        {
            string name;
            using (var sha = System.Security.Cryptography.SHA256.Create())
                name = @"Local\ShipbreakerVR-Launcher-" + string.Concat(sha.ComputeHash(System.Text.Encoding.UTF8.GetBytes(Path.GetFullPath(Game).TrimEnd('\\').ToUpperInvariant())).Take(12).Select(b => b.ToString("x2")));
            var mutex = new System.Threading.Mutex(false, name);
            bool mine;
            try { mine = mutex.WaitOne(0); }
            catch (System.Threading.AbandonedMutexException) { mine = true; } // its last owner ended without letting go
            if (mine) return new Turn(mutex);
            mutex.Dispose();
            throw new LauncherException(Loc.T("Ein anderes Launcher-Fenster ändert gerade diesen Spielordner. Bitte warten, bis es fertig ist.",
                "Another launcher window is changing this game folder right now. Please wait until it has finished."));
        }

        // Removes the mod's files: those the record lists (only the mod's places, see ReadRecord) or, for an installation
        // made by hand, those the releases up to 0.34 had; then the mod's own folders. keepLoader: BepInEx is not the
        // mod's alone and stays.
        private void RemoveFiles(FileTransaction tx, bool removeSettings, IProgress<string> log, InstallRecord record, bool keepLoader)
        {
            if (keepLoader)
                log?.Report(Loc.T("BepInEx bleibt installiert (andere BepInEx-Mods, oder es war schon vor der Mod da).",
                    "BepInEx stays installed (other BepInEx mods, or it was there before the mod)."));

            var files = record?.Files.Select(f => f.Path).ToList() ?? HandInstalledFiles.ToList();
            // The pictures of INSTALL.md, by the names the releases had: not every picture someone keeps in "images".
            if (record == null) files.AddRange(HandInstalledImages.Select(name => $@"images\{name}.svg"));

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
