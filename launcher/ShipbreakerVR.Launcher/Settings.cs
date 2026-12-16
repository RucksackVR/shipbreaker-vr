using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;

namespace ShipbreakerVR.Launcher
{
    // The launcher's own settings: key=value lines in %APPDATA%\ShipbreakerVR-Launcher\settings.ini, so the exe can
    // lie anywhere, also where it cannot write.
    internal sealed class Settings
    {
        private readonly string file;
        private readonly Dictionary<string, string> values = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        public Settings(string file)
        {
            this.file = file;
            if (!File.Exists(file)) return;
            foreach (var line in File.ReadAllLines(file, Encoding.UTF8))
            {
                var trimmed = line.Trim();
                if (trimmed.Length == 0 || trimmed.StartsWith("#") || trimmed.StartsWith(";")) continue;
                var eq = trimmed.IndexOf('=');
                if (eq <= 0) continue;
                values[trimmed.Substring(0, eq).Trim()] = trimmed.Substring(eq + 1).Trim();
            }
        }

        public static Settings Load() => new Settings(Path.Combine(LauncherConfig.DataFolder, "settings.ini"));

        public string Get(string key) => values.TryGetValue(key, out var v) ? v : null;

        public bool GetBool(string key) => string.Equals(Get(key), "true", StringComparison.OrdinalIgnoreCase);

        public void Set(string key, string value)
        {
            if (string.IsNullOrEmpty(value)) values.Remove(key);
            else values[key] = value;
            Save();
        }

        private void Save()
        {
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(file));
                File.WriteAllLines(file, values.OrderBy(v => v.Key, StringComparer.OrdinalIgnoreCase).Select(v => v.Key + "=" + v.Value), Encoding.UTF8);
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }
    }
}
