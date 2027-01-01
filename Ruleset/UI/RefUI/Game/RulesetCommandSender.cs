using System;

namespace oomtm450PuckMod_Ruleset.UI.RefUI.Game {
    /// <summary>
    /// Sends the referee commands through the chat command handler of the mod, exactly as if they had been typed in the chat.
    /// The handler sends the request to the server itself, so nothing is written in the chat of the game.
    /// </summary>
    public sealed class RulesetCommandSender : ICommandSender {
        public void Send(string command) {
            if (string.IsNullOrEmpty(command)) {
                RefUILog.LogWarning("Tried to send an empty command, ignoring.");
                return;
            }

            try {
                RefUILog.Log($"Sending: {command}");

                // The prefix returns false when it has handled the command.
                if (Ruleset.ChatManager_Client_SendChatMessage_Patch.Prefix(command, false, false))
                    RefUILog.LogWarning($"Command not handled: {command}");
            }
            catch (Exception ex) {
                RefUILog.LogError($"Could not send: {command}\n{ex}");
            }
        }
    }
}
