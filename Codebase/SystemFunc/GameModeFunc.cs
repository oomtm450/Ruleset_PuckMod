using System;
using System.Collections.Generic;
using System.Reflection;

namespace Codebase {
    /// <summary>
    /// Class giving access to the internals of the game mode that is currently selected by the game.
    /// </summary>
    public static class GameModeFunc {
        #region Constants
        private const BindingFlags INSTANCE_FLAGS = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly;
        #endregion

        #region Fields
        private static FieldInfo _selectedGameModeField = null;

        private static FieldInfo _goalCreditsField = null;

        private static FieldInfo _touchersField = null;
        #endregion

        #region Methods/Functions
        /// <summary>
        /// Function that returns the game mode that is currently selected by the game.
        /// </summary>
        /// <returns>Object, selected game mode or null if there is none.</returns>
        public static object GetSelectedGameMode() {
            GameModeManager gameModeManager = Managers.Get<GameModeManager>();
            if (gameModeManager == null)
                return null;

            if (_selectedGameModeField == null)
                _selectedGameModeField = FindField(typeof(GameModeManager), "selectedGameMode");

            return _selectedGameModeField?.GetValue(gameModeManager);
        }

        /// <summary>
        /// Function that returns the value of a field of a game mode.
        /// </summary>
        /// <typeparam name="T">Type of the field.</typeparam>
        /// <param name="gameMode">Object, game mode to read the field from. Null to use the selected game mode.</param>
        /// <param name="fieldName">String, name of the field.</param>
        /// <returns>T, value of the field or default if it was not found.</returns>
        public static T GetGameModeField<T>(object gameMode, string fieldName) {
            if (gameMode == null)
                gameMode = GetSelectedGameMode();

            if (gameMode == null)
                return default;

            object value = FindField(gameMode.GetType(), fieldName)?.GetValue(gameMode);
            if (value is T typedValue)
                return typedValue;

            return default;
        }

        /// <summary>
        /// Function that returns the puck statistics of a game mode.
        /// </summary>
        /// <param name="gameMode">Object, game mode to read the puck statistics from. Null to use the selected game mode.</param>
        /// <returns>PuckStatistics, puck statistics of the game mode or null if there is none.</returns>
        public static PuckStatistics GetPuckStatistics(object gameMode = null) {
            return GetGameModeField<PuckStatistics>(gameMode, "puckStatistics");
        }

        /// <summary>
        /// Function that returns the players that touched a puck, in order, that the game uses to give the credits of a goal.
        /// </summary>
        /// <param name="puck">Puck, puck to get the touchers of.</param>
        /// <returns>List of PlayerSnapshot, live list of the game or null if there is none.</returns>
        public static List<PlayerSnapshot> GetGoalCreditTouchers(Puck puck) {
            if (!puck)
                return null;

            PuckStatistics puckStatistics = GetPuckStatistics();
            if (puckStatistics == null)
                return null;

            if (_goalCreditsField == null)
                _goalCreditsField = FindField(typeof(PuckStatistics), "goalCredits");

            object goalCredits = _goalCreditsField?.GetValue(puckStatistics);
            if (goalCredits == null)
                return null;

            if (_touchersField == null)
                _touchersField = FindField(goalCredits.GetType(), "touchers");

            if (!(_touchersField?.GetValue(goalCredits) is Dictionary<Puck, List<PlayerSnapshot>> touchers))
                return null;

            if (touchers.TryGetValue(puck, out List<PlayerSnapshot> puckTouchers))
                return puckTouchers;

            return null;
        }

        /// <summary>
        /// Function that removes the players of a team from the goal credits of a puck.
        /// </summary>
        /// <param name="puck">Puck, puck to remove the credits from.</param>
        /// <param name="team">PlayerTeam, team that loses its credits.</param>
        /// <returns>Bool, true if the credits of the game were found.</returns>
        public static bool RemoveGoalCredits(Puck puck, PlayerTeam team) {
            if (!puck)
                return false;

            if (GetPuckStatistics() == null)
                return false;

            List<PlayerSnapshot> touchers = GetGoalCreditTouchers(puck);
            if (touchers != null)
                touchers.RemoveAll(x => x.Team == team);

            return true;
        }

        /// <summary>
        /// Method that applies the goal attribution rules of the mods to the credits of a goal, using Steam Ids.
        /// The last player of the scoring team that touched the puck (tips included) gets the goal and the other credits are moved down.
        /// </summary>
        /// <param name="lastPlayerOnPuckSteamId">String, Steam Id of the last player of the scoring team that touched the puck.</param>
        /// <param name="goalSteamId">String, Steam Id of the goal scorer or null.</param>
        /// <param name="assistSteamId">String, Steam Id of the player with the first assist or null.</param>
        /// <param name="secondAssistSteamId">String, Steam Id of the player with the second assist or null.</param>
        public static void ApplyGoalAttribution(string lastPlayerOnPuckSteamId, ref string goalSteamId, ref string assistSteamId, ref string secondAssistSteamId) {
            if (FindPlayerBySteamId(lastPlayerOnPuckSteamId) == null)
                return;

            // Own goal, the last player of the scoring team that touched the puck gets the goal.
            if (goalSteamId == null) {
                goalSteamId = lastPlayerOnPuckSteamId;
                return;
            }

            if (lastPlayerOnPuckSteamId == goalSteamId)
                return;

            secondAssistSteamId = assistSteamId;
            assistSteamId = goalSteamId;
            goalSteamId = lastPlayerOnPuckSteamId;

            while (assistSteamId != null && assistSteamId == goalSteamId) {
                assistSteamId = secondAssistSteamId;
                secondAssistSteamId = null;
            }

            if (secondAssistSteamId != null && (secondAssistSteamId == assistSteamId || secondAssistSteamId == goalSteamId))
                secondAssistSteamId = null;
        }

