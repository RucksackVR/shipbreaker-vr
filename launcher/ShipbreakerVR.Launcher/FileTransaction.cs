using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;

namespace ShipbreakerVR.Launcher
{
    // Every file the launcher removes or overwrites in the game folder is first moved into a backup folder next to it
    // (same drive, so moving is instant). If anything fails, Rollback puts the game folder back as it was; Commit
    // deletes the backup.
    // Each step is checked by GamePaths first: only the mod's own places inside the game folder, never through a link,
    // never the settings of others. That holds for whatever asks: a release ZIP, the installation record, a journal.
    // Each step is also written to a journal in the backup folder before it is done. A run that was cut short (the PC
    // went off, the program was ended) leaves its journal behind, and the next launcher puts the game folder back by it
    // (Recover) before it changes anything.
    internal sealed class FileTransaction
    {
        private enum Kind { Created, MovedFile, MovedFolder }

        private readonly List<(Kind kind, string rel)> journal = new List<(Kind, string)>();
        private readonly string game;
        private bool keepBackup;

        public string BackupRoot { get; }

        public const string BackupFolderName = "ShipbreakerVR-launcher-backup";
        private const string JournalName = "journal.txt";

        public FileTransaction(string game) : this(game, null)
        {
        }

        private FileTransaction(string game, string backupRoot)
        {
            this.game = GamePaths.Root(game);
            BackupRoot = backupRoot ?? Path.Combine(this.game, BackupFolderName, DateTime.Now.ToString("yyyyMMdd-HHmmss-fff", System.Globalization.CultureInfo.InvariantCulture));
        }

        // The checked full path of one of the mod's places (throws for anything else), and where it is kept meanwhile.
        private string Live(string rel, out string clean, out Place place) => GamePaths.Checked(game, rel, out clean, out place);
        private string Saved(string clean) => Path.Combine(BackupRoot, clean);

        private void Note(Kind kind, string clean)
        {
            // The backup is a real folder in the game folder: through a link the files would be moved somewhere else.
            var all = Path.Combine(game, BackupFolderName);
            if ((Directory.Exists(all) && FileOps.IsLink(all)) || (Directory.Exists(BackupRoot) && FileOps.IsLink(BackupRoot)))
                throw new LauncherException(Loc.T($"Aus Sicherheitsgründen nicht angefasst: {BackupFolderName} ist eine Verknüpfung an einen anderen Ort.",
                    $"Left alone for safety: {BackupFolderName} is a link to another place."));
            Directory.CreateDirectory(BackupRoot);
            File.AppendAllText(Path.Combine(BackupRoot, JournalName), $"{(kind == Kind.Created ? 'C' : kind == Kind.MovedFile ? 'F' : 'D')}|{clean}\n", new UTF8Encoding(false));
            journal.Add((kind, clean));
        }

        // Moves a file away, if it is there. Of the settings only the mod's own file.
        public void RemoveFile(string rel)
        {
            var live = Live(rel, out var clean, out var place);
            if (place == Place.Setting && !string.Equals(clean, Path.Combine(GamePaths.ConfigFolder, LauncherConfig.ConfigFile), StringComparison.OrdinalIgnoreCase))
                throw new LauncherException(Loc.T($"Aus Sicherheitsgründen nicht angefasst: {clean} (Einstellungen anderer).", $"Left alone for safety: {clean} (someone else's settings)."));
            Remove(live, clean);
        }

        private void Remove(string live, string clean)
        {
            if (!File.Exists(live)) return;
            if (File.Exists(Saved(clean)))
            {
                // The original is already in the backup; what lies there now was written by this transaction.
                File.SetAttributes(live, FileAttributes.Normal);
                File.Delete(live);
                return;
            }
            Note(Kind.MovedFile, clean);
            Directory.CreateDirectory(Path.GetDirectoryName(Saved(clean)));
            File.SetAttributes(live, FileAttributes.Normal);
            File.Move(live, Saved(clean));
        }

        // Moves a whole folder of the mod away, if it is there. Junctions inside move as links, their targets stay
        // untouched.
        public void RemoveFolder(string rel)
        {
            var live = Live(rel, out var clean, out _);
            if (!GamePaths.IsWholeFolder(clean))
                throw new LauncherException(Loc.T($"Aus Sicherheitsgründen nicht angefasst: Ordner {clean}.", $"Left alone for safety: folder {clean}."));
            if (!Directory.Exists(live) || FileOps.IsLink(live)) return;
            if (Directory.Exists(Saved(clean)))
            {
                // Some of its files are in the backup already: move the rest one by one.
                foreach (var file in FileOps.FilesBelow(live))
                {
                    var each = Path.Combine(clean, file.Substring(live.Length).TrimStart('\\'));
                    Remove(Live(each, out var eachClean, out _), eachClean);
                }
                FileOps.DeleteEmptyFolders(live);
                return;
            }
            Note(Kind.MovedFolder, clean);
            Directory.CreateDirectory(Path.GetDirectoryName(Saved(clean)));
            Directory.Move(live, Saved(clean));
        }

