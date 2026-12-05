using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;

namespace Codebase {
    /// <summary>
    /// Class containing code for player functions.
    /// </summary>
    public class PlayerFunc {
        #region Constants
        /// <summary>
        /// Const string, position name for the goalie.
        /// </summary>
        public const string GOALIE_POSITION = "G";
        /// <summary>
        /// Const string, position name for the left winger.
        /// </summary>
        public const string LEFT_WINGER_POSITION = "LW";
        /// <summary>
        /// Const string, position name for the center.
        /// </summary>
        public const string CENTER_POSITION = "C";
        /// <summary>
        /// Const string, position name for the right winger.
        /// </summary>
        public const string RIGHT_WINGER_POSITION = "RW";
        /// <summary>
        /// Const string, position name for the left defender.
        /// </summary>
        public const string LEFT_DEFENDER_POSITION = "LD";
        /// <summary>
        /// Const string, position name for the right defender.
        /// </summary>
        public const string RIGHT_DEFENDER_POSITION = "RD";

        /*public static readonly List<string> ORDERED_POSITIONNING = new List<string> {
            GOALIE_POSITION,
            CENTER_POSITION,
            LEFT_WINGER_POSITION,
            RIGHT_WINGER_POSITION,
            LEFT_DEFENDER_POSITION,
            RIGHT_DEFENDER_POSITION,
        };*/
        #endregion

        #region Methods/Functions
        /// <summary>
        /// Function that checks if a player is on the ice playing.
        /// </summary>
        /// <param name="player">Player, player to check.</param>
        /// <returns>Bool, is player playing or not.</returns>
        public static bool IsPlayerPlaying(Player player) {
            return !(!player || player.Role == PlayerRole.None || !player.IsCharacterSpawned || (player.Team != PlayerTeam.Red && player.Team != PlayerTeam.Blue));
        }

        /// <summary>
        /// Function that returns the players that have their character spawned.
        /// </summary>
        /// <returns>List of Player, players with a spawned character.</returns>
        public static List<Player> GetSpawnedPlayers() {
            return PlayerRegistry.GetPlayers().Where(x => x && x.IsCharacterSpawned).ToList();
        }

        /// <summary>
        /// Function that returns the players of a team that have their character spawned.
        /// </summary>
        /// <param name="team">PlayerTeam, team of the players.</param>
        /// <returns>List of Player, players of the team with a spawned character.</returns>
        public static List<Player> GetSpawnedPlayersByTeam(PlayerTeam team) {
            return PlayerRegistry.GetPlayers().Where(x => x && x.Team == team && x.IsCharacterSpawned).ToList();
        }

        /// <summary>
        /// Function that finds a team's goalie.
        /// </summary>
        /// <param name="team">PlayerTeam, team of the goalie.</param>
        /// <returns>Player, goalie found or null.</returns>
        public static Player GetTeamGoalie(PlayerTeam team) {
            return PlayerRegistry.GetPlayersByTeam(team).FirstOrDefault(x => x.Role == PlayerRole.Goalie);
        }

        /// <summary>
        /// Function that finds the other team's goalie.
        /// </summary>
        /// <param name="team">PlayerTeam, opposing team of the goalie.</param>
        /// <returns>Player, goalie found or null.</returns>
        public static Player GetOtherTeamGoalie(PlayerTeam team) {
            return PlayerRegistry.GetPlayersByTeam(TeamFunc.GetOtherTeam(team)).FirstOrDefault(x => x.Role == PlayerRole.Goalie);
        }

        /// <summary>
        /// Function that returns true if the PlayerPosition has the given role, and if it is claimed depending on hasToBeClaimed.
        /// </summary>
        /// <param name="pPosition">PlayerPosition, object to check.</param>
        /// <param name="role">PlayerRole, role to check for in the PlayerPosition.</param>
        /// <param name="hasToBeClaimed">Bool, true if the PlayerPosition has to be claimed.</param>
        /// <returns>Bool, true if the PlayerPosition has the given PlayerRole, and is claimed or not depending of hasToBeClaimed.</returns>
        public static bool IsRole(PlayerPosition pPosition, PlayerRole role, bool hasToBeClaimed = true) {
            bool output = pPosition.Role == role;
            if (hasToBeClaimed)
                return output && pPosition.IsClaimed;

            return output;
        }

