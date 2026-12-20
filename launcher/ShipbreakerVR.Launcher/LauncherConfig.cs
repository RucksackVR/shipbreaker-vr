using System;
using System.IO;
using System.Text.RegularExpressions;

namespace ShipbreakerVR.Launcher
{
    // Where the launcher looks for releases, and how it tells them apart. The repositories are still to be decided
    // (the project moves to a new GitHub organization); until then they can be set in settings.ini without a new build:
    //   ModRepo=owner/name        releases with a mod ZIP (asset ShipbreakerVR-<version>.zip)
    //   LauncherRepo=owner/name   releases with the launcher (asset ShipbreakerVR-Launcher.exe, tag launcher-v<version>)
    // Both may be the same repository: a release counts for the mod when it has a mod ZIP, and for the launcher when it
    // has the launcher exe.
    internal sealed class LauncherConfig
    {
        // TODO(repo move): set the final repositories here once the new organization is set up.
        public const string DefaultModRepo = "RucksackVR/shipbreaker-vr";
        public const string DefaultLauncherRepo = "RucksackVR/shipbreaker-vr";

        public const string LauncherAsset = "ShipbreakerVR-Launcher.exe";
        // A launcher release's tag: launcher-v<version>.
        public const string LauncherTagPrefix = "launcher-v";
        public static readonly Regex ModAsset = new Regex(@"^ShipbreakerVR-(\d+\.\d+\.\d+(?:\.\d+)?(?:[-+][0-9A-Za-z.\-]+)?)\.zip$", RegexOptions.IgnoreCase);

        public const string SteamAppId = "1161580";
        public const string GameExe = "Shipbreaker.exe";
        public const string ConfigFile = "de.marczahn.shipbreakervr.cfg";

        public string ModRepo { get; }
        public string LauncherRepo { get; }

        public LauncherConfig(Settings settings)
        {
            ModRepo = Repo(settings.Get("ModRepo"), DefaultModRepo);
            LauncherRepo = Repo(settings.Get("LauncherRepo"), DefaultLauncherRepo);
        }

        private static string Repo(string value, string fallback) =>
            !string.IsNullOrWhiteSpace(value) && Regex.IsMatch(value.Trim(), @"^[\w.\-]+/[\w.\-]+$") ? value.Trim() : fallback;

        public static string DataFolder
        {
            get
            {
                var dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "ShipbreakerVR-Launcher");
                Directory.CreateDirectory(dir);
                return dir;
            }
        }

        public static string DownloadFolder
        {
            get
            {
                var dir = Path.Combine(Path.GetTempPath(), "ShipbreakerVR-Launcher");
                Directory.CreateDirectory(dir);
                return dir;
            }
        }
    }
}
