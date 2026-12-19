using System;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using Microsoft.Win32.SafeHandles;

namespace ShipbreakerVR.Launcher
{
    // The folder for the mod's own posters. The mod reads BepInEx\ShipbreakerVR-Poster in the game folder; to let the
    // pictures live anywhere (Pictures, Downloads, OneDrive, ...), that folder becomes a junction to the folder the
    // player picks. That works with every release of the mod, needs no administrator, and removing the junction never
    // touches the pictures.
    internal static class PosterFolder
    {
        private static readonly string[] PictureTypes = { ".png", ".jpg", ".jpeg" };

        public static string GamePath(string game) => Path.Combine(game, ModInstaller.PosterFolder);

        public static string Suggested => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyPictures), "ShipbreakerVR-Poster");

        // Where the pictures really are: the junction's target, or the folder in the game folder itself.
        public static string Current(string game)
        {
            var path = GamePath(game);
            if (Directory.Exists(path) && FileOps.IsLink(path)) return JunctionTarget(path) ?? path;
            return path;
        }

        public static bool IsRedirected(string game)
        {
            var path = GamePath(game);
            return Directory.Exists(path) && FileOps.IsLink(path);
        }

        public static int PictureCount(string folder)
        {
            try
            {
                return Directory.Exists(folder)
                    ? Directory.GetFiles(folder).Count(f => PictureTypes.Contains(Path.GetExtension(f).ToLowerInvariant()))
                    : 0;
            }
            catch (Exception) { return 0; }
        }

        // Points the game's poster folder to another folder. Pictures still lying in the game's own poster folder move
        // along, so nothing stays behind hidden under the junction.
        public static string Redirect(string game, string target)
        {
            target = Path.GetFullPath(target).TrimEnd('\\');
            // A folder, not a whole drive: checked before anything is moved.
            if (target.Length < 4 || target[1] != ':')
                throw new LauncherException(Loc.T("Bitte einen Ordner auf einem Laufwerk dieses PCs wählen, kein ganzes Laufwerk und keinen Netzwerkordner.",
                    "Please choose a folder on a drive of this PC, not a whole drive and not a network folder."));
            var link = GamePath(game);
            var gameFull = Path.GetFullPath(game).TrimEnd('\\');
            if (target.StartsWith(gameFull + "\\", StringComparison.OrdinalIgnoreCase))
                throw new LauncherException(Loc.T("Bitte einen Ordner außerhalb des Spielordners wählen.", "Please choose a folder outside the game folder."));
            if (new Uri(target).IsUnc)
                throw new LauncherException(Loc.T("Netzwerkordner gehen leider nicht, bitte einen Ordner auf einem Laufwerk dieses PCs wählen.",
                    "Network folders do not work, please choose a folder on a drive of this PC."));
            Directory.CreateDirectory(target);

            var report = "";
            if (Directory.Exists(link))
            {
                if (FileOps.IsLink(link))
                {
                    if (string.Equals(JunctionTarget(link)?.TrimEnd('\\'), target, StringComparison.OrdinalIgnoreCase)) return "";
                    Directory.Delete(link, false); // the junction only
                }
                else
                {
                    var moved = 0;
                    var kept = 0;
                    foreach (var file in Directory.GetFiles(link))
                    {
                        var to = Path.Combine(target, Path.GetFileName(file));
                        if (File.Exists(to)) { kept++; continue; }
                        File.Move(file, to);
                        moved++;
                    }
                    if (kept > 0 || Directory.EnumerateFileSystemEntries(link).Any())
                        throw new LauncherException(Loc.T(
                            $"Im bisherigen Poster-Ordner liegen noch Dateien, die es im neuen Ordner schon gibt ({kept}). Bitte im Ordner\n{link}\naufräumen und erneut versuchen.",
                            $"The old poster folder still holds files that already exist in the new folder ({kept}). Please tidy up\n{link}\nand try again."));
                    Directory.Delete(link, false);
                    if (moved > 0) report = Loc.T($"{moved} Datei(en) in den neuen Ordner verschoben.", $"Moved {moved} file(s) to the new folder.");
                }
            }
            Directory.CreateDirectory(Path.GetDirectoryName(link));
            CreateJunction(link, target);
            return report;
        }

        // Back to a plain folder in the game folder. The pictures stay where they are.
        public static void Reset(string game)
        {
            var link = GamePath(game);
            if (Directory.Exists(link) && FileOps.IsLink(link)) Directory.Delete(link, false);
            Directory.CreateDirectory(link);
        }

        public static void Open(string game)
        {
            var folder = Current(game);
            Directory.CreateDirectory(folder);
            // Windows' own Explorer by its full path: a bare "explorer.exe" is looked for next to the launcher and in the
            // current folder first, where anything could lie under that name.
            var explorer = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "explorer.exe");
            Process.Start(new ProcessStartInfo(explorer, "\"" + folder + "\"") { UseShellExecute = false });
        }

        // A shortcut to the poster folder on the desktop. Only this one shortcut, by its name, is ever written or deleted.
        public static string ShortcutPath => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), "ShipbreakerVR Poster.lnk");

        public static bool ShortcutExists => File.Exists(ShortcutPath);

        public static void DeleteShortcut()
        {
            if (File.Exists(ShortcutPath)) File.Delete(ShortcutPath);
        }

        // After the folder moved: an existing shortcut follows it.
        public static void UpdateShortcut(string game)
        {
            if (ShortcutExists) DesktopShortcut(game);
        }

        public static string DesktopShortcut(string game)
        {
            var folder = Current(game);
            Directory.CreateDirectory(folder);
            var lnk = ShortcutPath;
            var shellType = Type.GetTypeFromProgID("WScript.Shell");
            var shell = Activator.CreateInstance(shellType);
            try
            {
                var shortcut = shellType.InvokeMember("CreateShortcut", BindingFlags.InvokeMethod, null, shell, new object[] { lnk });
                var type = shortcut.GetType();
                type.InvokeMember("TargetPath", BindingFlags.SetProperty, null, shortcut, new object[] { folder });
                type.InvokeMember("Description", BindingFlags.SetProperty, null, shortcut, new object[] { "ShipbreakerVR – own posters" });
                type.InvokeMember("Save", BindingFlags.InvokeMethod, null, shortcut, null);
                Marshal.FinalReleaseComObject(shortcut);
            }
            finally
            {
                Marshal.FinalReleaseComObject(shell);
            }
            return lnk;
        }

        // --- Junctions ---

        // Makes `link` (which must not exist) a junction to `target`, through Windows itself (FSCTL_SET_REPARSE_POINT):
        // no other program is started for it. (It was `cmd /c mklink /J`; a bare "cmd.exe" is looked for next to the
        // launcher first, and the command line would have expanded a folder name like %NAME%.)
        internal static void CreateJunction(string link, string target)
        {
            const uint GenericWrite = 0x40000000, ShareAll = 7, OpenExisting = 3;
            const uint BackupSemantics = 0x02000000, OpenReparsePoint = 0x00200000;
            if (Directory.Exists(link) || File.Exists(link))
                throw new LauncherException(Loc.T($"Der Poster-Ordner konnte nicht verknüpft werden: {link} gibt es schon.", $"Could not link the poster folder: {link} exists already."));
            target = Path.GetFullPath(target).TrimEnd('\\');
            if (target.Length < 3 || target[1] != ':' || !char.IsLetter(target[0]))
                throw new LauncherException(Loc.T("Bitte einen Ordner auf einem Laufwerk dieses PCs wählen, kein ganzes Laufwerk.", "Please choose a folder on a drive of this PC, not a whole drive."));
            Directory.CreateDirectory(link);
            try
            {
                // REPARSE_DATA_BUFFER for a mount point: tag(4) length(2) reserved(2), then the substitute name's and
                // the print name's offset and length (2 bytes each), then both names, each with its end mark.
                var substitute = Encoding.Unicode.GetBytes(@"\??\" + target);
                var print = Encoding.Unicode.GetBytes(target);
                var names = substitute.Length + 2 + print.Length + 2;
                var buffer = new byte[16 + names];
                BitConverter.GetBytes(IoReparseTagMountPoint).CopyTo(buffer, 0);
                BitConverter.GetBytes((ushort)(8 + names)).CopyTo(buffer, 4);
                BitConverter.GetBytes((ushort)0).CopyTo(buffer, 8);
                BitConverter.GetBytes((ushort)substitute.Length).CopyTo(buffer, 10);
                BitConverter.GetBytes((ushort)(substitute.Length + 2)).CopyTo(buffer, 12);
                BitConverter.GetBytes((ushort)print.Length).CopyTo(buffer, 14);
                substitute.CopyTo(buffer, 16);
                print.CopyTo(buffer, 16 + substitute.Length + 2);
                using (var handle = CreateFile(link, GenericWrite, ShareAll, IntPtr.Zero, OpenExisting, BackupSemantics | OpenReparsePoint, IntPtr.Zero))
                {
                    if (handle.IsInvalid) throw new Win32Exception();
                    if (!SetReparsePoint(handle, FsctlSetReparsePoint, buffer, buffer.Length, IntPtr.Zero, 0, out _, IntPtr.Zero)) throw new Win32Exception();
                }
                if (!FileOps.IsLink(link)) throw new IOException("no junction was made");
            }
            catch (Exception e) when (e is Win32Exception || e is IOException || e is UnauthorizedAccessException)
            {
                // The empty folder made for it goes again; a plain folder is put there by the caller's next step or by Reset.
                try { if (Directory.Exists(link) && !FileOps.IsLink(link) && !Directory.EnumerateFileSystemEntries(link).Any()) Directory.Delete(link, false); }
                catch (Exception) { }
                Directory.CreateDirectory(link);
                throw new LauncherException(Loc.T($"Der Poster-Ordner konnte nicht verknüpft werden: {e.Message}", $"Could not link the poster folder: {e.Message}"));
            }
        }

        private const uint FsctlSetReparsePoint = 0x000900A4;

        [DllImport("kernel32.dll", EntryPoint = "DeviceIoControl", SetLastError = true)]
        private static extern bool SetReparsePoint(SafeFileHandle device, uint code, byte[] inBuffer, int inSize, IntPtr outBuffer, int outSize, out int returned, IntPtr overlapped);

        private const uint FsctlGetReparsePoint = 0x000900A8;
        private const uint IoReparseTagMountPoint = 0xA0000003;
        private const uint IoReparseTagSymlink = 0xA000000C;

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern SafeFileHandle CreateFile(string name, uint access, uint share, IntPtr security, uint creation, uint flags, IntPtr template);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool DeviceIoControl(SafeFileHandle device, uint code, IntPtr inBuffer, int inSize, IntPtr outBuffer, int outSize, out int returned, IntPtr overlapped);

        // The target of a junction (or directory symbolic link), or null.
        internal static string JunctionTarget(string link)
        {
            const uint FileReadAttributes = 0x80, ShareAll = 7, OpenExisting = 3;
            const uint BackupSemantics = 0x02000000, OpenReparsePoint = 0x00200000;
            using (var handle = CreateFile(link, FileReadAttributes, ShareAll, IntPtr.Zero, OpenExisting, BackupSemantics | OpenReparsePoint, IntPtr.Zero))
            {
                if (handle.IsInvalid) return null;
                const int size = 16 * 1024;
                var buffer = Marshal.AllocHGlobal(size);
                try
                {
                    if (!DeviceIoControl(handle, FsctlGetReparsePoint, IntPtr.Zero, 0, buffer, size, out _, IntPtr.Zero))
                        throw new Win32Exception();
                    var tag = (uint)Marshal.ReadInt32(buffer, 0);
                    // REPARSE_DATA_BUFFER: tag(4) length(2) reserved(2), then SubstituteName offset/length,
                    // PrintName offset/length (2 bytes each); symbolic links have 4 more bytes of flags.
                    int pathStart;
                    if (tag == IoReparseTagMountPoint) pathStart = 16;
                    else if (tag == IoReparseTagSymlink) pathStart = 20;
                    else return null;
                    int subOffset = Marshal.ReadInt16(buffer, 8), subLength = Marshal.ReadInt16(buffer, 10);
                    int printOffset = Marshal.ReadInt16(buffer, 12), printLength = Marshal.ReadInt16(buffer, 14);
                    var bytes = new byte[size];
                    Marshal.Copy(buffer, bytes, 0, size);
                    var print = Encoding.Unicode.GetString(bytes, pathStart + printOffset, printLength);
                    if (print.Length > 0) return print;
                    var sub = Encoding.Unicode.GetString(bytes, pathStart + subOffset, subLength);
                    return sub.StartsWith(@"\??\") ? sub.Substring(4) : sub;
                }
                catch (Win32Exception) { return null; }
                finally { Marshal.FreeHGlobal(buffer); }
            }
        }
    }
}
