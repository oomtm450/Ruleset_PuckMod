namespace oomtm450PuckMod_Ruleset.UI.RefUI.Game {
    /// <summary>
    /// Abstraction over "send a referee command to the server" (Strategy / dependency inversion).
    /// Panels depend on this interface instead of the command handler of the mod, so the transport
    /// can be swapped (e.g. a dry-run sender that only logs) without touching UI code.
    /// </summary>
    public interface ICommandSender {
        void Send(string command);
    }
}