        // Call before writing a file: an existing one is kept in the backup, a new one is deleted again on rollback.
        // Returns the checked full path to write to. Settings are only ever created, never replaced.
        public string BeforeWrite(string rel)
        {
            var live = Live(rel, out var clean, out var place);
            if (File.Exists(live))
            {
                if (place == Place.Setting)
                    throw new LauncherException(Loc.T($"Aus Sicherheitsgründen nicht überschrieben: {clean} (Einstellungen).", $"Not overwritten for safety: {clean} (settings)."));
                Remove(live, clean);
            }
            else Note(Kind.Created, clean);
            Directory.CreateDirectory(Path.GetDirectoryName(live));
            return live;
        }

        public void Rollback()
        {
            for (var i = journal.Count - 1; i >= 0; i--)
            {
                var (kind, rel) = journal[i];
                try
                {
                    var live = Live(rel, out var clean, out _);
                    switch (kind)
                    {
                        case Kind.Created:
                            // Only what this run made: where the original was moved away first, that comes back below.
                            if (File.Exists(live))
                            {
                                File.SetAttributes(live, FileAttributes.Normal);
                                File.Delete(live);
                            }
                            break;
                        case Kind.MovedFile:
                            // Noted but not moved (cut short in between): the original is still in its place.
                            if (!File.Exists(Saved(clean))) break;
                            Directory.CreateDirectory(Path.GetDirectoryName(live));
                            if (File.Exists(live))
                            {
                                File.SetAttributes(live, FileAttributes.Normal);
                                File.Delete(live);
                            }
                            File.Move(Saved(clean), live);
                            break;
                        case Kind.MovedFolder:
                            if (!Directory.Exists(Saved(clean))) break;
                            if (Directory.Exists(live)) FileOps.DeleteTree(live);
                            Directory.CreateDirectory(Path.GetDirectoryName(live));
                            Directory.Move(Saved(clean), live);
                            break;
                    }
                }
                catch (Exception)
                {
                    // Keep going: the backup folder stays, so nothing is lost.
                    keepBackup = true;
                }
            }
            journal.Clear();
            if (!keepBackup) CleanUp();
        }

        // The change stands: the journal goes first (from then on there is nothing to put back), then the backup.
        // While the journal cannot be deleted the change does not stand: this throws, the journal in memory is still
        // whole, and the caller's Rollback puts everything back. (A journal left behind after a finished change would
        // have the next launcher undo it.)
        public void Commit()
        {
            var notes = Path.Combine(BackupRoot, JournalName);
            for (var attempt = 0; File.Exists(notes); attempt++)
            {
                try { File.Delete(notes); }
                catch (Exception) when (attempt < 20) { System.Threading.Thread.Sleep(100); }
            }
            journal.Clear();
            CleanUp();
        }

