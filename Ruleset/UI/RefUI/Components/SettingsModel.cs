using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using System.Collections.Generic;

namespace oomtm450PuckMod_Ruleset.UI.RefUI.Components {
    /// <summary>Saved state of one floating panel.</summary>
    public sealed class PanelLayout {
        /// <summary>Top-left position after a drag; null keeps the default position.</summary>
        [JsonProperty("x")] public float? X { get; set; }
        [JsonProperty("y")] public float? Y { get; set; }
        [JsonProperty("shown")] public bool Shown { get; set; }
        [JsonProperty("minimized")] public bool Minimized { get; set; }

        /// <summary>Fields this version doesn't know (written by a newer version); kept as-is on save.</summary>
        [JsonExtensionData] public IDictionary<string, JToken> Extra { get; set; }
    }

    /// <summary>
    /// Everything the ref UI remembers between sessions. To save something new, add a property here
    /// and read it in <see cref="SettingsParser"/>: files written before it existed just leave it at
    /// its default. Renaming or reshaping an existing field needs a step in
    /// <see cref="SettingsParser"/>'s migrations instead.
    /// </summary>
    public sealed class RefModeSettings {
        /// <summary>Schema version of the file, see <see cref="SettingsParser.CurrentVersion"/>.</summary>
        [JsonProperty("version")] public int Version { get; set; } = SettingsParser.CurrentVersion;

        [JsonProperty("lightTheme")] public bool LightTheme { get; set; }

        /// <summary>
        /// Panel layout keyed by panel name (the UXML element name). A panel with no entry keeps its
        /// default position and visibility, so new panels need nothing here.
        /// </summary>
        [JsonProperty("layout")] public Dictionary<string, PanelLayout> Layout { get; set; } = new Dictionary<string, PanelLayout>();

        /// <summary>Top-level fields this version doesn't know; kept as-is on save.</summary>
        [JsonExtensionData] public IDictionary<string, JToken> Extra { get; set; }
    }
}
