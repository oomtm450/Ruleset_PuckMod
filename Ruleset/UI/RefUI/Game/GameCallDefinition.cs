using System;
using System.Collections.Generic;

namespace oomtm450PuckMod_Ruleset.UI.RefUI.Game {
    public enum GameCallType {
        Icing,
        HighSticking,
        Offsides,
        GoalieInterferenceNonPenalty,
        FaceoffViolationNP,
        OffsidesIntentional,
    }

    /// <summary>
    /// Everything the UI needs to know about one linesman call: its label, the UXML button
    /// that opens it, and how to build its commands. Two-stage calls (raise pending, then call)
    /// have a <see cref="PendingCode"/>; single-stage calls send one command and are done.
    /// </summary>
    public sealed class GameCallDefinition {
        private readonly Func<PlayerTeam, string> _callCommand;

        public GameCallType Type { get; }
        public string DisplayName { get; }
        public string ButtonName { get; }

        /// <summary>Code passed to /refcallpending, or null for single-stage calls.</summary>
        public string PendingCode { get; }

        public bool UsesTwoStageCall => PendingCode != null;

        private GameCallDefinition(GameCallType type, string displayName, string buttonName,
                                   string pendingCode, Func<PlayerTeam, string> callCommand) {
            Type = type;
            DisplayName = displayName;
            ButtonName = buttonName;
            PendingCode = pendingCode;
            _callCommand = callCommand;
        }

        /// <summary>A call that is first raised as pending, then formally called with a second click.</summary>
        public static GameCallDefinition TwoStage(GameCallType type, string displayName, string buttonName,
                                                  string pendingCode, string callPrefix) {
            return new GameCallDefinition(type, displayName, buttonName, pendingCode,
                team => RefCommands.TeamSuffixed(callPrefix, team));
        }

        /// <summary>A call that is sent immediately with a single click.</summary>
        public static GameCallDefinition SingleStage(GameCallType type, string displayName, string buttonName,
                                                     Func<PlayerTeam, string> command) {
            return new GameCallDefinition(type, displayName, buttonName, null, command);
        }

        /// <summary>Raises (showRef = true) or cancels (showRef = false) the pending signal. Two-stage only.</summary>
        public string BuildPendingCommand(PlayerTeam team, bool showRef) {
            return UsesTwoStageCall ? RefCommands.CallPending(showRef, team, PendingCode) : null;
        }

        /// <summary>Formally calls it (stage 2), or the only command of a single-stage call.</summary>
        public string BuildCallCommand(PlayerTeam team) => _callCommand(team);
    }

    /// <summary>Registry of all linesman calls, in the order they appear in the UI.</summary>
    public static class GameCallDefinitions {
        public static readonly IReadOnlyList<GameCallDefinition> All = new[] {
            GameCallDefinition.TwoStage(GameCallType.Icing, "Icing", "call-btn-icing", "ic", "ic"),
            GameCallDefinition.TwoStage(GameCallType.HighSticking, "High Sticking", "call-btn-highsticking", "hs", "hs"),
            GameCallDefinition.TwoStage(GameCallType.Offsides, "Offsides", "call-btn-offsides", "off", "off"),
            GameCallDefinition.SingleStage(GameCallType.GoalieInterferenceNonPenalty, "Goalie Interference (Non-Penalty)",
                "call-btn-goalieinterference", team => RefCommands.TeamSuffixed("gint", team)),
            GameCallDefinition.SingleStage(GameCallType.FaceoffViolationNP, "Faceoff Violation",
                "call-btn-faceoffviolation", RefCommands.FaceoffViolation),
            GameCallDefinition.TwoStage(GameCallType.OffsidesIntentional, "Intentional Offsides",
                "call-btn-intentional-offsides", "off", "intoff"),
        };
    }
}