        // The backup is deleted as far as it can be: a file held open by a virus scanner must not turn a finished
        // change into an error. What stays has no journal and goes the next time (Sweep).
        private void CleanUp()
        {
            try
            {
                var notes = Path.Combine(BackupRoot, JournalName);
                if (File.Exists(notes)) File.Delete(notes);
                FileOps.DeleteTree(BackupRoot);
                FileOps.DeleteEmptyParents(BackupRoot, game);
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }

        // --- A run that was cut short ---

        private static IEnumerable<string> Roots(string game)
        {
            var all = Path.Combine(GamePaths.Root(game), BackupFolderName);
            if (!Directory.Exists(all) || FileOps.IsLink(all)) return Enumerable.Empty<string>();
            return Directory.GetDirectories(all).Where(d => !FileOps.IsLink(d)).OrderByDescending(d => d, StringComparer.OrdinalIgnoreCase).ToList();
        }

        // Whether an earlier run stopped half way: a backup with its journal still there.
        public static bool Interrupted(string game)
        {
            try { return Roots(game).Any(root => File.Exists(Path.Combine(root, JournalName))); }
            catch (Exception) { return false; }
        }

        // Puts the game folder back as it was before each run that was cut short, the latest first. Lines of a journal
        // that name anything but the mod's places are refused like any other request. Returns how many runs were undone.
        public static int Recover(string game)
        {
            var undone = 0;
            foreach (var root in Roots(game))
            {
                var notes = Path.Combine(root, JournalName);
                if (!File.Exists(notes)) continue;
                var tx = new FileTransaction(game, root);
                foreach (var line in File.ReadAllLines(notes, Encoding.UTF8))
                {
                    if (line.Length < 3 || line[1] != '|') continue;
                    var clean = GamePaths.Clean(line.Substring(2));
                    var kind = line[0] == 'C' ? Kind.Created : line[0] == 'F' ? Kind.MovedFile : line[0] == 'D' ? Kind.MovedFolder : (Kind?)null;
                    if (clean == null || kind == null) continue;
                    tx.journal.Add((kind.Value, clean));
                }
                tx.Rollback();
                if (tx.keepBackup) throw new LauncherException(Loc.T(
                    $"Ein unterbrochener Vorgang ließ sich nicht ganz zurücknehmen. Die Sicherung liegt in {root}. Bitte das Spiel und andere Programme schließen und es erneut versuchen.",
                    $"An interrupted run could not be undone completely. The backup is in {root}. Please close the game and other programs and try again."));
                undone++;
            }
            Sweep(game);
            return undone;
        }

        // Deletes what finished runs left in the backup folder (no journal: nothing to put back).
        public static void Sweep(string game)
        {
            try
            {
                foreach (var root in Roots(game))
                {
                    if (File.Exists(Path.Combine(root, JournalName))) continue;
                    FileOps.DeleteTree(root);
                }
                var all = Path.Combine(GamePaths.Root(game), BackupFolderName);
                if (Directory.Exists(all) && !FileOps.IsLink(all) && !Directory.EnumerateFileSystemEntries(all).Any()) Directory.Delete(all, false);
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
            catch (LauncherException) { }
        }
    }

    internal static class FileOps
    {
        public static bool IsLink(string path)
        {
            try { return (File.GetAttributes(path) & FileAttributes.ReparsePoint) != 0; }
            catch (IOException) { return false; }
        }

        // Deletes a folder with everything in it, but never follows a junction or symbolic link: the link is removed,
        // whatever it points to stays.
        public static void DeleteTree(string folder)
        {
            if (!Directory.Exists(folder)) return;
            if (IsLink(folder))
            {
                Directory.Delete(folder, false);
                return;
            }
            foreach (var dir in Directory.GetDirectories(folder)) DeleteTree(dir);
            foreach (var file in Directory.GetFiles(folder))
            {
                File.SetAttributes(file, FileAttributes.Normal);
                File.Delete(file);
            }
            Directory.Delete(folder, false);
        }

        // All files below a folder, not following junctions.
        public static System.Collections.Generic.IEnumerable<string> FilesBelow(string folder)
        {
            foreach (var file in Directory.GetFiles(folder)) yield return file;
            foreach (var dir in Directory.GetDirectories(folder))
                if (!IsLink(dir))
                    foreach (var file in FilesBelow(dir)) yield return file;
        }

        // Deletes empty folders below and including a folder, bottom up; junctions and folders with files stay.
        public static void DeleteEmptyFolders(string folder)
        {
            if (!Directory.Exists(folder) || IsLink(folder)) return;
            foreach (var dir in Directory.GetDirectories(folder)) DeleteEmptyFolders(dir);
            if (!Directory.EnumerateFileSystemEntries(folder).GetEnumerator().MoveNext())
            {
                try { Directory.Delete(folder, false); }
                catch (IOException) { }
            }
        }

        // Deletes the folder of a path and its parents while they are empty, up to (not including) the stop folder.
        public static void DeleteEmptyParents(string path, string stop)
        {
            var stopFull = Path.GetFullPath(stop).TrimEnd('\\');
            var dir = Directory.Exists(path) ? path : Path.GetDirectoryName(path);
            while (dir != null)
            {
                var full = Path.GetFullPath(dir).TrimEnd('\\');
                if (full.Length <= stopFull.Length || !full.StartsWith(stopFull + "\\", StringComparison.OrdinalIgnoreCase)) return;
                if (!Directory.Exists(full)) { dir = Path.GetDirectoryName(full); continue; }
                if (IsLink(full) || Directory.EnumerateFileSystemEntries(full).GetEnumerator().MoveNext()) return;
                try { Directory.Delete(full, false); }
                catch (IOException) { return; }
                dir = Path.GetDirectoryName(full);
            }
        }
    }
}
