using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;

namespace KjanGamma
{
    internal sealed class ScreenAdjustment
    {
        public double Gamma = 1.0;
        public double Brightness = 0.0;
        public double Contrast = 1.0;

        public bool IsDefault =>
            Math.Abs(Gamma - 1.0) < 0.0001 && Math.Abs(Brightness) < 0.0001 && Math.Abs(Contrast - 1.0) < 0.0001;

        public void Reset()
        {
            Gamma = 1.0;
            Brightness = 0.0;
            Contrast = 1.0;
        }
    }

    /// <summary>Settings stored in %APPDATA%\kjan-gamma\settings.ini.</summary>
    internal sealed class AppSettings
    {
        private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;
        private readonly Dictionary<string, ScreenAdjustment> screens =
            new Dictionary<string, ScreenAdjustment>(StringComparer.OrdinalIgnoreCase);

        public bool Enabled = true;

        public static string FilePath => Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "kjan-gamma", "settings.ini");

        public ScreenAdjustment Get(string screenKey)
        {
            if (!screens.TryGetValue(screenKey, out var adjustment))
            {
                adjustment = new ScreenAdjustment();
                screens[screenKey] = adjustment;
            }
            return adjustment;
        }

        public void ResetAll()
        {
            foreach (var s in screens.Values) s.Reset();
        }

        public static AppSettings Load()
        {
            var settings = new AppSettings();
            try
            {
                if (!File.Exists(FilePath)) return settings;
                foreach (string raw in File.ReadAllLines(FilePath, Encoding.UTF8))
                {
                    string line = raw.Trim();
                    if (line.Length == 0 || line.StartsWith("#")) continue;

                    int eq = line.IndexOf('=');
                    if (eq < 0) continue;
                    string name = line.Substring(0, eq).Trim();
                    string value = line.Substring(eq + 1).Trim();

                    if (name == "enabled")
                    {
                        settings.Enabled = value != "false" && value != "0";
                    }
                    else if (name == "screen")
                    {
                        // screen=<key>|<gamma>|<brightness>|<contrast>
                        string[] parts = value.Split('|');
                        if (parts.Length < 4) continue;
                        var a = settings.Get(parts[0]);
                        a.Gamma = Clamp(ParseOr(parts[1], 1.0), 0.1, 5.0);
                        a.Brightness = Clamp(ParseOr(parts[2], 0.0), -1.0, 1.0);
                        a.Contrast = Clamp(ParseOr(parts[3], 1.0), 0.1, 3.0);
                    }
                }
            }
            catch (Exception)
            {
                // A broken settings file should not stop the app; start from defaults.
            }
            return settings;
        }

        public void Save()
        {
            try
            {
                var sb = new StringBuilder();
                sb.AppendLine("# kjan-gamma settings");
                sb.AppendLine("enabled=" + (Enabled ? "true" : "false"));
                foreach (var kv in screens)
                {
                    if (kv.Value.IsDefault) continue;
                    sb.AppendLine(string.Format(Inv, "screen={0}|{1:0.00}|{2:0.00}|{3:0.00}",
                        kv.Key, kv.Value.Gamma, kv.Value.Brightness, kv.Value.Contrast));
                }

                Directory.CreateDirectory(Path.GetDirectoryName(FilePath));
                string temp = FilePath + ".tmp";
                File.WriteAllText(temp, sb.ToString(), new UTF8Encoding(false));
                if (File.Exists(FilePath)) File.Replace(temp, FilePath, null);
                else File.Move(temp, FilePath);
            }
            catch (Exception)
            {
                // Save failures are ignored; the current settings stay in memory.
            }
        }

        private static double ParseOr(string s, double fallback) =>
            double.TryParse(s, NumberStyles.Float, Inv, out double v) ? v : fallback;

        private static double Clamp(double v, double min, double max) => Math.Max(min, Math.Min(max, v));
    }
}
