using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using System;
using System.Collections.Generic;
using System.IO;

namespace oomtm450PuckMod_Ruleset.UI.RefUI.Components {
    /// <summary>
    /// Turns the text of the settings file into <see cref="RefModeSettings"/>, trusting nothing:
    /// the file is hand-editable, so every field is checked on its own. A bad field falls back to its
    /// default (and is reported) instead of throwing away the whole file. No Unity dependencies, so it
    /// can be tested outside the game.
    /// </summary>
    public static class SettingsParser {
        /// <summary>Bump this, and add a step to <see cref="Migrations"/>, when a saved field is renamed or reshaped.</summary>
        public const int CurrentVersion = 1;

        /// <summary>Files larger than this are ignored. A real one is a few KB.</summary>
        public const int MaxFileChars = 256 * 1024;

        /// <summary>The UI has about ten panels; anything past this many entries is ignored.</summary>
        public const int MaxPanels = 64;

        public const int MaxPanelNameLength = 64;

        /// <summary>Saved positions are clamped on screen when applied; this only rejects absurd values.</summary>
        public const float MaxCoordinate = 100000f;

        private const int MaxJsonDepth = 32;

        private static readonly JsonLoadSettings LoadSettings = new JsonLoadSettings {
            CommentHandling = CommentHandling.Ignore,
            DuplicatePropertyNameHandling = DuplicatePropertyNameHandling.Replace, // last one wins
        };

        /// <summary>
        /// Migrations[n] upgrades a version-n file to version n + 1, editing the raw JSON before it is
        /// read. Example for a future version 2 that renamed "lightTheme" to "theme":
        ///   { 1, json => { json["theme"] = json["lightTheme"]?.Type == JTokenType.Boolean &amp;&amp; (bool)json["lightTheme"] ? "light" : "dark"; json.Remove("lightTheme"); } },
        /// </summary>
        private static readonly Dictionary<int, Action<JObject>> Migrations = new Dictionary<int, Action<JObject>> {
        };

        /// <param name="text">File contents.</param>
        /// <param name="warn">Receives one message per problem found.</param>
        /// <param name="needsRewrite">True when the file should be written back: it was upgraded or had bad values removed.</param>
        public static RefModeSettings Parse(string text, Action<string> warn, out bool needsRewrite) {
            needsRewrite = false;
            if (string.IsNullOrWhiteSpace(text)) return new RefModeSettings();

            if (text.Length > MaxFileChars) {
                warn($"Settings file is too large ({text.Length} characters, max {MaxFileChars}); using the default settings.");
                return new RefModeSettings();
            }

            JObject json;
            try {
                using (var reader = new JsonTextReader(new StringReader(text)) { MaxDepth = MaxJsonDepth, DateParseHandling = DateParseHandling.None }) {
                    // Skip comments before the root, then load it with comments inside ignored.
                    do {
                        if (!reader.Read()) {
                            warn("Settings file has no content; using the default settings.");
                            return new RefModeSettings();
                        }
                    } while (reader.TokenType == JsonToken.Comment);
                    JToken root = JToken.ReadFrom(reader, LoadSettings);
                    while (reader.Read()) {
                        if (reader.TokenType != JsonToken.Comment)
                            throw new JsonReaderException($"Unexpected content after the settings object, line {reader.LineNumber}.");
                    }
                    json = root as JObject;
                    if (json == null) {
                        warn($"Settings file must be a JSON object, found {root.Type}; using the default settings.");
                        return new RefModeSettings();
                    }
                }
            }
            catch (Exception ex) when (ex is JsonException || ex is InvalidCastException) {
                warn($"Settings file is not valid JSON; using the default settings.\n{ex.Message}");
                return new RefModeSettings();
            }

            bool sanitized = false;
            void Bad(string message) { sanitized = true; warn(message); }

            // ---- version + migrations ----
            int version = 1;
            if (json.TryGetValue("version", out JToken versionToken)) {
                if (!TryGetInt(versionToken, out version) || version < 1) {
                    Bad($"Settings \"version\" is invalid ({Describe(versionToken)}); treating the file as version 1.");
                    version = 1;
                }
            }

            for (; version < CurrentVersion; version++) {
                needsRewrite = true;
                if (!Migrations.TryGetValue(version, out Action<JObject> step)) continue;
                try {
                    step(json);
                }
                catch (Exception ex) {
                    warn($"Settings upgrade from version {version} failed; using the default settings.\n{ex.Message}");
                    return new RefModeSettings();
                }
            }

            // A file from a newer version keeps its higher number, so this version never downgrades it.
            var settings = new RefModeSettings { Version = Math.Max(version, CurrentVersion) };

            // ---- lightTheme ----
            if (json.TryGetValue("lightTheme", out JToken theme)) {
                if (theme.Type == JTokenType.Boolean) settings.LightTheme = (bool)theme;
                else Bad($"Settings \"lightTheme\" must be true or false, found {Describe(theme)}; using dark.");
            }

            // ---- layout ----
            if (json.TryGetValue("layout", out JToken layoutToken) && layoutToken.Type != JTokenType.Null) {
                if (layoutToken is JObject layout) ReadLayout(layout, settings.Layout, Bad);
                else Bad($"Settings \"layout\" must be an object, found {layoutToken.Type}; using the default layout.");
            }

            // ---- anything else: kept for newer versions ----
            foreach (JProperty property in json.Properties()) {
                if (property.Name == "version" || property.Name == "lightTheme" || property.Name == "layout") continue;
                if (settings.Extra == null) settings.Extra = new Dictionary<string, JToken>();
                settings.Extra[property.Name] = property.Value;
            }

            if (sanitized) needsRewrite = true;
            return settings;
        }

