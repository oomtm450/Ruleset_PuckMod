using Codebase;
using Codebase.Configs;
using Newtonsoft.Json;
using System;
using System.IO;

namespace oomtm450PuckMod_Ruleset.Configs {
    /// <summary>
    /// Class containing the configuration from oomtm450_ruleset_clientconfig.json used for this mod.
    /// </summary>
    public class ClientConfig : IConfig {
        [JsonIgnore]
        private const float RED_TEAM_PENALTY_TIMER_X_OFFSET_DEFAULT = 8f;

        /// <summary>
        /// String, full path for the config folder.
        /// </summary>
        [JsonIgnore]
        private static readonly string CONFIG_FOLDER_PATH = Path.Combine(Path.GetFullPath("."), "config");

        /// <summary>
        /// String, full path for the config file.
        /// </summary>
        [JsonIgnore]
        private static readonly string CONFIG_PATH = Path.Combine(CONFIG_FOLDER_PATH, Constants.MOD_NAME + "_clientconfig.json");

        /// <summary>
        /// Bool, true if the info logs must be printed.
        /// </summary>
        public bool LogInfo { get; set; } = true;

        /// <summary>
        /// String, name of the mod.
        /// </summary>
        [JsonIgnore]
        public string ModName { get; } = Constants.MOD_NAME;

        /// <summary>
        /// Bool, true if the refs has to be team color coded.
        /// </summary>
        public bool TeamColor2DRefs { get; set; } = true;

        /// <summary>
        /// Float, scale of the 2D refs from 0.0 to 2.0.
        /// </summary>
        public float TwoDRefsScale { get; set; } = 1.0f;

        /// <summary>
        /// Float, X offset for the penalty timer UI of the red team.
        /// </summary>
        public float RedTeamPenaltyTimerXOffset { get; set; } = RED_TEAM_PENALTY_TIMER_X_OFFSET_DEFAULT;

        /// <summary>
        /// Bool, true if the refs sounds has to be played.
        /// </summary>
        public bool RefereeSounds { get; set; } = true;

        /// <summary>
        /// Float, refs sounds volume from 0.0 to 2.0.
        /// </summary>
        public float RefereeSoundsVolume { get; set; } = 1.0f;

        /// <summary>
        /// Int, font size for the penalty label UI. (Penalty timers)
        /// </summary>
        public int PenaltyLabelUIFontSize { get; set; } = 20;

        /// <summary>
        /// Bool, true if the label saying what the call is has to be shown under the 2D refs.
        /// </summary>
        public bool RefSignalLabel { get; set; } = true;

        /// <summary>
        /// Int, font size for the label under the 2D refs.
        /// </summary>
        public int RefSignalLabelFontSize { get; set; } = 20;

        /// <summary>
        /// Bool, true if the ref UI can be opened with its key.
        /// </summary>
        public bool RefUI { get; set; } = true;

        /// <summary>
        /// String, name of the key that opens and closes the ref UI. (Name of a key of the input system of Unity : F7, F8, K, Digit1, Numpad0, etc.)
        /// </summary>
        public string RefUIKey { get; set; } = Ruleset.REF_UI_DEFAULT_KEY;

        /// <summary>
        /// Function that serialize the ClientConfig object.
        /// </summary>
        /// <returns>String, serialized ClientConfig.</returns>
        public override string ToString() {
            return JsonConvert.SerializeObject(this, Formatting.Indented);
        }

        /// <summary>
        /// Function that unserialize a ClientConfig.
        /// </summary>
        /// <param name="json">String, JSON that is the serialized ClientConfig.</param>
        /// <returns>ClientConfig, unserialized ClientConfig.</returns>
        internal static ClientConfig SetConfig(string json) {
            return JsonConvert.DeserializeObject<ClientConfig>(json);
        }

        /// <summary>
        /// Function that reads the config file for the mod and create a ClientConfig object with it.
        /// Also creates the file with the default values, if it doesn't exists.
        /// </summary>
        /// <returns>ClientConfig, parsed config.</returns>
        internal static ClientConfig ReadConfig() {
            ClientConfig config;

            try {
                if (!Directory.Exists(CONFIG_FOLDER_PATH))
                    Directory.CreateDirectory(CONFIG_FOLDER_PATH);

                if (File.Exists(CONFIG_PATH)) {
                    string configFileContent = File.ReadAllText(CONFIG_PATH);
                    config = SetConfig(configFileContent);
                    Logging.Log($"Client config read.", config, true);
                }
                else
                    config = new ClientConfig();

                if (config.RedTeamPenaltyTimerXOffset < RED_TEAM_PENALTY_TIMER_X_OFFSET_DEFAULT)
                    config.RedTeamPenaltyTimerXOffset = RED_TEAM_PENALTY_TIMER_X_OFFSET_DEFAULT;
                else if (config.RedTeamPenaltyTimerXOffset > 100f)
                    config.RedTeamPenaltyTimerXOffset = 100f;

                if (config.TwoDRefsScale > 2f)
                    config.TwoDRefsScale = 2f;
                else if (config.TwoDRefsScale < 0)
                    config.TwoDRefsScale = 0;

                if (config.RefereeSoundsVolume > 2f)
                    config.RefereeSoundsVolume = 2f;
                else if (config.RefereeSoundsVolume < 0)
                    config.RefereeSoundsVolume = 0;

                if (config.PenaltyLabelUIFontSize > 300)
                    config.PenaltyLabelUIFontSize = 300;
                else if (config.PenaltyLabelUIFontSize < 0)
                    config.PenaltyLabelUIFontSize = 0;

                if (config.RefSignalLabelFontSize > 300)
                    config.RefSignalLabelFontSize = 300;
                else if (config.RefSignalLabelFontSize < 0)
                    config.RefSignalLabelFontSize = 0;

                if (UI.RefUI.RefUIController.TryParseKey(config.RefUIKey, out UnityEngine.InputSystem.Key refUIKey))
                    config.RefUIKey = refUIKey.ToString();
                else
                    config.RefUIKey = Ruleset.REF_UI_DEFAULT_KEY;

                config.Save();

                return config;
            }
            catch (Exception ex) {
                Logging.LogError($"Can't read the server config file/folder. (Permission error ?)\n{ex}", new Configs.ClientConfig());
            }

            return new ClientConfig();
        }

        internal void Save() {
            if (string.IsNullOrEmpty(CONFIG_PATH)) {
                Logging.LogError($"Can't write the client config file. ({nameof(CONFIG_PATH)} null or empty)", this);
                return;
            }

            try {
                if (!Directory.Exists(CONFIG_FOLDER_PATH))
                    Directory.CreateDirectory(CONFIG_FOLDER_PATH);

                File.WriteAllText(CONFIG_PATH, ToString());
            }
            catch (Exception ex) {
                Logging.LogError($"Can't write the client config file. (Permission error ?)\n{ex}", this);
            }

            Logging.Log($"Wrote client config : {ToString()}", this, true);
        }
    }
}
