using System;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;

namespace ShipbreakerVR.Launcher
{
    // The launcher replaces itself with a newer release: it downloads the new exe next to itself, renames the running
    // exe (Windows allows renaming a running program, not overwriting it), puts the new one in its place and starts it.
    // The new one deletes the old file.
    internal static class SelfUpdater
    {
        public static ModVersion Current => ModVersion.Find(Assembly.GetExecutingAssembly().GetName().Version.ToString());

        private static string Exe => Assembly.GetExecutingAssembly().Location;
        private static string OldExe => Exe + ".old";

        public const string AfterUpdateArgument = "--after-update";

        // How a release that did not deliver what its tag says is remembered: its version and the version the program
        // it installed calls itself. Another program (also an older one put there by hand) is offered the release again.
        public static string Mismatch(ModVersion offered) => $"{offered}|{Current}";

        // Removes what an update left behind. The old process may still be closing, so this tries for a few seconds.
        public static void CleanUp()
        {
            for (var i = 0; i < 20 && File.Exists(OldExe); i++)
            {
                try { File.Delete(OldExe); }
                catch (Exception) { Thread.Sleep(250); }
            }
            try { if (File.Exists(Exe + ".new")) File.Delete(Exe + ".new"); }
            catch (Exception) { }
        }

        public static bool CanWriteNextToExe()
        {
            try
            {
                var probe = Path.Combine(Path.GetDirectoryName(Exe), ".shipbreakervr-launcher-write-test");
                File.WriteAllText(probe, "");
                File.Delete(probe);
                return true;
            }
            catch (Exception) { return false; }
        }

        public static async Task Update(ReleaseFile release, IProgress<double> progress, CancellationToken cancel)
        {
            if (!CanWriteNextToExe())
                throw new LauncherException(Loc.T(
                    "Der Launcher darf in seinem Ordner nichts schreiben. Bitte die neue Version von Hand herunterladen oder den Launcher in einen anderen Ordner legen (z. B. Dokumente).",
                    "The launcher cannot write to its own folder. Please download the new version by hand or move the launcher to another folder (e.g. Documents)."));
            var newExe = Exe + ".new";
            await GitHubReleases.Download(release.Asset, newExe, progress, cancel).ConfigureAwait(false);
            if (!LooksLikeProgram(newExe))
            {
                File.Delete(newExe);
                throw new LauncherException(Loc.T("Die heruntergeladene Datei ist kein Programm.", "The downloaded file is not a program."));
            }
            if (File.Exists(OldExe)) File.Delete(OldExe);
            File.Move(Exe, OldExe);
            try
            {
                File.Move(newExe, Exe);
            }
            catch (Exception)
            {
                File.Move(OldExe, Exe);
                throw;
            }
            Process.Start(new ProcessStartInfo(Exe, AfterUpdateArgument) { UseShellExecute = false, WorkingDirectory = Path.GetDirectoryName(Exe) });
        }

        private static bool LooksLikeProgram(string file)
        {
            using (var stream = File.OpenRead(file))
                return stream.Length > 1024 && stream.ReadByte() == 'M' && stream.ReadByte() == 'Z';
        }
    }
}
