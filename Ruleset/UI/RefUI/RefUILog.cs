using Codebase;

namespace oomtm450PuckMod_Ruleset.UI.RefUI {
    /// <summary>Logs of the ref UI, written with the logging of the mod and the client config.</summary>
    internal static class RefUILog {
        private const string PREFIX = "[RefUI] ";

        internal static void Log(string msg) => Logging.Log(PREFIX + msg, Ruleset.ClientConfig);
        internal static void LogWarning(string msg) => Logging.LogWarning(PREFIX + msg, Ruleset.ClientConfig);
        internal static void LogError(string msg) => Logging.LogError(PREFIX + msg, Ruleset.ClientConfig);
    }
}