        /// <summary>
        /// Function that returns true if the PlayerPosition is an attacker (skater), and if it is claimed depending on hasToBeClaimed.
        /// </summary>
        /// <param name="pPosition">PlayerPosition, object to check.</param>
        /// <param name="hasToBeClaimed">Bool, true if the PlayerPosition has to be claimed.</param>
        /// <returns>Bool, true if the PlayerPosition is an attacker (skater), and is claimed or not depending of hasToBeClaimed.</returns>
        public static bool IsAttacker(PlayerPosition pPosition, bool hasToBeClaimed = true) {
            return IsRole(pPosition, PlayerRole.Attacker, hasToBeClaimed);
        }

        /// <summary>
        /// Function that returns true if the PlayerPosition is a goalie, and if it is claimed depending on hasToBeClaimed.
        /// </summary>
        /// <param name="pPosition">PlayerPosition, object to check.</param>
        /// <param name="hasToBeClaimed">Bool, true if the PlayerPosition has to be claimed.</param>
        /// <returns>Bool, true if the PlayerPosition is a goalie, and is claimed or not depending of hasToBeClaimed.</returns>
        public static bool IsGoalie(PlayerPosition pPosition, bool hasToBeClaimed = true) {
            return IsRole(pPosition, PlayerRole.Goalie, hasToBeClaimed);
        }

        /// <summary>
        /// Function that returns true if the player is a goalie.
        /// </summary>
        /// <param name="player">Player, player to check.</param>
        /// <returns>Bool, true if the player is a goalie.</returns>
        public static bool IsGoalie(Player player) {
            return player.Role == PlayerRole.Goalie;
        }

        /// <summary>
        /// Function that returns the player steam Id that has possession.
        /// </summary>
        /// <param name="checkForChallenge">Bool, false if we only check logic without challenging puck possession from other players to determine possession.</param>
        /// <returns>String, player steam Id with the possession or an empty string if no one has the puck (or it is challenged).</returns>
        public static string GetPlayerSteamIdInPossession(int minPossessionMilliseconds, int maxPossessionMilliseconds, LockDictionary<string, Stopwatch> playersCurrentPuckTouch,
            LockDictionary<string, Stopwatch> lastTimeOnCollisionStayOrExitWasCalled, bool checkForChallenge = true) {
            Dictionary<string, Stopwatch> dict = new Dictionary<string, Stopwatch>(playersCurrentPuckTouch.ToDictionary(x => x.Key, x => x.Value));
            // Remove players that didn't touch the puck in a too long time.
            foreach (var kvp in playersCurrentPuckTouch) {
                if (lastTimeOnCollisionStayOrExitWasCalled.TryGetValue(kvp.Key, out Stopwatch watch) && watch.ElapsedMilliseconds > maxPossessionMilliseconds)
                    dict.Remove(kvp.Key);
            }

            if (dict.Count == 1)
                return dict.First().Key;

            dict = dict
                .Where(x => x.Value.ElapsedMilliseconds > minPossessionMilliseconds)
                .ToDictionary(x => x.Key, x => x.Value);

            if (dict.Count > 1) { // Puck possession is challenged.
                if (checkForChallenge)
                    return "";
                else
                    return dict.OrderBy(x => x.Value.ElapsedMilliseconds).First().Key;
            }

            if (dict.Count == 1)
                return dict.First().Key;

            return "";
        }

        /// <summary>
        /// Function that checks if a goalie is past their own blue line, in their defensive zone.
        /// Uses the arena-adjusted ice positions, so it follows the arena scale and offset.
        /// </summary>
        public static bool IsGoalieInOwnZone(Player goalie) {
            float z = goalie.PlayerBody.Rigidbody.transform.position.z;

            switch (goalie.Team) {
                case PlayerTeam.Blue: // Blue defends the +Z end.
                    return z > ZoneFunc.ICE_Z_POSITIONS[IceElement.BlueTeam_BlueLine].Start;

                case PlayerTeam.Red:  // Red defends the -Z end.
                    return z < ZoneFunc.ICE_Z_POSITIONS[IceElement.RedTeam_BlueLine].End;

                default:
                    return false;
            }
        }
        #endregion
    }
}
