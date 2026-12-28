using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;

namespace TarkovOverlay
{
    public static class StateStore
    {
        public static string GetFolder()
        {
            string appData = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
            string dir = Path.Combine(appData, "TarkovFleaOverlay");
            if (!Directory.Exists(dir))
            {
                Directory.CreateDirectory(dir);
            }
            return dir;
        }

        private static string GetStatePath()
        {
            return Path.Combine(GetFolder(), "state.json");
        }

        public static OverlayState Load()
        {
            try
            {
                string path = GetStatePath();
                if (File.Exists(path))
                {
                    string json = File.ReadAllText(path);
                    OverlayState loaded = JsonSerializer.Deserialize<OverlayState>(json);
                    if (loaded != null)
                    {
                        if (loaded.Opacity < 0.30 || loaded.Opacity > 1.0) loaded.Opacity = 0.92;
                        if (loaded.Width < 320) loaded.Width = 400;
                        if (loaded.Height < 260) loaded.Height = 460;
                        loaded.GameMode = TarkovApiService.NormalizeMode(loaded.GameMode);
                        if (loaded.HighlightPerSlotThreshold < 1000) loaded.HighlightPerSlotThreshold = 20000;
                        if (loaded.RecentSearches == null) loaded.RecentSearches = new List<string>();
                        if (loaded.LayersOn == null) loaded.LayersOn = new OverlayState().LayersOn;
                        if (loaded.LootTypes == null) loaded.LootTypes = new OverlayState().LootTypes;
                        if (!json.Contains("\"WelcomeSeen\"")) loaded.WelcomeSeen = true; // Used before the panel existed
                        return loaded;
                    }
                }
            }
            catch
            {
                // Fallback to default state
            }

            return new OverlayState();
        }

        public static void Save(OverlayState state)
        {
            try
            {
                string path = GetStatePath();
                string json = JsonSerializer.Serialize(state);
                // In two steps, so that a PC that turns off halfway does not lose the settings
                File.WriteAllText(path + ".tmp", json);
                File.Move(path + ".tmp", path, true);
            }
            catch
            {
                // Ignore transient I/O errors
            }
        }
    }
}
