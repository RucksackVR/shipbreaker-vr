using System;
using System.Collections.Generic;
using System.IO;

namespace ShipbreakerVR.Launcher
{
    // Every file the launcher removes or overwrites in the game folder is first moved into a backup folder next to it
    // (same drive, so moving is instant). If anything fails, Rollback puts the game folder back as it was; Commit
    // deletes the backup.
    internal sealed class FileTransaction
    {
        private enum Kind { Created, MovedFile, MovedFolder }

        private readonly List<(Kind kind, string rel)> journal = new List<(Kind, string)>();
        private readonly string game;

        public string BackupRoot { get; }

        public FileTransaction(string game)
        {
            this.game = game;
            BackupRoot = Path.Combine(game, BackupFolderName, DateTime.Now.ToString("yyyyMMdd-HHmmss-fff"));
        }

        public const string BackupFolderName = "ShipbreakerVR-launcher-backup";

        private string Live(string rel) => Path.Combine(game, rel);
        private string Saved(string rel) => Path.Combine(BackupRoot, rel);

        // Moves a file away, if it is there.
        public void RemoveFile(string rel)
        {
            var live = Live(rel);
            if (!File.Exists(live)) return;
            File.SetAttributes(live, FileAttributes.Normal);
            if (File.Exists(Saved(rel)))
            {
                // The original is already in the backup; what lies there now was written by this transaction.
                File.Delete(live);
                return;
            }
            Directory.CreateDirectory(Path.GetDirectoryName(Saved(rel)));
            File.Move(live, Saved(rel));
            journal.Add((Kind.MovedFile, rel));
        }

        // Moves a whole folder away, if it is there. Junctions inside move as links, their targets stay untouched.
        public void RemoveFolder(string rel)
        {
            var live = Live(rel);
            if (!Directory.Exists(live) || FileOps.IsLink(live)) return;
            if (Directory.Exists(Saved(rel)))
            {
                // Some of its files are in the backup already: move the rest one by one.
                foreach (var file in FileOps.FilesBelow(live))
                    RemoveFile(Path.Combine(rel, file.Substring(live.Length).TrimStart('\\')));
                FileOps.DeleteEmptyFolders(live);
                return;
            }
            Directory.CreateDirectory(Path.GetDirectoryName(Saved(rel)));
            Directory.Move(live, Saved(rel));
            journal.Add((Kind.MovedFolder, rel));
        }

        // Call before writing a file: an existing one is kept in the backup, a new one is deleted again on rollback.
        public void BeforeWrite(string rel)
        {
            if (File.Exists(Live(rel))) RemoveFile(rel);
            else journal.Add((Kind.Created, rel));
            Directory.CreateDirectory(Path.GetDirectoryName(Live(rel)));
        }

        public void Rollback()
        {
            for (var i = journal.Count - 1; i >= 0; i--)
            {
                var (kind, rel) = journal[i];
                try
                {
                    switch (kind)
                    {
                        case Kind.Created:
                            if (File.Exists(Live(rel))) File.Delete(Live(rel));
                            break;
                        case Kind.MovedFile:
                            Directory.CreateDirectory(Path.GetDirectoryName(Live(rel)));
                            if (File.Exists(Live(rel))) File.Delete(Live(rel));
                            File.Move(Saved(rel), Live(rel));
                            break;
                        case Kind.MovedFolder:
                            if (Directory.Exists(Live(rel))) FileOps.DeleteTree(Live(rel));
                            Directory.CreateDirectory(Path.GetDirectoryName(Live(rel)));
                            Directory.Move(Saved(rel), Live(rel));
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
            if (!keepBackup) FileOps.DeleteTree(BackupRoot);
            FileOps.DeleteEmptyParents(BackupRoot, game);
        }

        private bool keepBackup;

        public void Commit()
        {
            journal.Clear();
            FileOps.DeleteTree(BackupRoot);
            FileOps.DeleteEmptyParents(BackupRoot, game);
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
