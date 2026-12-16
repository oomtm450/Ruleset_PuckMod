using System;
using System.Collections.Generic;
using System.Linq;

namespace oomtm450PuckMod_Ruleset.UI.RefUI.Game {
    /// <summary>Immutable snapshot of a roster entry, decoupled from the live Player component.</summary>
    public sealed class PlayerInfo {
        public string SteamId { get; }
        public string DisplayName { get; }
        public PlayerTeam Team { get; }
        public bool IsGoalie { get; }

        public PlayerInfo(string steamId, string displayName, PlayerTeam team, bool isGoalie) {
            SteamId = steamId;
            DisplayName = displayName;
            Team = team;
            IsGoalie = isGoalie;
        }

        /// <summary>
        /// Players of a team, read from the game's PlayerRegistry.
        /// Bots (the practice dummies of MaxPractice for example) and replay copies are left out, they can't be penalized.
        /// </summary>
        public static List<PlayerInfo> GetRoster(PlayerTeam team) {
            try {
                return PlayerRegistry.GetPlayersByTeam(team)
                    .Where(p => p && !p.IsBot && !p.IsReplay)
                    .Select(p => new PlayerInfo($"{p.SteamId}", $"#{p.Number} {p.Username}", team, p.Role == PlayerRole.Goalie))
                    .Where(p => !string.IsNullOrEmpty(p.SteamId))
                    .ToList();
            }
            catch (Exception ex) {
                RefUILog.LogError($"Error in {nameof(GetRoster)}.\n{ex}");
                return new List<PlayerInfo>();
            }
        }
    }

    public static class TeamOpponent {
        public static PlayerTeam Opponent(this PlayerTeam team) =>
            team == PlayerTeam.Red ? PlayerTeam.Blue : PlayerTeam.Red;

        public static string DisplayName(this PlayerTeam team) => team == PlayerTeam.Red ? "Red" : "Blue";
    }
}
