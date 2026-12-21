using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;
using System.Text;

namespace ShipbreakerVR.Launcher
{
    [DataContract]
    internal sealed class InstalledFile
    {
        // Relative to the game folder, with backslashes.
        [DataMember(Order = 0)] public string Path { get; set; }
        [DataMember(Order = 1)] public long Size { get; set; }
        [DataMember(Order = 2)] public string Sha256 { get; set; }
    }

    // The installation record. It lives in the game folder, not next to the launcher, so a launcher that was deleted
    // and downloaded again (or one on another computer with the same game folder) knows exactly what to update and
    // remove. Two files:
    //   BepInEx\ShipbreakerVR-Installation.json   read by the launcher
    //   ShipbreakerVR-Installation.txt            the same for people: what is installed, what stays, how to remove it
    [DataContract]
    internal sealed class InstallRecord
    {
        public const string JsonFile = @"BepInEx\ShipbreakerVR-Installation.json";
        public const string TextFile = "ShipbreakerVR-Installation.txt";
        public const int CurrentFormat = 1;
        private const int HistoryLength = 50;

        [DataMember(Order = 0)] public int Format { get; set; } = CurrentFormat;
        [DataMember(Order = 1)] public string Mod { get; set; } = "ShipbreakerVR";
        [DataMember(Order = 2)] public string Version { get; set; }
        [DataMember(Order = 3)] public string Source { get; set; }
        [DataMember(Order = 4)] public string InstalledAt { get; set; }
        [DataMember(Order = 5)] public string LauncherVersion { get; set; }
        // BepInEx was in the game folder before the launcher first installed the mod (another mod brought it): then it
        // stays when the mod is removed.
        [DataMember(Order = 6)] public bool BepInExBefore { get; set; }
        [DataMember(Order = 7)] public List<InstalledFile> Files { get; set; } = new List<InstalledFile>();
        // Oldest first: "2026-12-17 00:20  installed 0.34.0 (launcher 0.1.0)".
        [DataMember(Order = 8)] public List<string> History { get; set; } = new List<string>();

        public void AddHistory(string line)
        {
            History = History ?? new List<string>();
            History.Add(DateTime.Now.ToString("yyyy-MM-dd HH:mm") + "  " + line);
            if (History.Count > HistoryLength) History.RemoveRange(0, History.Count - HistoryLength);
        }

        public static InstallRecord Read(string game)
        {
            var file = System.IO.Path.Combine(game, JsonFile);
            if (!File.Exists(file)) return null;
            try
            {
                using (var stream = File.OpenRead(file))
                {
                    var record = (InstallRecord)new DataContractJsonSerializer(typeof(InstallRecord)).ReadObject(stream);
                    if (record?.Files == null) return null;
                    record.History = record.History ?? new List<string>();
                    return record;
                }
            }
            catch (Exception) { return null; }
        }

        public void WriteJson(string game)
        {
            using (var stream = File.Create(System.IO.Path.Combine(game, JsonFile)))
            using (var writer = JsonReaderWriterFactory.CreateJsonWriter(stream, Encoding.UTF8, true, true))
                new DataContractJsonSerializer(typeof(InstallRecord)).WriteObject(writer, this);
        }

        public void WriteText(string game, string posterFolder)
        {
            File.WriteAllText(System.IO.Path.Combine(game, TextFile), Describe(game, posterFolder), new UTF8Encoding(true));
        }

        internal string Describe(string game, string posterFolder)
        {
            var t = new StringBuilder();
            void Line(string de, string en) => t.AppendLine(Loc.T(de, en));
            Line("ShipbreakerVR – Installationsdokumentation", "ShipbreakerVR – installation record");
            t.AppendLine("==========================================");
            Line("Diese Datei hat der ShipbreakerVR-Launcher angelegt. Bitte nicht löschen: Der Launcher liest die Angaben aus",
                "This file was written by the ShipbreakerVR launcher. Please do not delete it: the launcher reads the details from");
            Line($"{JsonFile} (gleicher Inhalt) und weiß so auch nach einem neuen Download, was er aktualisieren und entfernen muss.",
                $"{JsonFile} (same content), so even after a new download it knows what to update and remove.");
            t.AppendLine();
            Line($"Version:            {Version}", $"Version:            {Version}");
            Line($"Installiert am:     {InstalledAt}", $"Installed on:       {InstalledAt}");
            Line($"Quelle:             {Source}", $"Source:             {Source}");
            Line($"Launcher-Version:   {LauncherVersion}", $"Launcher version:   {LauncherVersion}");
            Line($"Spielordner:        {game}", $"Game folder:        {game}");
            Line($"Poster-Ordner:      {posterFolder}", $"Poster folder:      {posterFolder}");
            Line($"BepInEx schon vorher da: {(BepInExBefore ? "ja (bleibt beim Deinstallieren)" : "nein (kam mit der Mod)")}",
                $"BepInEx there before:   {(BepInExBefore ? "yes (stays on uninstall)" : "no (came with the mod)")}");
            t.AppendLine();
            Line("Bleibt beim Aktualisieren und Deinstallieren immer erhalten:", "Always kept when updating or uninstalling:");
            Line($"  - Einstellungen:  BepInEx\\config (die Datei {LauncherConfig.ConfigFile} nur auf ausdrücklichen Wunsch gelöscht)",
                $"  - settings:       BepInEx\\config (the file {LauncherConfig.ConfigFile} is only deleted when asked)");
            Line($"  - eigene Poster:  {ModInstaller.PosterFolder}", $"  - own posters:    {ModInstaller.PosterFolder}");
            Line("  - Spielstände:    liegen nicht im Spielordner, sondern in %USERPROFILE%\\AppData\\LocalLow\\Blackbird Interactive",
                "  - save games:     not in the game folder, but in %USERPROFILE%\\AppData\\LocalLow\\Blackbird Interactive");
            t.AppendLine();
            Line("Deinstallieren: im Launcher auf „Deinstallieren“. Von Hand: das Spiel beenden und die unten aufgeführten Dateien",
                "Uninstall: \"Uninstall\" in the launcher. By hand: quit the game and delete the files listed below, the folder");
            Line($"löschen, dazu den Ordner {ModInstaller.PluginFolder}, diese Datei und {JsonFile}.",
                $"{ModInstaller.PluginFolder}, this file and {JsonFile}.");
            t.AppendLine();
            Line($"Installierte Dateien ({Files.Count}), mit Größe und SHA-256:", $"Installed files ({Files.Count}), with size and SHA-256:");
            foreach (var f in Files.OrderBy(f => f.Path, StringComparer.OrdinalIgnoreCase))
                t.AppendLine($"  {f.Path}  ({f.Size} B)  {f.Sha256}");
            t.AppendLine();
            Line("Verlauf:", "History:");
            foreach (var h in History) t.AppendLine("  " + h);
            return t.ToString();
        }
    }
}
