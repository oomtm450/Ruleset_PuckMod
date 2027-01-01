using Codebase;
using System;
using System.Collections.Generic;
using UnityEngine;

namespace oomtm450PuckMod_Ruleset.FaceoffViolation {
    /// <summary>
    /// Static tracker for stick-puck collisions.
    /// </summary>
    internal static class FaceOffPuckCollisionTracker {
        internal static Stick LastStickCollision { get; set; }
        private static bool _isMonitoring;

        internal static void NotifyCollision(Puck puck, Stick stick) {
            if (!_isMonitoring || !Ruleset.Logic)
                return;

            LastStickCollision = stick;
        }

        internal static void Reset() {
            _isMonitoring = true;
            LastStickCollision = null;
        }

        internal static void StopMonitoring() {
            Reset();
            _isMonitoring = false;
        }
    }

    /// <summary>
    /// Monitors puck drops during faceoffs and enforces rules.
    /// </summary>
    internal class FaceOffPuckValidator : MonoBehaviour {
        private class PlayerViolation {
            internal int ViolationCount { get; set; }
        }

        private bool _isFaceOffActive = false;
        private bool _puckTouchedIce = false;
        private bool _isMonitoring = false;
        private float _puckDropHeight = float.MaxValue; // Track puck height at start
        private readonly LockDictionary<ulong, PlayerViolation> _playerViolations = new LockDictionary<ulong, PlayerViolation>();
        private readonly LockList<Player> _frozenPlayers = new LockList<Player>();

        private void Awake() {
            EventManager.Subscribe<GameStateChanged>(Event_Everyone_OnGameStateChanged);
        }

        private void OnDestroy() {
            EventManager.Unsubscribe<GameStateChanged>(Event_Everyone_OnGameStateChanged);
        }

        private void Event_Everyone_OnGameStateChanged(GameStateChanged message) {
            GameState oldGameState = message.OldGameState;
            GameState newGameState = message.NewGameState;

            if (oldGameState.Phase == newGameState.Phase)
                return;

            if (newGameState.Phase == GamePhase.FaceOff) {
                // Faceoff started - prepare for monitoring
                _isFaceOffActive = true;
                _puckTouchedIce = false;
                _puckDropHeight = float.MaxValue;
                _isMonitoring = true;

                FaceOffPuckCollisionTracker.Reset();
            }
            else if (oldGameState.Phase == GamePhase.FaceOff) {
                // Faceoff ended - keep monitoring
                _isFaceOffActive = false;
            }
            else if (newGameState.Phase != GamePhase.FaceOff && newGameState.Phase != GamePhase.Play)
                ClearViolations();
        }

        internal void ClearViolations() {
            _playerViolations.Clear();
        }

        private void Update() {
            if (!_isMonitoring || !Ruleset.Logic)
                return;

            // Monitor during faceoff and after drop
            if (!_puckTouchedIce || _isFaceOffActive) {
                if (_puckDropHeight == float.MaxValue) {
                    Puck puck = PuckRegistry.GetPuck();
                    if (!puck)
                        return;
                    _puckDropHeight = puck.transform.position.y;
                }

                CheckStickContact(); // Check stick contact BEFORE ice contact

                // A violation called this frame stops the monitoring : the faceoff is not successful, so the ice contact (and its music stop) must not be checked.
                if (!_isMonitoring)
                    return;

                CheckPuckIceContact(); // Ice contact checked last
            }
        }

        private void CheckPuckIceContact() {
            Puck puck = PuckRegistry.GetPuck();

            if (!puck)
                return;

            // Check if puck has dropped below the allowed height threshold
            if (puck.transform.position.y > Ruleset.ServerConfig.Faceoff.PuckIceContactHeight + Ruleset.ArenaOffsetY)
                return;

            _puckTouchedIce = true;
            _isMonitoring = false;
            FaceOffPuckCollisionTracker.StopMonitoring();
            ModEvents.TriggerEvent(Codebase.Constants.SOUNDS_MOD_NAME, new Dictionary<string, object> { { Codebase.SoundsSystem.STOP_SOUND, Codebase.SoundsSystem.MUSIC } });
        }

        private void CheckStickContact() {
            // Check if static collision tracker detected any stick contact
            if (FaceOffPuckCollisionTracker.LastStickCollision == null || !FaceOffPuckCollisionTracker.LastStickCollision.Player)
                return;

            Stick stick = FaceOffPuckCollisionTracker.LastStickCollision;

            // Automatic call, only if enabled in the config. (the validator can exist just for the referee called violations)
            if (Ruleset.ServerConfig.Faceoff.EnableViolations && Ruleset.CurrentRefMode == RefMode.AI)
                HandlePuckViolation(stick.Player);
        }

