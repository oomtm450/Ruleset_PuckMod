using Codebase;
using Newtonsoft.Json;
using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace oomtm450PuckMod_Ruleset.UI.RefUI.Components {
    /// <summary>
    /// Persists <see cref="RefModeSettings"/> (theme and layout of the panels) in oomtm450_ruleset_refui.json, in the config
    /// folder of the game next to the client config of the mod. Reading and checking the file is
    /// <see cref="SettingsParser"/>'s job; this class does the file I/O.
    /// The standalone RefModeUI mod kept the same settings in RefModeUI_Settings.json next to Puck.exe : the first load copies them.
    /// </summary>
    public static class SettingsStore {
        private static readonly string ConfigFolderPath = Path.Combine(Path.GetFullPath("."), "config");

        private const string FileName = Constants.MOD_NAME + "_refui.json";

        /// <summary>File of the standalone RefModeUI mod. It is only read, never changed or deleted.</summary>
        private const string StandaloneModFileName = "RefModeUI_Settings.json";

        private static RefModeSettings _settings;

        public static string FilePath => Path.Combine(ConfigFolderPath, FileName);

        /// <summary>Application.dataPath is &lt;Puck&gt;/Puck_Data, so its parent holds Puck.exe.</summary>
        private static string StandaloneModFilePath => Path.Combine(Path.GetDirectoryName(Application.dataPath) ?? ".", StandaloneModFileName);

        public static bool LightTheme {
            get => Current.LightTheme;
            set {
                if (Current.LightTheme == value) return;
                Current.LightTheme = value;
                Save();
            }
        }

        public static IReadOnlyDictionary<string, PanelLayout> Layout => Current.Layout;

        /// <summary>
        /// Updates the given panels and keeps every other saved entry, so a panel that isn't loaded
        /// (removed, or added by a newer version) keeps its layout, and unknown fields survive.
        /// </summary>
        public static void SaveLayout(IDictionary<string, PanelLayout> panels) {
            Dictionary<string, PanelLayout> layout = Current.Layout;
            foreach (KeyValuePair<string, PanelLayout> panel in panels) {
                if (layout.TryGetValue(panel.Key, out PanelLayout old) && panel.Value.Extra == null)
                    panel.Value.Extra = old.Extra;
                layout[panel.Key] = panel.Value;
            }
            Save();
        }

        /// <summary>Back to the default layout for every panel. The theme and other settings stay.</summary>
        public static void ClearLayout() {
            Current.Layout.Clear();
            Save();
        }

        private static RefModeSettings Current => _settings ?? (_settings = Load());

        private static RefModeSettings Load() {
            try {
                string path = FilePath;
                bool fromStandaloneMod = false;
                if (!File.Exists(path) && File.Exists(StandaloneModFilePath)) {
                    path = StandaloneModFilePath;
                    fromStandaloneMod = true;
                }

                var file = new FileInfo(path);
                if (!file.Exists) return new RefModeSettings();
                // Checked before reading so a huge file is never loaded into memory.
                if (file.Length > SettingsParser.MaxFileChars * 4L) {
                    RefUILog.LogWarning($"{path} is too large ({file.Length} bytes); using the default settings.");
                    return new RefModeSettings();
                }

                RefModeSettings settings = SettingsParser.Parse(File.ReadAllText(path),
                    message => RefUILog.LogWarning(message), out bool needsRewrite);
                if (fromStandaloneMod) {
                    if (Write(settings))
                        RefUILog.Log($"Copied the theme and layout of the RefModeUI mod from {path} to {FilePath}.");
                }
                else if (needsRewrite && Write(settings))
                    RefUILog.Log($"Settings file cleaned up and saved (version {settings.Version}).");
                return settings;
            }
            catch (Exception ex) {
                RefUILog.LogWarning($"{FilePath} could not be read, using the default settings.\n{ex.Message}");
                return new RefModeSettings();
            }
        }

        private static void Save() => Write(Current);

        private static bool Write(RefModeSettings settings) {
            try {
                if (!Directory.Exists(ConfigFolderPath))
                    Directory.CreateDirectory(ConfigFolderPath);

                // Write to a temp file first so a crash mid-write can't leave a half-written file.
                string tmp = FilePath + ".tmp";
                File.WriteAllText(tmp, JsonConvert.SerializeObject(settings, Formatting.Indented));
                if (File.Exists(FilePath)) File.Delete(FilePath);
                File.Move(tmp, FilePath);
                return true;
            }
            catch (Exception ex) {
                RefUILog.LogWarning($"Settings could not be saved to {FilePath}.\n{ex.Message}");
                return false;
            }
        }
    }
}
