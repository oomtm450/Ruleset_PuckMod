using Newtonsoft.Json;
using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;

namespace oomtm450PuckMod_Ruleset.UI.RefUI {
    /// <summary>One release; its entries are grouped as added, removed and fixed (empty groups are omitted).</summary>
    public sealed class ChangelogVersion {
        [JsonProperty("version")] public string Version { get; set; }
        [JsonProperty("date")] public string Date { get; set; }
        [JsonProperty("added")] public List<string> Added { get; set; } = new List<string>();
        [JsonProperty("removed")] public List<string> Removed { get; set; } = new List<string>();
        [JsonProperty("fixed")] public List<string> Fixed { get; set; } = new List<string>();
    }

    /// <summary>
    /// changelog.json, embedded in the DLL. Parsed with Newtonsoft.Json (shipped with Puck and used
    /// by Ruleset): Unity's JsonUtility silently returned no versions for types in this mod's assembly.
    /// </summary>
    public sealed class Changelog {
        private const string ResourceName = "oomtm450PuckMod_Ruleset.UI.RefUI.changelog.json";

        [JsonProperty("versions")] public List<ChangelogVersion> Versions { get; set; } = new List<ChangelogVersion>();

        /// <summary>Reads the embedded changelog. Never returns null.</summary>
        public static Changelog LoadEmbedded() {
            try {
                using (Stream stream = Assembly.GetExecutingAssembly().GetManifestResourceStream(ResourceName)) {
                    if (stream == null) {
                        RefUILog.LogError($"Embedded resource {ResourceName} not found.");
                        return new Changelog();
                    }
                    using (var reader = new StreamReader(stream)) {
                        Changelog changelog = JsonConvert.DeserializeObject<Changelog>(reader.ReadToEnd()) ?? new Changelog();
                        changelog.Versions = changelog.Versions ?? new List<ChangelogVersion>();
                        RefUILog.Log($"Changelog loaded: {changelog.Versions.Count} version(s).");
                        return changelog;
                    }
                }
            }
            catch (Exception ex) {
                RefUILog.LogError($"Could not read the changelog.\n{ex}");
                return new Changelog();
            }
        }
    }
}