        internal void HandlePuckViolation(Player violatingPlayer, Player referee = null) {
            _isMonitoring = false; // Stop monitoring after violation
            FaceOffPuckCollisionTracker.StopMonitoring();

            if (!violatingPlayer)
                return;

            ulong clientId = violatingPlayer.OwnerClientId;

            // Track violation
            if (!_playerViolations.TryGetValue(clientId, out PlayerViolation violation)) {
                violation = new PlayerViolation {
                    ViolationCount = 0,
                };
                _playerViolations.Add(clientId, violation);
            }

            violation.ViolationCount++;

            Logging.Log($"VIOLATION! #{violatingPlayer.Number} {violatingPlayer.Username} touched puck before ice contact. Count: {violation.ViolationCount}", Ruleset.ServerConfig);

            // Always restart the faceoff first.
            RestartFaceoff();

            // Check if player has hit the penalty threshold.
            if (violation.ViolationCount >= Ruleset.ServerConfig.Faceoff.MaxViolationsBeforePenalty) {
                if ((!Ruleset.ServerConfig.Penalty.FaceoffViolation && Ruleset.CurrentRefMode == RefMode.AI) || !PenaltyModule.GivePenalty(PenaltyType.FaceoffViolation, violatingPlayer, "", referee)) {
                    // Send penalty chat message.
                    Ruleset.SystemChatMessages.Add(
                        $"PENALTY: #{violatingPlayer.Number} {violatingPlayer.Username} has {Ruleset.ServerConfig.Faceoff.MaxViolationsBeforePenalty} faceoff violations! Will be frozen after spawn."
                    );

                    // Freeze player after they respawn at faceoff. (with delay)
                    StartCoroutine(FreezePlayerAfterRespawn(violatingPlayer));

                    _playerViolations.Clear();
                    _playerViolations.Add(clientId, violation);
                }
            }
            else {
                // Just a violation - send chat message.
                Ruleset.SystemChatMessages.Add(
                    $"Faceoff Violation: #{violatingPlayer.Number} {violatingPlayer.Username} touched puck before ice! Restarting... ({violation.ViolationCount}/{Ruleset.ServerConfig.Faceoff.MaxViolationsBeforePenalty})"
                );
            }
        }

        private System.Collections.IEnumerator FreezePlayerAfterRespawn(Player player) {
            // Wait for faceoff restart to spawn player back at dot.
            yield return new WaitForSeconds(0.5f);

            if (!player)
                yield break;

            // Add to penalized players list. (prevents unfreezing during faceoff)
            FaceOffPlayerUnfreezer.PenalizedPlayers.Add(player);

            // Calculate back wall position based on player position.
            Vector3 currentPos = player.PlayerBody.transform.position;

            // Teleport player backward. (toward their own goal)
            Vector3 penaltyPos = new Vector3(
                currentPos.x,
                currentPos.y,
                currentPos.z + (player.Team == PlayerTeam.Blue ? Ruleset.ServerConfig.Faceoff.PenaltyFreezeDistance : -Ruleset.ServerConfig.Faceoff.PenaltyFreezeDistance)
            );

            // Use Server_Teleport for proper networked teleportation.
            player.PlayerBody.Server_Teleport(penaltyPos, player.PlayerBody.transform.rotation);
            Ruleset.PlayersToTeleport.Add(new PlayerWithCoordinate { Player = player, Position = penaltyPos, Rotation = player.PlayerBody.transform.rotation, });

            if (player.IsCharacterSpawned) {
                player.PlayerBody.Rigidbody.linearVelocity = Vector3.zero;
                player.PlayerBody.Rigidbody.angularVelocity = Vector3.zero;
            }

            player.PlayerBody.Server_Freeze();

            _frozenPlayers.Add(player);

            Logging.Log($"Player {player.Username} frozen at ({Ruleset.ServerConfig.Faceoff.PenaltyFreezeDistance}m back) after {Ruleset.ServerConfig.Faceoff.MaxViolationsBeforePenalty} violations!", Ruleset.ServerConfig);

            // Unfreeze after configured duration.
            StartCoroutine(UnfreezePlayerAfterDelay(player, Ruleset.ServerConfig.Faceoff.PenaltyFreezeDuration));
        }

        private System.Collections.IEnumerator UnfreezePlayerAfterDelay(Player player, float delay) {
            yield return new WaitForSeconds(delay);

            if (!player)
                yield break;

            // Remove from penalized list BEFORE unfreezing.
            FaceOffPlayerUnfreezer.PenalizedPlayers.Remove(player);

            player.PlayerBody.Server_Unfreeze();
            Ruleset.UnfreezeStick(player.Stick);
            _frozenPlayers.Remove(player);
            Logging.Log($"Player {player.Username} unfrozen after penalty", Ruleset.ServerConfig);
        }

        private void RestartFaceoff() {
            // Reset monitoring
            _puckTouchedIce = false;
            _isMonitoring = false;

            try {
                Ruleset.DoFaceoff("", "", 0, 0, false, true, false, false);
                PenaltyModule.AddTimeToAllActivePenalties((long)(DateTime.UtcNow - Ruleset.LastPlayPhaseStartDateTime).TotalMilliseconds);
            }
            catch (Exception ex) {
                Logging.LogError($"Failed to restart faceoff.\n{ex}", Ruleset.ServerConfig);
            }
        }
    }
}
