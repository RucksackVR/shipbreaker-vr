using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using Xunit;

namespace ShipbreakerVR.Launcher.Tests
{
    public class VersionTests
    {
        [Theory]
        [InlineData("alpha-v0.33.0", "0.33.0")]
        [InlineData("ShipbreakerVR-0.34.1.zip", "0.34.1")]
        [InlineData("launcher-v1.2.0", "1.2.0")]
        [InlineData("0.34.1.0", "0.34.1")]
        [InlineData("ShipbreakerVR-0.35.0-test.zip", "0.35.0-test")]
        public void FindsVersions(string text, string expected) => Assert.Equal(expected, ModVersion.Find(text).ToString());

        [Fact]
        public void Orders()
        {
            Assert.True(ModVersion.Find("0.34.10") > ModVersion.Find("0.34.9"));
            Assert.True(ModVersion.Find("0.35.0") > ModVersion.Find("0.35.0-test"));
            Assert.True(ModVersion.Find("0.35.0-test") > ModVersion.Find("0.34.1"));
            Assert.True(ModVersion.Find("0.34.1").Same(ModVersion.Find("0.34.1.0")));
            Assert.Null(ModVersion.Find("no version"));
        }
    }

    public class ReleaseListTests
    {
        private const string Json = @"[
 {""tag_name"":""launcher-v0.2.0"",""name"":""Launcher"",""html_url"":""https://x/l"",""draft"":false,""prerelease"":false,
  ""assets"":[{""name"":""ShipbreakerVR-Launcher.exe"",""browser_download_url"":""https://x/l.exe"",""size"":5,""digest"":null}]},
 {""tag_name"":""alpha-v0.34.1"",""name"":""0.34.1"",""html_url"":""https://x/1"",""draft"":false,""prerelease"":true,
  ""assets"":[{""name"":""ShipbreakerVR-0.34.1.zip"",""browser_download_url"":""https://x/1.zip"",""size"":10,""digest"":""sha256:ab""},
             {""name"":""ShipbreakerVR-Launcher.exe"",""browser_download_url"":""https://x/1.exe"",""size"":5}]},
 {""tag_name"":""alpha-v0.33.0"",""name"":""0.33.0"",""html_url"":""https://x/0"",""draft"":false,""prerelease"":false,""unknown"":{""a"":1},
  ""assets"":[{""name"":""ShipbreakerVR-0.33.0.zip"",""browser_download_url"":""https://x/0.zip"",""size"":10}, {""name"":""notes.md"",""browser_download_url"":""https://x/n"",""size"":1}]},
 {""tag_name"":""alpha-v0.36.0"",""draft"":true,""prerelease"":false,""assets"":[{""name"":""ShipbreakerVR-0.36.0.zip"",""browser_download_url"":""https://x/d"",""size"":1}]}
]";

        [Fact]
        public void SplitsModAndLauncherAndSkipsDrafts()
        {
            var releases = GitHubReleases.Parse(Encoding.UTF8.GetBytes(Json));
            Assert.Equal(3, releases.Count);
            var mod = GitHubReleases.ModFiles(releases);
            Assert.Equal(new[] { "0.34.1", "0.33.0" }, mod.Select(m => m.Version.ToString()));
            Assert.True(mod[0].Prerelease);
            Assert.Equal("sha256:ab", mod[0].Asset.Digest);
            // Only a release tagged launcher-v... is a launcher release: the exe attached to alpha-v0.34.1 is not "launcher 0.34.1".
            var launcher = GitHubReleases.LauncherFiles(releases);
            Assert.Equal("0.2.0", Assert.Single(launcher).Version.ToString());
        }

        [Theory]
        [InlineData("0.34.0: Bodytracking", "Bodytracking")]
        [InlineData("a0.32.1: Video killed the radio star. But not the radio.", "Video killed the radio star. But not the radio.")]
        [InlineData("0.31.5: I can wire anything directly into anything! I'm the Professor! ", "I can wire anything directly into anything! I'm the Professor!")]
        [InlineData("alpha-v0.29.1: We cant stop here", "We cant stop here")]
        [InlineData("alpha-v0.27.0-rc2", "")]
        [InlineData("v0.6.1", "")]
        [InlineData("0.35.0 \u2013 Magnetstiefel", "Magnetstiefel")]
        [InlineData("Launcher", "Launcher")]
        [InlineData(null, "")]
        public void TakesTheTitleOutOfTheReleaseName(string name, string title) => Assert.Equal(title, GitHubReleases.TitleOf(name));
    }

    public class StoreTests
    {
        [Fact]
        public void ReadsSteamLibraries()
        {
            var vdf = "\"libraryfolders\"\n{\n\t\"0\"\n\t{\n\t\t\"path\"\t\t\"C:\\\\Program Files (x86)\\\\Steam\"\n\t}\n\t\"1\"\n\t{\n\t\t\"path\"\t\t\"G:\\\\SteamLibrary\"\n\t}\n}";
            Assert.Equal(new[] { @"C:\Program Files (x86)\Steam", @"G:\SteamLibrary" }, GameLocator.SteamLibraries(vdf).ToArray());
            var old = "\"LibraryFolders\"\n{\n\t\"TimeNextStatsReport\"\t\t\"123\"\n\t\"1\"\t\t\"D:\\\\Games\\\\Steam\"\n}";
            Assert.Equal(new[] { @"D:\Games\Steam" }, GameLocator.SteamLibraries(old).ToArray());
            Assert.Equal("Hardspace Shipbreaker", GameLocator.VdfValue("\"AppState\"\n{\n\t\"installdir\"\t\t\"Hardspace Shipbreaker\"\n}", "installdir"));
        }

        [Fact]
        public void ReadsEpicManifest()
        {
            Assert.Equal(@"D:\Epic\HardspaceShipbreaker", GameLocator.EpicInstallLocation("{\"DisplayName\": \"Hardspace: Shipbreaker\", \"InstallLocation\": \"D:\\\\Epic\\\\HardspaceShipbreaker\"}"));
            Assert.Null(GameLocator.EpicInstallLocation("{\"DisplayName\": \"Other\", \"InstallLocation\": \"D:\\\\x\"}"));
        }
    }

    // Installs into a made-up game folder: Shipbreaker.exe and Shipbreaker_Data\Managed, plus whatever a test adds.
    public sealed class InstallTests : IDisposable
    {
        private readonly string root = Path.Combine(Path.GetTempPath(), "sbvr-launcher-test-" + Guid.NewGuid().ToString("N"));
        private readonly string game;

        public InstallTests()
        {
            game = Path.Combine(root, "Hardspace Shipbreaker");
            Directory.CreateDirectory(Path.Combine(game, @"Shipbreaker_Data\Managed"));
            File.WriteAllText(Path.Combine(game, "Shipbreaker.exe"), "game");
            File.WriteAllText(Path.Combine(game, @"Shipbreaker_Data\Plugins.keep"), "game");
            Directory.CreateDirectory(Path.Combine(game, @"Shipbreaker_Data\Plugins\x86_64"));
            File.WriteAllText(Path.Combine(game, @"Shipbreaker_Data\Plugins\x86_64\steam_api64.dll"), "game");
        }

        public void Dispose()
        {
            try { FileOps.DeleteTree(root); } catch (Exception) { }
        }

        private string P(string rel) => Path.Combine(game, rel);

        // A release ZIP like build-release.sh makes, with the plugin text standing for its version.
        private string Zip(string version, bool topFolder = false, params string[] extra)
        {
            var zip = Path.Combine(root, $"ShipbreakerVR-{version}.zip");
            var files = new List<string>
            {
                "winhttp.dll", "doorstop_config.ini", ".doorstop_version", "INSTALL.md", @"images\hands.svg",
                @"BepInEx\core\BepInEx.dll", @"BepInEx\core\0Harmony.dll",
                @"BepInEx\plugins\ShipbreakerVR\ShipbreakerVR.dll", @"BepInEx\plugins\ShipbreakerVR\AssetBundles\xrmanager",
                @"Shipbreaker_Data\Plugins\x86_64\openxr_loader.dll", @"Shipbreaker_Data\UnitySubsystems\UnityOpenXR\UnitySubsystemsManifest.json",
            };
            files.AddRange(extra);
            if (File.Exists(zip)) File.Delete(zip);
            using (var archive = ZipFile.Open(zip, ZipArchiveMode.Create))
                foreach (var f in files)
                {
                    var entry = archive.CreateEntry((topFolder ? $"ShipbreakerVR-{version}/" : "") + f.Replace('\\', '/'));
                    using (var w = new StreamWriter(entry.Open())) w.Write(f + " " + version);
                }
            return zip;
        }

        private void UserFiles()
        {
            Directory.CreateDirectory(P(@"BepInEx\config"));
            File.WriteAllText(P(@"BepInEx\config\de.marczahn.shipbreakervr.cfg"), "mine");
            File.WriteAllText(P(@"BepInEx\config\BepInEx.cfg"), "mine");
            Directory.CreateDirectory(P(@"BepInEx\ShipbreakerVR-Poster"));
            File.WriteAllText(P(@"BepInEx\ShipbreakerVR-Poster\cat.png"), "picture");
        }

        [Fact]
        public void InstallsUpdatesAndRemovesKeepingTheSettingsAndPosters()
        {
            var installer = new ModInstaller(game);
            installer.Install(Zip("0.34.0"), "0.34.0", "test", null);
            UserFiles();
            Assert.True(installer.Status().Installed);
            Assert.Equal("0.34.0", installer.Status().Version.ToString());
            Assert.True(installer.Status().ByLauncher);

            // An update drops files the new version no longer has.
            File.WriteAllText(P(@"BepInEx\plugins\ShipbreakerVR\Leftover.dll"), "old");
            installer.Install(Zip("0.35.0", false, @"BepInEx\plugins\ShipbreakerVR\Cutter\Cutter-Farbe.png", @"BepInEx\config\de.marczahn.shipbreakervr.cfg"), "0.35.0", "test", null);
            Assert.Equal("0.35.0", installer.Status().Version.ToString());
            Assert.Equal(@"BepInEx\plugins\ShipbreakerVR\ShipbreakerVR.dll 0.35.0", File.ReadAllText(P(ModInstaller.PluginDll)));
            Assert.False(File.Exists(P(@"BepInEx\plugins\ShipbreakerVR\Leftover.dll")));
            Assert.True(File.Exists(P(@"BepInEx\plugins\ShipbreakerVR\Cutter\Cutter-Farbe.png")));
            Assert.Equal("mine", File.ReadAllText(P(@"BepInEx\config\de.marczahn.shipbreakervr.cfg"))); // not overwritten
            Assert.True(File.Exists(P(@"BepInEx\ShipbreakerVR-Poster\cat.png")));

            installer.Uninstall(false, null);
            Assert.False(installer.Status().Installed);
            foreach (var gone in new[] { "winhttp.dll", "doorstop_config.ini", ".doorstop_version", "INSTALL.md", @"images", @"BepInEx\core",
                         @"BepInEx\plugins", @"Shipbreaker_Data\Plugins\x86_64\openxr_loader.dll", @"Shipbreaker_Data\UnitySubsystems", InstallRecord.JsonFile })
                Assert.False(File.Exists(P(gone)) || Directory.Exists(P(gone)), gone);
            Assert.Equal("mine", File.ReadAllText(P(@"BepInEx\config\de.marczahn.shipbreakervr.cfg")));
            Assert.True(File.Exists(P(@"BepInEx\ShipbreakerVR-Poster\cat.png")));
            Assert.True(File.Exists(P(@"Shipbreaker_Data\Plugins\x86_64\steam_api64.dll"))); // the game's own files stay
            Assert.True(File.Exists(P("Shipbreaker.exe")));
            Assert.False(Directory.Exists(P(FileTransaction.BackupFolderName)));
        }

        [Fact]
        public void RemovesTheSettingsOnlyWhenAsked()
        {
            var installer = new ModInstaller(game);
            installer.Install(Zip("0.34.0"), "0.34.0", "test", null);
            UserFiles();
            installer.Uninstall(true, null);
            Assert.False(File.Exists(P(@"BepInEx\config\de.marczahn.shipbreakervr.cfg")));
            Assert.True(File.Exists(P(@"BepInEx\config\BepInEx.cfg")));
            Assert.True(File.Exists(P(@"BepInEx\ShipbreakerVR-Poster\cat.png")));
        }

        [Fact]
        public void KeepsBepInExForOtherMods()
        {
            var installer = new ModInstaller(game);
            installer.Install(Zip("0.34.0"), "0.34.0", "test", null);
            Directory.CreateDirectory(P(@"BepInEx\plugins\OtherMod"));
            File.WriteAllText(P(@"BepInEx\plugins\OtherMod\Other.dll"), "other");
            Assert.True(installer.Status().OtherMods);
            installer.Uninstall(false, null);
            Assert.True(File.Exists(P("winhttp.dll")));
            Assert.True(File.Exists(P(@"BepInEx\core\BepInEx.dll")));
            Assert.True(File.Exists(P(@"BepInEx\plugins\OtherMod\Other.dll")));
            Assert.False(Directory.Exists(P(ModInstaller.PluginFolder)));
            Assert.False(File.Exists(P(@"Shipbreaker_Data\Plugins\x86_64\openxr_loader.dll")));
        }

        [Fact]
        public void RemovesAnInstallationMadeByHand()
        {
            // Unpacked by hand, with a top folder like the oldest ZIPs, and files of an older release in the plugin folder.
            var zip = Zip("0.23.0", true);
            using (var archive = ZipFile.OpenRead(zip))
                foreach (var e in archive.Entries)
                {
                    var target = P(e.FullName.Substring("ShipbreakerVR-0.23.0/".Length).Replace('/', '\\'));
                    Directory.CreateDirectory(Path.GetDirectoryName(target));
                    e.ExtractToFile(target);
                }
            File.WriteAllText(P(@"BepInEx\plugins\ShipbreakerVR\LICENSE-ShipbreakerVr.txt"), "old");
            UserFiles();
            var installer = new ModInstaller(game);
            Assert.True(installer.Status().Installed);
            Assert.False(installer.Status().ByLauncher);
            installer.Uninstall(false, null);
            Assert.False(Directory.Exists(P(ModInstaller.PluginFolder)));
            Assert.False(File.Exists(P("winhttp.dll")));
            Assert.False(Directory.Exists(P("images")));
            Assert.True(File.Exists(P(@"BepInEx\config\de.marczahn.shipbreakervr.cfg")));
        }

        [Fact]
        public void InstallsAZipWithATopFolder()
        {
            var installer = new ModInstaller(game);
            installer.Install(Zip("0.23.0", true), null, "test", null);
            Assert.True(File.Exists(P(ModInstaller.PluginDll)));
            Assert.True(File.Exists(P("winhttp.dll")));
        }

        [Fact]
        public void TheRecordInTheGameFolderIsEnoughForANewLauncher()
        {
            new ModInstaller(game).Install(Zip("0.34.0"), "0.34.0", "test", null);
            new ModInstaller(game).Install(Zip("0.35.0"), "0.35.0", "test", null);

            // A fresh launcher knows nothing but the game folder.
            var fresh = new ModInstaller(game);
            var status = fresh.Status();
            Assert.True(status.ByLauncher);
            Assert.Equal("0.35.0", status.Version.ToString());
            Assert.Empty(status.ChangedFiles);

            var record = InstallRecord.Read(game);
            Assert.Equal(11, record.Files.Count);
            Assert.All(record.Files, f => Assert.Equal(64, f.Sha256.Length));
            Assert.Equal(2, record.History.Count);
            Assert.Contains("0.34.0", record.History[1]);
            Assert.Contains("0.35.0", record.History[1]);

            var text = File.ReadAllText(P(InstallRecord.TextFile));
            Assert.Contains("0.35.0", text);
            Assert.Contains(@"BepInEx\plugins\ShipbreakerVR\ShipbreakerVR.dll", text);
            Assert.Contains(record.Files[0].Sha256, text);

            fresh.Uninstall(false, null);
            Assert.False(File.Exists(P(InstallRecord.TextFile)));
            Assert.False(File.Exists(P(InstallRecord.JsonFile)));
            Assert.False(Directory.Exists(P("BepInEx")));
        }

        [Fact]
        public void FindsMissingFilesAndAReinstallRepairsThem()
        {
            var installer = new ModInstaller(game);
            installer.Install(Zip("0.34.0"), "0.34.0", "test", null);
            File.Delete(P(@"Shipbreaker_Data\Plugins\x86_64\openxr_loader.dll"));
            File.WriteAllText(P(@"BepInEx\plugins\ShipbreakerVR\AssetBundles\xrmanager"), "changed and longer than before");
            Assert.Equal(2, installer.Status().ChangedFiles.Count);
            installer.Install(Zip("0.34.0"), "0.34.0", "test", null);
            Assert.Empty(installer.Status().ChangedFiles);
        }

        [Fact]
        public void KeepsABepInExThatWasThereBefore()
        {
            // BepInEx from another mod, whose plugin is gone by now.
            File.WriteAllText(P("winhttp.dll"), "other bepinex");
            Directory.CreateDirectory(P(@"BepInEx\core"));
            File.WriteAllText(P(@"BepInEx\core\BepInEx.dll"), "other bepinex");
            var installer = new ModInstaller(game);
            installer.Install(Zip("0.34.0"), "0.34.0", "test", null);
            Assert.True(InstallRecord.Read(game).BepInExBefore);
            // Someone else's BepInEx is not replaced by the ZIP's; what it lacks is added.
            Assert.Equal("other bepinex", File.ReadAllText(P("winhttp.dll")));
            Assert.Equal("other bepinex", File.ReadAllText(P(@"BepInEx\core\BepInEx.dll")));
            Assert.True(File.Exists(P(@"BepInEx\core\0Harmony.dll")));
            installer.Install(Zip("0.35.0"), "0.35.0", "test", null);
            Assert.True(InstallRecord.Read(game).BepInExBefore); // carried along by updates
            Assert.Equal("other bepinex", File.ReadAllText(P("winhttp.dll")));
            Assert.Equal("other bepinex", File.ReadAllText(P(@"BepInEx\core\BepInEx.dll")));
            installer.Uninstall(false, null);
            Assert.True(File.Exists(P("winhttp.dll")));
            Assert.True(File.Exists(P(@"BepInEx\core\BepInEx.dll")));
            Assert.False(Directory.Exists(P(ModInstaller.PluginFolder)));
        }

        [Fact]
        public void InstallsADefaultConfigOnlyWhenThereIsNone()
        {
            var installer = new ModInstaller(game);
            installer.Install(Zip("0.34.0", false, @"BepInEx\config\BepInEx.cfg"), "0.34.0", "test", null);
            Assert.Equal(@"BepInEx\config\BepInEx.cfg 0.34.0", File.ReadAllText(P(@"BepInEx\config\BepInEx.cfg")));
            File.WriteAllText(P(@"BepInEx\config\BepInEx.cfg"), "mine");
            installer.Install(Zip("0.35.0", false, @"BepInEx\config\BepInEx.cfg"), "0.35.0", "test", null);
            Assert.Equal("mine", File.ReadAllText(P(@"BepInEx\config\BepInEx.cfg")));
            installer.Uninstall(false, null);
            Assert.Equal("mine", File.ReadAllText(P(@"BepInEx\config\BepInEx.cfg")));
        }

        [Fact]
        public void RefusesOtherZips()
        {
            var zip = Path.Combine(root, "other.zip");
            using (var archive = ZipFile.Open(zip, ZipArchiveMode.Create)) archive.CreateEntry("readme.txt");
            Assert.Throws<LauncherException>(() => new ModInstaller(game).Install(zip, "1.0.0", "test", null));

            var evil = Path.Combine(root, "evil.zip");
            using (var archive = ZipFile.Open(evil, ZipArchiveMode.Create))
            {
                archive.CreateEntry("BepInEx/plugins/ShipbreakerVR/ShipbreakerVR.dll");
                archive.CreateEntry("../outside.txt");
            }
            Assert.Throws<LauncherException>(() => new ModInstaller(game).Install(evil, "1.0.0", "test", null));
            Assert.False(File.Exists(Path.Combine(root, "outside.txt")));
        }

        [Fact]
        public void PutsEverythingBackWhenAnInstallFails()
        {
            var installer = new ModInstaller(game);
            installer.Install(Zip("0.34.0"), "0.34.0", "test", null);
            UserFiles();
            var before = Snapshot();

            // A file of the new version cannot be written: a folder stands where it would go.
            var broken = Zip("0.35.0", false, @"images\blocked.svg");
            Directory.CreateDirectory(P(@"images\blocked.svg"));
            Assert.ThrowsAny<Exception>(() => installer.Install(broken, "0.35.0", "test", null));
            Directory.Delete(P(@"images\blocked.svg"));
            Assert.Equal(before, Snapshot());
            Assert.Equal("0.34.0", installer.Status().Version.ToString());
            Assert.False(Directory.Exists(P(FileTransaction.BackupFolderName)));
        }

        // --- Safety: only the mod's own places, whatever a ZIP, the record or a journal says ---

        [Theory]
        [InlineData("Shipbreaker.exe")]
        [InlineData(@"Shipbreaker_Data\Managed\Assembly-CSharp.dll")]
        [InlineData(@"Shipbreaker_Data\Plugins\x86_64\steam_api64.dll")]
        [InlineData(@"BepInEx\plugins\OtherMod\Other.dll")]
        [InlineData(@"BepInEx\patchers\Other.dll")]
        [InlineData(@"readme.txt")]
        [InlineData(@"images\sub\picture.svg")]
        public void RefusesAZipWithAFileOutsideTheModsPlaces(string foreign)
        {
            Directory.CreateDirectory(P(@"BepInEx\plugins\OtherMod"));
            File.WriteAllText(P(@"BepInEx\plugins\OtherMod\Other.dll"), "other");
            var before = Snapshot();
            Assert.Throws<LauncherException>(() => new ModInstaller(game).Install(Zip("0.35.0", false, foreign), "0.35.0", "test", null));
            Assert.Equal(before, Snapshot()); // nothing changed at all
        }

        [Fact]
        public void ATamperedRecordCannotReachAnythingElse()
        {
            var installer = new ModInstaller(game);
            installer.Install(Zip("0.34.0"), "0.34.0", "test", null);
            Directory.CreateDirectory(P(@"BepInEx\plugins\OtherMod"));
            File.WriteAllText(P(@"BepInEx\plugins\OtherMod\Other.dll"), "other");
            var precious = Path.Combine(root, "precious.txt");
            File.WriteAllText(precious, "mine");

            var record = InstallRecord.Read(game);
            foreach (var path in new[] { precious, @"..\precious.txt", @"..\..\precious.txt", "Shipbreaker.exe", @"Shipbreaker_Data\Plugins\x86_64\steam_api64.dll",
                         @"BepInEx\plugins\OtherMod\Other.dll", @"BepInEx\config\BepInEx.cfg", @"C:\Windows\win.ini", @"BepInEx\plugins\ShipbreakerVR\..\..\..\Shipbreaker.exe", null, "" })
                record.Files.Add(new InstalledFile { Path = path, Size = 1, Sha256 = "x" });
            record.WriteJson(game);
            UserFiles();

            Assert.True(installer.Status().Installed); // reading it does not fail either
            installer.Install(Zip("0.35.0"), "0.35.0", "test", null);
            foreach (var path in new[] { precious, P("Shipbreaker.exe"), P(@"Shipbreaker_Data\Plugins\x86_64\steam_api64.dll"), P(@"BepInEx\plugins\OtherMod\Other.dll"), P(@"BepInEx\config\BepInEx.cfg") })
                Assert.True(File.Exists(path), path);

            record = InstallRecord.Read(game);
            record.Files.Add(new InstalledFile { Path = precious, Size = 1, Sha256 = "x" });
            record.Files.Add(new InstalledFile { Path = "Shipbreaker.exe", Size = 1, Sha256 = "x" });
            record.WriteJson(game);
            installer.Uninstall(true, null);
            foreach (var path in new[] { precious, P("Shipbreaker.exe"), P(@"Shipbreaker_Data\Plugins\x86_64\steam_api64.dll"), P(@"BepInEx\plugins\OtherMod\Other.dll"), P(@"BepInEx\config\BepInEx.cfg") })
                Assert.True(File.Exists(path), path);
            Assert.True(File.Exists(@"C:\Windows\win.ini") || !Directory.Exists(@"C:\Windows")); // of course
            Assert.False(Directory.Exists(P(ModInstaller.PluginFolder)));
        }

        [Fact]
        public void EveryStepIsCheckedWhoeverAsks()
        {
            new ModInstaller(game).Install(Zip("0.34.0"), "0.34.0", "test", null);
            UserFiles();
            var before = Snapshot();
            var tx = new FileTransaction(game);
            foreach (var path in new[] { "Shipbreaker.exe", @"..\x.txt", @"C:\Windows\win.ini", @"\Windows\win.ini", @"Shipbreaker_Data\Managed\x.dll", @"BepInEx\config\BepInEx.cfg",
                         @"BepInEx\plugins\Other\x.dll", @"BepInEx\plugins\ShipbreakerVR\..\Other\x.dll", "winhttp.dll:stream", "winhttp.dll.", "NUL", @"BepInEx\core\CON.dll", "" })
            {
                Assert.Throws<LauncherException>(() => tx.RemoveFile(path));
                Assert.Throws<LauncherException>(() => tx.BeforeWrite(path));
            }
            foreach (var folder in new[] { "BepInEx", @"BepInEx\plugins", @"BepInEx\config", "Shipbreaker_Data", @"Shipbreaker_Data\Plugins", ".", "..", "", @"BepInEx\ShipbreakerVR-Poster" })
                Assert.Throws<LauncherException>(() => tx.RemoveFolder(folder));
            // The settings: created when missing, never replaced; of them only the mod's own file ever goes.
            Assert.Throws<LauncherException>(() => tx.BeforeWrite(@"BepInEx\config\de.marczahn.shipbreakervr.cfg"));
            tx.Rollback();
            Assert.Equal(before, Snapshot());
            Assert.False(Directory.Exists(P(FileTransaction.BackupFolderName)));
        }

        [Fact]
        public void TheGameFolderIsNeverWindowsADriveOrTheUsersFolder()
        {
            var windows = Environment.GetFolderPath(Environment.SpecialFolder.Windows);
            foreach (var folder in new[] { windows, Path.Combine(windows, "System32"), Path.Combine(windows, @"System32\drivers"), Path.GetPathRoot(windows),
                         Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),
                         Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "", null })
            {
                Assert.Throws<LauncherException>(() => new FileTransaction(folder));
                if (!string.IsNullOrEmpty(folder)) Assert.Throws<LauncherException>(() => new ModInstaller(folder).Uninstall(true, null));
            }
        }

        [Fact]
        public void NothingIsDoneThroughALink()
        {
            var installer = new ModInstaller(game);
            installer.Install(Zip("0.34.0"), "0.34.0", "test", null);
            // BepInEx\core is a link to a folder elsewhere on the PC, with files of the same names in it.
            var elsewhere = Path.Combine(root, "Elsewhere");
            Directory.CreateDirectory(elsewhere);
            File.WriteAllText(Path.Combine(elsewhere, "BepInEx.dll"), "precious");
            File.WriteAllText(Path.Combine(elsewhere, "0Harmony.dll"), "precious");
            FileOps.DeleteTree(P(@"BepInEx\core"));
            PosterFolder.CreateJunction(P(@"BepInEx\core"), elsewhere);

            Assert.Throws<LauncherException>(() => installer.Uninstall(false, null));
            Assert.Throws<LauncherException>(() => installer.Install(Zip("0.35.0"), "0.35.0", "test", null));
            Assert.Equal("precious", File.ReadAllText(Path.Combine(elsewhere, "BepInEx.dll")));
            Assert.Equal("precious", File.ReadAllText(Path.Combine(elsewhere, "0Harmony.dll")));
            Assert.True(File.Exists(P(ModInstaller.PluginDll))); // put back as it was

            // The plugin folder itself a link: it is left where it is, what it points to stays whole.
            Directory.Delete(P(@"BepInEx\core"));
            Directory.CreateDirectory(P(@"BepInEx\core"));
            File.WriteAllText(P(@"BepInEx\core\BepInEx.dll"), "x");
            File.WriteAllText(Path.Combine(elsewhere, "ShipbreakerVR.dll"), "precious");
            FileOps.DeleteTree(P(ModInstaller.PluginFolder));
            PosterFolder.CreateJunction(P(ModInstaller.PluginFolder), elsewhere);
            installer.Uninstall(false, null);
            Assert.Equal("precious", File.ReadAllText(Path.Combine(elsewhere, "ShipbreakerVR.dll")));
            Assert.Equal("precious", File.ReadAllText(Path.Combine(elsewhere, "BepInEx.dll")));
        }

        [Fact]
        public void OtherModsKeepTheirBepInExAsItIs()
        {
            var installer = new ModInstaller(game);
            installer.Install(Zip("0.34.0"), "0.34.0", "test", null);
            Directory.CreateDirectory(P(@"BepInEx\plugins\OtherMod"));
            File.WriteAllText(P(@"BepInEx\plugins\OtherMod\Other.dll"), "other");
            File.WriteAllText(P("doorstop_config.ini"), "tuned for the other mod");
            File.WriteAllText(P(@"BepInEx\core\BepInEx.dll"), "a newer BepInEx");

            installer.Install(Zip("0.35.0"), "0.35.0", "test", null);
            Assert.Equal("tuned for the other mod", File.ReadAllText(P("doorstop_config.ini")));
            Assert.Equal("a newer BepInEx", File.ReadAllText(P(@"BepInEx\core\BepInEx.dll")));
            Assert.Equal("other", File.ReadAllText(P(@"BepInEx\plugins\OtherMod\Other.dll")));
            Assert.Equal(@"BepInEx\plugins\ShipbreakerVR\ShipbreakerVR.dll 0.35.0", File.ReadAllText(P(ModInstaller.PluginDll)));

            // The loader the mod once brought is still listed as its own, though it was not written this time.
            Assert.Contains(InstallRecord.Read(game).Files, f => f.Path == "doorstop_config.ini");

            // The other mod gone later: the loader goes with the mod, nothing of it is left behind.
            FileOps.DeleteTree(P(@"BepInEx\plugins\OtherMod"));
            installer.Uninstall(false, null);
            Assert.False(File.Exists(P("winhttp.dll")));
            Assert.False(File.Exists(P("doorstop_config.ini")));
            Assert.False(Directory.Exists(P("BepInEx")));
        }

        [Fact]
        public void RemovingTheModLeavesOtherModsEverything()
        {
            var installer = new ModInstaller(game);
            installer.Install(Zip("0.34.0"), "0.34.0", "test", null);
            Directory.CreateDirectory(P(@"BepInEx\plugins\OtherMod"));
            File.WriteAllText(P(@"BepInEx\plugins\OtherMod\Other.dll"), "other");
            Directory.CreateDirectory(P(@"BepInEx\patchers"));
            File.WriteAllText(P(@"BepInEx\patchers\Patch.dll"), "other");
            Directory.CreateDirectory(P(@"BepInEx\config"));
            File.WriteAllText(P(@"BepInEx\config\other.mod.cfg"), "other");
            File.WriteAllText(P("doorstop_config.ini"), "tuned for the other mod");

            installer.Uninstall(true, null);
            Assert.Equal("tuned for the other mod", File.ReadAllText(P("doorstop_config.ini")));
            Assert.True(File.Exists(P("winhttp.dll")));
            Assert.True(File.Exists(P(".doorstop_version")));
            Assert.True(File.Exists(P(@"BepInEx\core\BepInEx.dll")));
            Assert.True(File.Exists(P(@"BepInEx\core\0Harmony.dll")));
            Assert.Equal("other", File.ReadAllText(P(@"BepInEx\plugins\OtherMod\Other.dll")));
            Assert.Equal("other", File.ReadAllText(P(@"BepInEx\patchers\Patch.dll")));
            Assert.Equal("other", File.ReadAllText(P(@"BepInEx\config\other.mod.cfg")));
            Assert.False(Directory.Exists(P(ModInstaller.PluginFolder)));
        }

        [Fact]
        public void ARunThatWasCutShortIsPutBack()
        {
            var installer = new ModInstaller(game);
            installer.Install(Zip("0.34.0"), "0.34.0", "test", null);
            UserFiles();
            var before = Snapshot();

            // An update that stops half way and never gets to commit or roll back (the PC goes off).
            var tx = new FileTransaction(game);
            tx.RemoveFolder(ModInstaller.PluginFolder);
            tx.RemoveFile("winhttp.dll");
            File.WriteAllText(tx.BeforeWrite(ModInstaller.PluginDll), "half of 0.35.0");
            File.WriteAllText(tx.BeforeWrite(@"images\new.svg"), "new");
            Assert.NotEqual(before, Snapshot());

            Assert.True(FileTransaction.Interrupted(game));
            Assert.True(new ModInstaller(game).Status().LeftoverBackup);
            Assert.Equal(1, new ModInstaller(game).Recover());
            Assert.Equal(before, Snapshot());
            Assert.False(FileTransaction.Interrupted(game));
            Assert.False(Directory.Exists(P(FileTransaction.BackupFolderName)));

            // Without being asked: the next change puts it back first, then does its own work on a whole folder.
            tx = new FileTransaction(game);
            tx.RemoveFolder(ModInstaller.PluginFolder);
            installer.Install(Zip("0.35.0"), "0.35.0", "test", null);
            Assert.Equal("0.35.0", installer.Status().Version.ToString());
            Assert.Empty(installer.Status().ChangedFiles);
            Assert.False(Directory.Exists(P(FileTransaction.BackupFolderName)));

            // A journal that names other files is no way out of the mod's places either.
            tx = new FileTransaction(game);
            tx.RemoveFile("winhttp.dll");
            File.AppendAllText(Path.Combine(tx.BackupRoot, "journal.txt"), "C|Shipbreaker.exe\nC|..\\..\\precious.txt\nD|Shipbreaker_Data\nF|C:\\Windows\\win.ini\n");
            File.WriteAllText(Path.Combine(root, "precious.txt"), "mine");
            Assert.Throws<LauncherException>(() => new ModInstaller(game).Recover());
            Assert.True(File.Exists(P("Shipbreaker.exe")));
            Assert.True(File.Exists(Path.Combine(root, "precious.txt")));
            Assert.True(Directory.Exists(P(@"Shipbreaker_Data\Managed")));
            Assert.True(File.Exists(P("winhttp.dll"))); // what the journal rightly named is back
        }

        [Fact]
        public void SomeoneElsesDocumentOfTheSameNameStays()
        {
            // Another mod's INSTALL.md and a picture of its own lie in the game folder.
            File.WriteAllText(P("INSTALL.md"), "another mod's guide");
            Directory.CreateDirectory(P("images"));
            File.WriteAllText(P(@"images\hands.svg"), "another mod's picture");
            File.WriteAllText(P(@"images\theirs.svg"), "another mod's picture");
            var installer = new ModInstaller(game);
            installer.Install(Zip("0.34.0"), "0.34.0", "test", null);
            Assert.Equal("another mod's guide", File.ReadAllText(P("INSTALL.md")));
            Assert.Equal("another mod's picture", File.ReadAllText(P(@"images\hands.svg")));
            installer.Install(Zip("0.35.0"), "0.35.0", "test", null);
            installer.Uninstall(true, null);
            Assert.Equal("another mod's guide", File.ReadAllText(P("INSTALL.md")));
            Assert.Equal("another mod's picture", File.ReadAllText(P(@"images\hands.svg")));
            Assert.Equal("another mod's picture", File.ReadAllText(P(@"images\theirs.svg")));
        }

        private string Snapshot() => string.Join("\n", Directory.GetFiles(game, "*", SearchOption.AllDirectories)
            .OrderBy(f => f, StringComparer.OrdinalIgnoreCase).Select(f => f.Substring(game.Length) + "=" + File.ReadAllText(f)));

        [Fact]
        public void PosterFolderCanLiveElsewhere()
        {
            new ModInstaller(game).Install(Zip("0.34.0"), "0.34.0", "test", null);
            UserFiles();
            var pictures = Path.Combine(root, "My Posters");
            PosterFolder.Redirect(game, pictures);
            Assert.True(PosterFolder.IsRedirected(game));
            Assert.Equal(pictures, PosterFolder.Current(game).TrimEnd('\\'));
            Assert.True(File.Exists(Path.Combine(pictures, "cat.png"))); // moved along
            Assert.True(File.Exists(P(@"BepInEx\ShipbreakerVR-Poster\cat.png"))); // seen through the junction
            Assert.Equal(1, PosterFolder.PictureCount(PosterFolder.Current(game)));

            // Removing and updating the mod leave the junction and the pictures alone.
            new ModInstaller(game).Install(Zip("0.35.0"), "0.35.0", "test", null);
            new ModInstaller(game).Uninstall(true, null);
            Assert.True(PosterFolder.IsRedirected(game));
            Assert.True(File.Exists(Path.Combine(pictures, "cat.png")));

            // Another folder, then back to the default: the pictures stay in the user's folder.
            var other = Path.Combine(root, "Other Posters");
            PosterFolder.Redirect(game, other);
            Assert.Equal(other, PosterFolder.Current(game).TrimEnd('\\'));
            PosterFolder.Reset(game);
            Assert.False(PosterFolder.IsRedirected(game));
            Assert.True(Directory.Exists(P(@"BepInEx\ShipbreakerVR-Poster")));
            Assert.True(File.Exists(Path.Combine(pictures, "cat.png")));

            Assert.Throws<LauncherException>(() => PosterFolder.Redirect(game, P(@"BepInEx\inside")));
        }

        [Fact]
        public void AGameFolderInWindowsIsNeverFoundOrAccepted()
        {
            var windows = Environment.GetFolderPath(Environment.SpecialFolder.Windows);
            Assert.False(GameLocator.IsAllowedGameFolder(Path.Combine(windows, @"System32\Hardspace Shipbreaker")));
            Assert.False(GameLocator.IsAllowedGameFolder(Path.Combine(windows, @"SysWOW64\Games\Hardspace Shipbreaker")));
            Assert.False(GameLocator.IsAllowedGameFolder(Path.GetPathRoot(windows)));
            Assert.True(GameLocator.IsAllowedGameFolder(Path.Combine(Path.GetPathRoot(windows), @"Program Files (x86)\GOG Galaxy\Games\Hardspace Shipbreaker")));
            Assert.True(GameLocator.IsAllowedGameFolder(@"G:\SteamLibrary\steamapps\common\Hardspace Shipbreaker"));
        }
    }

    public class LicenseTests
    {
        // Every license text of the repository's licenses folder, the license and the disclaimer are in the exe, each
        // with a text of its own in the licenses window; the font's license is there too.
        [Fact]
        public void EveryLicenseOfTheRepositoryIsBuiltIn()
        {
            var dir = new DirectoryInfo(AppContext.BaseDirectory);
            while (dir != null && !(File.Exists(Path.Combine(dir.FullName, "LICENSE")) && Directory.Exists(Path.Combine(dir.FullName, "licenses")))) dir = dir.Parent;
            Assert.NotNull(dir);
            var entries = LicenseTexts.All().Where(e => !e.IsHeader).ToList();
            Assert.All(entries, e => Assert.False(string.IsNullOrWhiteSpace(e.Text), e.Title));
            var texts = entries.Select(e => e.Text.Replace("\r\n", "\n")).ToList();
            foreach (var file in Directory.GetFiles(Path.Combine(dir.FullName, "licenses")).Concat(new[]
                     {
                         Path.Combine(dir.FullName, "LICENSE"), Path.Combine(dir.FullName, "DISCLAIMER.md"), Path.Combine(dir.FullName, "THIRD-PARTY-NOTICES.md"),
                         Path.Combine(dir.FullName, @"launcher\ShipbreakerVR.Launcher\Fonts\Rajdhani-OFL.txt"),
                     }))
            {
                var text = File.ReadAllText(file);
                if (file.EndsWith(".md", StringComparison.OrdinalIgnoreCase)) text = LicenseTexts.Prose(text);
                text = text.Replace("\r\n", "\n");
                Assert.True(texts.Contains(text), Path.GetFileName(file));
            }
            Assert.False(string.IsNullOrEmpty(LicenseTexts.DisclaimerStamp));
        }

        [Theory]
        [InlineData("BepInEx-MIT.txt", "BepInEx (MIT)")]
        [InlineData("UnityDoorstop-LGPL-2.1.txt", "UnityDoorstop (LGPL-2.1)")]
        [InlineData("OpenXR-SDK-Apache-2.0.txt", "Khronos OpenXR Loader (Apache-2.0)")]
        [InlineData("Mono.Cecil-MIT.txt", "Mono.Cecil (MIT)")]
        public void NamesLicenseFiles(string file, string title) => Assert.Equal(title, LicenseTexts.TitleOf(file));

        [Fact]
        public void JoinsMarkdownParagraphs()
        {
            var text = LicenseTexts.Prose("### 1. Title\nfirst half\nsecond half\n\n- item one\n  goes on\n- **two**\n\n| a | b |\n|---|---|\n");
            Assert.Equal("1. Title\r\nfirst half second half\r\n\r\n- item one goes on\r\n- two\r\n", text);
            var table = LicenseTexts.Prose("| Name | `File` |\n|---|---|\n| BepInEx | `core\\x.dll` |\n");
            Assert.Equal("• BepInEx\r\n    File: core\\x.dll\r\n", table);
        }
    }

    public class TranslationTests
    {
        // Every text the launcher shows (each Loc.T / Loc.F call, and the Line / Header helpers, with written-out texts)
        // has French, Italian, Chinese, Spanish and Portuguese in Translations, with the same values ({0}, {1}, …); and the table holds
        // nothing the code no longer uses.
        [Fact]
        public void EveryTextIsTranslated()
        {
            var english = SourceTexts().Select(t => t.en).Distinct().ToList();
            Assert.True(english.Count > 100, $"only {english.Count} texts found");
            var missing = english.Where(e => !Translations.Table.TryGetValue(e, out var row) || row.Length != 5 || row.Any(string.IsNullOrWhiteSpace)).ToList();
            Assert.True(missing.Count == 0, "Not translated:\n" + string.Join("\n", missing.Select(Quote)));
            var unused = Translations.Table.Keys.Except(english).ToList();
            Assert.True(unused.Count == 0, "Not used any more:\n" + string.Join("\n", unused.Select(Quote)));
            foreach (var pair in Translations.Table)
                foreach (var text in pair.Value)
                    Assert.True(Holes(text).SequenceEqual(Holes(pair.Key)), $"Values differ: {pair.Key} → {text}");
        }

        [Fact]
        public void PicksTheLanguage()
        {
            var before = Loc.Current;
            try
            {
                Loc.Current = Language.French;
                Assert.Equal("Installer", Loc.T("Installieren", "Install"));
                var n = 3;
                Assert.Contains("3", Loc.F($"{n} Versionen gefunden.", $"Found {n} versions."));
                Assert.NotEqual("Found 3 versions.", Loc.F($"{n} Versionen gefunden.", $"Found {n} versions."));
                Assert.Equal("Not in the table", Loc.T("Nicht in der Tabelle", "Not in the table"));
                Loc.Current = Language.German;
                Assert.Equal("3 Versionen gefunden.", Loc.F($"{n} Versionen gefunden.", $"Found {n} versions."));
                Assert.Equal(Language.Chinese, Loc.FromCode("ZH"));
                Assert.Equal(Language.Spanish, Loc.FromCode("es"));
                Loc.Current = Language.Spanish;
                Assert.Equal("Instalar", Loc.T("Installieren", "Install"));
                Loc.Current = Language.Portuguese;
                Assert.Equal("Fechar", Loc.T("Schließen", "Close"));
                Assert.Equal(Language.Portuguese, Loc.FromCode("pt"));
                Assert.Equal(Language.English, Loc.FromCode("xx"));
            }
            finally { Loc.Current = before; }
        }

        private static string Quote(string s) => "\"" + s.Replace("\\", "\\\\").Replace("\"", "\\\"") + "\"";

        private static IEnumerable<string> Holes(string format) =>
            System.Text.RegularExpressions.Regex.Matches(format.Replace("{{", "").Replace("}}", ""), @"\{(\d+)[^}]*\}")
                .Cast<System.Text.RegularExpressions.Match>().Select(m => m.Groups[1].Value).OrderBy(v => v);

        private static List<(string de, string en)> SourceTexts()
        {
            var dir = new DirectoryInfo(AppContext.BaseDirectory);
            while (dir != null && !Directory.Exists(Path.Combine(dir.FullName, "launcher", "ShipbreakerVR.Launcher"))) dir = dir.Parent;
            Assert.NotNull(dir);
            var found = new List<(string, string)>();
            var call = new System.Text.RegularExpressions.Regex(@"(?<![\w.])(?:Loc\.T|Loc\.F|Line|Header)\(");
            foreach (var file in Directory.GetFiles(Path.Combine(dir.FullName, "launcher", "ShipbreakerVR.Launcher"), "*.cs"))
            {
                var code = File.ReadAllText(file);
                foreach (System.Text.RegularExpressions.Match m in call.Matches(code))
                {
                    var at = m.Index + m.Length;
                    var de = Argument(code, ref at);
                    if (de == null || !Expect(code, ref at, ',')) continue;
                    var en = Argument(code, ref at);
                    if (en == null || !Expect(code, ref at, ')')) continue;
                    found.Add((de, en));
                }
            }
            return found;
        }

        private static bool Expect(string code, ref int at, char c)
        {
            Skip(code, ref at);
            if (at >= code.Length || code[at] != c) return false;
            at++;
            return true;
        }

        private static void Skip(string code, ref int at)
        {
            while (at < code.Length)
            {
                if (char.IsWhiteSpace(code[at])) at++;
                else if (code[at] == '/' && at + 1 < code.Length && code[at + 1] == '/') { while (at < code.Length && code[at] != '\n') at++; }
                else break;
            }
        }

        // One argument made of string literals joined with +, as the compiler sees it: escapes read, and an
        // interpolated string as its composite format ({0}, {1}, …). Null for anything else.
        private static string Argument(string code, ref int at)
        {
            var text = new StringBuilder();
            var parts = 0;
            while (true)
            {
                Skip(code, ref at);
                var part = Literal(code, ref at);
                if (part == null) return parts == 0 ? null : null;
                text.Append(part);
                parts++;
                var save = at;
                Skip(code, ref at);
                if (at < code.Length && code[at] == '+') { at++; continue; }
                at = save;
                return text.ToString();
            }
        }

        private static string Literal(string code, ref int at)
        {
            bool interpolated = false, verbatim = false;
            var i = at;
            while (i < code.Length && (code[i] == '$' || code[i] == '@')) { if (code[i] == '$') interpolated = true; else verbatim = true; i++; }
            if (i >= code.Length || code[i] != '"') return null;
            i++;
            var text = new StringBuilder();
            var hole = 0;
            while (i < code.Length)
            {
                var c = code[i];
                if (c == '"')
                {
                    if (verbatim && i + 1 < code.Length && code[i + 1] == '"') { text.Append('"'); i += 2; continue; }
                    at = i + 1;
                    return text.ToString();
                }
                if (!verbatim && c == '\\')
                {
                    var e = code[i + 1];
                    switch (e)
                    {
                        case 'n': text.Append('\n'); i += 2; break;
                        case 'r': text.Append('\r'); i += 2; break;
                        case 't': text.Append('\t'); i += 2; break;
                        case 'u': text.Append((char)Convert.ToInt32(code.Substring(i + 2, 4), 16)); i += 6; break;
                        default: text.Append(e); i += 2; break;
                    }
                    continue;
                }
                if (interpolated && c == '{')
                {
                    if (code[i + 1] == '{') { text.Append("{{"); i += 2; continue; }
                    // A value: skip the expression (brackets and strings in it), keep alignment and format.
                    i++;
                    var depth = 0;
                    while (i < code.Length)
                    {
                        var d = code[i];
                        if (d == '"' || d == '\'')
                        {
                            var quote = d;
                            i++;
                            while (i < code.Length && code[i] != quote) i += code[i] == '\\' ? 2 : 1;
                            i++;
                            continue;
                        }
                        if (d == '(' || d == '[' || d == '{') depth++;
                        else if (d == ')' || d == ']' || (d == '}' && depth > 0)) depth--;
                        else if (depth == 0 && (d == '}' || d == ',' || d == ':')) break;
                        i++;
                    }
                    var rest = new StringBuilder();
                    while (i < code.Length && code[i] != '}') rest.Append(code[i++]);
                    i++;
                    text.Append('{').Append(hole++).Append(rest).Append('}');
                    continue;
                }
                if (interpolated && c == '}' && i + 1 < code.Length && code[i + 1] == '}') { text.Append("}}"); i += 2; continue; }
                text.Append(c);
                i++;
            }
            return null;
        }
    }
}