        private static void ReadLayout(JObject layout, Dictionary<string, PanelLayout> into, Action<string> bad) {
            foreach (JProperty entry in layout.Properties()) {
                if (into.Count >= MaxPanels) {
                    bad($"Settings \"layout\" has more than {MaxPanels} panels; the rest are ignored.");
                    return;
                }

                string name = entry.Name;
                if (!IsValidPanelName(name)) {
                    bad($"Settings layout entry \"{Shorten(name)}\" has an invalid panel name; ignored.");
                    continue;
                }

                if (!(entry.Value is JObject panel)) {
                    bad($"Settings layout \"{name}\" must be an object, found {entry.Value.Type}; ignored.");
                    continue;
                }

                // "shown" decides whether the panel is visible, so without a valid one the entry is
                // dropped and the panel keeps its default instead of being guessed.
                if (!panel.TryGetValue("shown", out JToken shown) || shown.Type != JTokenType.Boolean) {
                    bad($"Settings layout \"{name}\" needs \"shown\": true or false; ignored.");
                    continue;
                }

                var result = new PanelLayout { Shown = (bool)shown };

                if (panel.TryGetValue("minimized", out JToken minimized)) {
                    if (minimized.Type == JTokenType.Boolean) result.Minimized = (bool)minimized;
                    else bad($"Settings layout \"{name}\" \"minimized\" must be true or false; using false.");
                }

                bool hasX = panel.TryGetValue("x", out JToken xToken) && xToken.Type != JTokenType.Null;
                bool hasY = panel.TryGetValue("y", out JToken yToken) && yToken.Type != JTokenType.Null;
                if (hasX || hasY) {
                    // Both or neither: half a position can't be placed.
                    if (TryGetCoordinate(xToken, out float x) && TryGetCoordinate(yToken, out float y)) {
                        result.X = x;
                        result.Y = y;
                    }
                    else {
                        bad($"Settings layout \"{name}\" has an invalid position; using the default position.");
                    }
                }

                foreach (JProperty property in panel.Properties()) {
                    if (property.Name == "x" || property.Name == "y" || property.Name == "shown" || property.Name == "minimized") continue;
                    if (result.Extra == null) result.Extra = new Dictionary<string, JToken>();
                    result.Extra[property.Name] = property.Value;
                }

                into[name] = result;
            }
        }

        private static bool TryGetInt(JToken token, out int value) {
            value = 0;
            if (token == null || token.Type != JTokenType.Integer) return false;
            object raw = ((JValue)token).Value;
            if (raw is long l && l >= int.MinValue && l <= int.MaxValue) { value = (int)l; return true; }
            if (raw is int i) { value = i; return true; }
            return false; // BigInteger and friends: out of range
        }

        private static bool TryGetCoordinate(JToken token, out float value) {
            value = 0f;
            if (token == null || (token.Type != JTokenType.Integer && token.Type != JTokenType.Float)) return false;
            double d;
            try { d = token.Value<double>(); }
            catch (Exception) { return false; } // e.g. an integer too large for a double conversion
            if (double.IsNaN(d) || double.IsInfinity(d) || Math.Abs(d) > MaxCoordinate) return false;
            value = (float)d;
            return true;
        }

        /// <summary>Panel names are UXML element names: short, printable, no control characters.</summary>
        private static bool IsValidPanelName(string name) {
            if (string.IsNullOrWhiteSpace(name) || name.Length > MaxPanelNameLength) return false;
            foreach (char c in name)
                if (char.IsControl(c)) return false;
            return true;
        }

        private static string Describe(JToken token) {
            string text = token.Type == JTokenType.String ? $"\"{token}\"" : token.ToString(Formatting.None);
            return Shorten(text);
        }

        private static string Shorten(string text) {
            if (text == null) return "";
            var clean = new System.Text.StringBuilder();
            foreach (char c in text) clean.Append(char.IsControl(c) ? '?' : c);
            return clean.Length <= 40 ? clean.ToString() : clean.ToString(0, 40) + "…";
        }
    }
}