        /// <summary>
        /// Method that applies the goal attribution rules of the mods to the players of a goal.
        /// </summary>
        /// <param name="lastPlayerOnPuckSteamId">String, Steam Id of the last player of the scoring team that touched the puck.</param>
        /// <param name="goalPlayer">Player, goal scorer or null.</param>
        /// <param name="assistPlayer">Player, player with the first assist or null.</param>
        /// <param name="secondAssistPlayer">Player, player with the second assist or null.</param>
        public static void ApplyGoalAttribution(string lastPlayerOnPuckSteamId, ref Player goalPlayer, ref Player assistPlayer, ref Player secondAssistPlayer) {
            Player[] players = new Player[] { goalPlayer, assistPlayer, secondAssistPlayer };

            string goalSteamId = goalPlayer ? goalPlayer.SteamId : null;
            string assistSteamId = assistPlayer ? assistPlayer.SteamId : null;
            string secondAssistSteamId = secondAssistPlayer ? secondAssistPlayer.SteamId : null;

            ApplyGoalAttribution(lastPlayerOnPuckSteamId, ref goalSteamId, ref assistSteamId, ref secondAssistSteamId);

            goalPlayer = GetCreditedPlayer(goalSteamId, players);
            assistPlayer = GetCreditedPlayer(assistSteamId, players);
            secondAssistPlayer = GetCreditedPlayer(secondAssistSteamId, players);
        }

        /// <summary>
        /// Method that applies the goal attribution rules of the mods to the statistics credits of a goal.
        /// </summary>
        /// <param name="lastPlayerOnPuckSteamId">String, Steam Id of the last player of the scoring team that touched the puck.</param>
        /// <param name="scorer">PlayerSnapshot, goal scorer or null.</param>
        /// <param name="primaryAssister">PlayerSnapshot, player with the first assist or null.</param>
        /// <param name="secondaryAssister">PlayerSnapshot, player with the second assist or null.</param>
        public static void ApplyGoalAttribution(string lastPlayerOnPuckSteamId, ref PlayerSnapshot? scorer, ref PlayerSnapshot? primaryAssister, ref PlayerSnapshot? secondaryAssister) {
            PlayerSnapshot?[] snapshots = new PlayerSnapshot?[] { scorer, primaryAssister, secondaryAssister };

            string goalSteamId = scorer?.SteamId;
            string assistSteamId = primaryAssister?.SteamId;
            string secondAssistSteamId = secondaryAssister?.SteamId;

            ApplyGoalAttribution(lastPlayerOnPuckSteamId, ref goalSteamId, ref assistSteamId, ref secondAssistSteamId);

            scorer = GetCreditedSnapshot(goalSteamId, snapshots);
            primaryAssister = GetCreditedSnapshot(assistSteamId, snapshots);
            secondaryAssister = GetCreditedSnapshot(secondAssistSteamId, snapshots);
        }

        /// <summary>
        /// Function that finds a player with its Steam Id.
        /// </summary>
        /// <param name="steamId">String, Steam Id of the player.</param>
        /// <returns>Player, player found or null.</returns>
        public static Player FindPlayerBySteamId(string steamId) {
            if (steamId == null)
                return null;

            foreach (Player player in PlayerRegistry.GetPlayers()) {
                if (player && player.SteamId == steamId)
                    return player;
            }

            return null;
        }

        private static Player GetCreditedPlayer(string steamId, Player[] originalPlayers) {
            if (steamId == null)
                return null;

            foreach (Player player in originalPlayers) {
                if (player && player.SteamId == steamId)
                    return player;
            }

            return FindPlayerBySteamId(steamId);
        }

        private static PlayerSnapshot? GetCreditedSnapshot(string steamId, PlayerSnapshot?[] originalSnapshots) {
            if (steamId == null)
                return null;

            foreach (PlayerSnapshot? snapshot in originalSnapshots) {
                if (snapshot.HasValue && snapshot.Value.SteamId == steamId)
                    return snapshot;
            }

            Player player = FindPlayerBySteamId(steamId);
            if (player == null)
                return null;

            return PlayerSnapshot.From(player);
        }

        /// <summary>
        /// Function that finds a field, public or not, in a type or in one of its base types.
        /// </summary>
        /// <param name="type">Type, type to search.</param>
        /// <param name="fieldName">String, name of the field.</param>
        /// <returns>FieldInfo, field or null if it was not found.</returns>
        public static FieldInfo FindField(Type type, string fieldName) {
            for (Type currentType = type; currentType != null; currentType = currentType.BaseType) {
                FieldInfo field = currentType.GetField(fieldName, INSTANCE_FLAGS);
                if (field != null)
                    return field;
            }

            return null;
        }
        #endregion
    }
}
