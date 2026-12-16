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
  ""assets"":[{""name"":""ShipbreakerVR-0.34.1.zip"",""browser_download_url"":""https://x/1.zip"",""size"":10,""digest"":""sha256:ab""}]},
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
            var launcher = GitHubReleases.LauncherFiles(releases);
            Assert.Equal("0.2.0", Assert.Single(launcher).Version.ToString());
        }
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
            installer.Install(Zip("0.35.0"), "0.35.0", "test", null);
            Assert.True(InstallRecord.Read(game).BepInExBefore); // carried along by updates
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
            var broken = Zip("0.35.0", false, @"Blocked\file.txt");
            Directory.CreateDirectory(P(@"Blocked\file.txt"));
            Assert.ThrowsAny<Exception>(() => installer.Install(broken, "0.35.0", "test", null));
            Directory.Delete(P(@"Blocked\file.txt"));
            Directory.Delete(P("Blocked"));
            Assert.Equal(before, Snapshot());
            Assert.Equal("0.34.0", installer.Status().Version.ToString());
            Assert.False(Directory.Exists(P(FileTransaction.BackupFolderName)));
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
    }
}
