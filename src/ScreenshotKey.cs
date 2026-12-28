using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Windows.Input;

namespace TarkovOverlay
{
    // Reads the "Take screenshot" key from Tarkov's own settings file, and changes it when the user asks for that.
    // Only this one key is ever written, never while Tarkov runs, and the file as it was is kept beside it.
    public static class ScreenshotKey
    {
        public const string BackupSuffix = ".before-overlay.bak";

        private static readonly Regex KeyRegex = new Regex(
            @"(""keyName""\s*:\s*""MakeScreenshot""\s*,\s*""variants""\s*:\s*\[\s*\{[^{}\[\]]*""keyCode""\s*:\s*\[)([^\[\]]*)(\])",
            RegexOptions.Compiled);

        public static string SettingsFile = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
            "Battlestate Games", "Escape from Tarkov", "Settings", "Control.ini");

        public static Func<bool> IsGameRunning = delegate
        {
            foreach (string name in new string[] { "EscapeFromTarkov", "EscapeFromTarkov_BE" })
            {
                Process[] found = Process.GetProcessesByName(name);
                foreach (Process p in found) p.Dispose();
                if (found.Length > 0) return true;
            }
            return false;
        };

        // The names Tarkov uses, or null for a key that is no good: it types text, moves the stash or belongs to Windows
        public static string NameOf(Key key)
        {
            if (key >= Key.F1 && key <= Key.F12) return "F" + (key - Key.F1 + 1);
            if (key >= Key.NumPad0 && key <= Key.NumPad9) return "Keypad" + (key - Key.NumPad0);
            if (key == Key.Insert) return "Insert";
            if (key == Key.Pause) return "Pause";
            if (key == Key.Scroll) return "ScrollLock";
            return null;
        }

        public static string Label(string name)
        {
            if (string.IsNullOrEmpty(name)) return "not set";
            if (name == "SysReq" || name == "Print") return "PrintScreen";
            if (name.StartsWith("Keypad", StringComparison.Ordinal)) return "Numpad " + name.Substring(6);
            if (name.StartsWith("Alpha", StringComparison.Ordinal)) return name.Substring(5);
            return name;
        }

        // Null when the file is missing or does not look as expected; "" when no key is set
        public static string Current()
        {
            try { return Find(File.ReadAllText(SettingsFile)); }
            catch { return null; }
        }

        private static string Find(string text)
        {
            using (JsonDocument doc = JsonDocument.Parse(text))
            {
                foreach (JsonElement binding in doc.RootElement.GetProperty("keyBindings").EnumerateArray())
                {
                    if (binding.GetProperty("keyName").GetString() != "MakeScreenshot") continue;
                    foreach (JsonElement variant in binding.GetProperty("variants").EnumerateArray())
                    {
                        List<string> keys = new List<string>();
                        foreach (JsonElement k in variant.GetProperty("keyCode").EnumerateArray()) keys.Add(k.GetString());
                        if (keys.Count > 0) return string.Join("+", keys);
                    }
                    return "";
                }
            }
            return null;
        }

        // Whether Tarkov itself uses this key for anything
        public static bool UsedByTarkov(string name)
        {
            try { return File.ReadAllText(SettingsFile).Contains("\"" + name + "\""); }
            catch { return false; }
        }

        // Returns null when it worked, otherwise what to tell the user
        public static string Change(string name)
        {
            if (IsGameRunning()) return "Close Tarkov first, then change the key here. Tarkov writes its own settings while it runs.";
            if (!File.Exists(SettingsFile)) return "Tarkov's settings were not found. Start Tarkov once, close it and try again.";
            try
            {
                byte[] bytes = File.ReadAllBytes(SettingsFile);
                bool bom = bytes.Length > 2 && bytes[0] == 0xEF && bytes[1] == 0xBB && bytes[2] == 0xBF;
                string text = File.ReadAllText(SettingsFile);
                MatchCollection found = KeyRegex.Matches(text);
                if (found.Count != 1 || Find(text) == null) return "Tarkov's settings file looks different than expected, so it was left alone. Set the key in Tarkov: Settings > Controls.";
                if (Find(text) == name) return null;

                Match m = found[0];
                string rest = text.Remove(m.Index, m.Length);
                if (rest.Contains("\"" + name + "\"")) return Label(name) + " already does something else in Tarkov. Press another key.";

                string old = m.Groups[2].Value, oldKey = old.Trim(); // The line breaks around it stay
                int at = m.Groups[2].Index + (oldKey.Length > 0 ? old.IndexOf(oldKey, StringComparison.Ordinal) : 0);
                string changed = text.Substring(0, at) + "\"" + name + "\"" + text.Substring(at + oldKey.Length);
                if (Find(changed) != name) return "The key could not be changed. Set it in Tarkov: Settings > Controls.";

                string backup = SettingsFile + BackupSuffix;
                if (!File.Exists(backup)) File.Copy(SettingsFile, backup); // The first one: how it was before the overlay
                // In two steps, so that a PC that turns off halfway does not leave half a file
                string temp = SettingsFile + ".overlay.tmp";
                File.WriteAllText(temp, changed, new UTF8Encoding(bom));
                File.Move(temp, SettingsFile, true);
                return null;
            }
            catch (Exception ex)
            {
                return "The key could not be changed: " + ex.Message;
            }
        }
    }
}
