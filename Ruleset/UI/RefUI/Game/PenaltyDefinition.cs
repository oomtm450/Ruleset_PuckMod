using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;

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

    /// <summary>
    /// Put on a <see cref="PenaltyType"/> member to show it in the ref UI penalty menu.
    /// The label comes from the member's Description (see <see cref="EnumExtensions.GetDescription"/>).
    /// </summary>
    [AttributeUsage(AttributeTargets.Field, AllowMultiple = false)]
    public sealed class RefMenuPenaltyAttribute : Attribute {
        /// <summary>Code of the /pen command.</summary>
        public string Code { get; }
        public VictimKind Victim { get; }

        public RefMenuPenaltyAttribute(string code, VictimKind victim) {
            Code = code;
            Victim = victim;
        }
    }

    /// <summary>
    /// Registry of the penalties a referee can give, built from the <see cref="PenaltyType"/> members
    /// that have a <see cref="RefMenuPenaltyAttribute"/>, in the order they are declared in the enum.
    /// </summary>
    public static class PenaltyDefinitions {
        public static readonly IReadOnlyList<PenaltyDefinition> All = Build();

        private static IReadOnlyList<PenaltyDefinition> Build() {
            return Enum.GetValues(typeof(PenaltyType))
                .Cast<PenaltyType>()
                .Select(type => new { Type = type, Attribute = typeof(PenaltyType).GetField(type.ToString()).GetCustomAttribute<RefMenuPenaltyAttribute>() })
                .Where(x => x.Attribute != null)
                .Select(x => new PenaltyDefinition(x.Type, x.Type.GetDescription("ToString"), x.Attribute.Code, x.Attribute.Victim))
                .ToList();
        }
    }
}
