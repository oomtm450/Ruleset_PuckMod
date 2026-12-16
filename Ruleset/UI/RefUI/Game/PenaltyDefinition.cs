using System.Collections.Generic;

namespace oomtm450PuckMod_Ruleset.UI.RefUI.Game {
    /// <summary>Who the victim of a penalty is.</summary>
    public enum VictimKind {
        /// <summary>No victim (e.g. delay of game).</summary>
        None,
        /// <summary>The ref picks a player from the other team.</summary>
        ChosenPlayer,
        /// <summary>Always the other team's goaltender (goalie interference).</summary>
        OpposingGoalie,
    }

    /// <summary>Label, code of the /pen command, and who the victim is.</summary>
    public sealed class PenaltyDefinition {
        public const string NoVictim = "0";

        public PenaltyType Type { get; }
        public string DisplayName { get; }
        public string Code { get; }
        public VictimKind Victim { get; }

        public PenaltyDefinition(PenaltyType type, string displayName, string code, VictimKind victim) {
            Type = type;
            DisplayName = displayName;
            Code = code;
            Victim = victim;
        }

        /// <param name="victimSteamId">Ignored when <see cref="Victim"/> is None; null/empty means no victim.</param>
        public string BuildCommand(string penalizedSteamId, string victimSteamId) {
            bool hasVictim = Victim != VictimKind.None && !string.IsNullOrEmpty(victimSteamId);
            return RefCommands.Penalty(Code, penalizedSteamId, hasVictim ? victimSteamId : NoVictim);
        }
    }

    /// <summary>Registry of the penalties a referee can give, in the order they appear in the penalty menu.</summary>
    public static class PenaltyDefinitions {
        public static readonly IReadOnlyList<PenaltyDefinition> All = new[] {
            new PenaltyDefinition(PenaltyType.Interference, "Interference", "int", VictimKind.ChosenPlayer),
            new PenaltyDefinition(PenaltyType.GoalieInterference, "Goalie interference", "gint", VictimKind.OpposingGoalie),
            new PenaltyDefinition(PenaltyType.DelayOfGame, "Delay of game", "dog", VictimKind.None),
            new PenaltyDefinition(PenaltyType.Tripping, "Tripping", "trip", VictimKind.ChosenPlayer),
            new PenaltyDefinition(PenaltyType.Embellishment, "Embellishment", "embel", VictimKind.None),
            new PenaltyDefinition(PenaltyType.FaceoffViolation, "Faceoff violation", "foff", VictimKind.None),
            new PenaltyDefinition(PenaltyType.Roughing, "Roughing", "rough", VictimKind.ChosenPlayer),
            new PenaltyDefinition(PenaltyType.Charging, "Charging", "charge", VictimKind.ChosenPlayer),
            new PenaltyDefinition(PenaltyType.Slashing, "Slashing", "slash", VictimKind.ChosenPlayer),
            new PenaltyDefinition(PenaltyType.HighStick, "High stick", "hs", VictimKind.ChosenPlayer),
            new PenaltyDefinition(PenaltyType.Hooking, "Hooking", "hook", VictimKind.ChosenPlayer),
        };
    }
}
