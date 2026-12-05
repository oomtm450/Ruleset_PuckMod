using System;
using System.Reflection;
using Unity.Netcode;
using UnityEngine;

namespace Codebase {
    /// <summary>
    /// Class containing the server-side PlayerBody actions that the game does not expose anymore.
    /// </summary>
    public static class PlayerBodyExtensions {
        #region Constants
        private const BindingFlags PRIVATE_INSTANCE_FLAGS = BindingFlags.Instance | BindingFlags.NonPublic;
        #endregion

        #region Fields
        private static readonly FieldInfo _staminaField = typeof(PlayerBody).GetField("stamina", PRIVATE_INSTANCE_FLAGS);

        private static readonly FieldInfo _speedField = typeof(PlayerBody).GetField("speed", PRIVATE_INSTANCE_FLAGS);

        private static readonly MethodInfo _standUpMethod = typeof(PlayerBody).GetMethod("StandUp", PRIVATE_INSTANCE_FLAGS, null, Type.EmptyTypes, null);
        #endregion

        #region Methods/Functions
        /// <summary>
        /// Method that moves a player body to a position and rotation on the server. The clients follow with the synchronization of the game.
        /// </summary>
        /// <param name="playerBody">PlayerBody, player body to teleport.</param>
        /// <param name="position">Vector3, new position.</param>
        /// <param name="rotation">Quaternion, new rotation.</param>
        public static void Server_Teleport(this PlayerBody playerBody, Vector3 position, Quaternion rotation) {
            if (!playerBody || !IsServer())
                return;

            Rigidbody rigidbody = playerBody.Rigidbody;
            if (rigidbody) {
                rigidbody.position = position;
                rigidbody.rotation = rotation;
            }

            playerBody.transform.SetPositionAndRotation(position, rotation);
        }

        /// <summary>
        /// Method that sets the stamina of a player body on the server.
        /// </summary>
        /// <param name="playerBody">PlayerBody, player body to set the stamina of.</param>
        /// <param name="stamina">Float, new stamina (0 to 1).</param>
        public static void Server_SetStamina(this PlayerBody playerBody, float stamina) {
            if (!playerBody || !IsServer())
                return;

            if (_staminaField?.GetValue(playerBody) is CompressedNetworkVariable<float, byte> staminaVariable)
                staminaVariable.Value = Mathf.Clamp01(stamina);
        }

        /// <summary>
        /// Method that sets the synchronized speed value of a player body on the server.
        /// </summary>
        /// <param name="playerBody">PlayerBody, player body to set the speed of.</param>
        /// <param name="speed">Float, new speed.</param>
        public static void Server_SetSpeed(this PlayerBody playerBody, float speed) {
            if (!playerBody || !IsServer())
                return;

            if (_speedField?.GetValue(playerBody) is CompressedNetworkVariable<float, byte> speedVariable)
                speedVariable.Value = speed;
        }

        /// <summary>
        /// Method that makes a player body that has slipped or fallen stand up on the server.
        /// </summary>
        /// <param name="playerBody">PlayerBody, player body to stand up.</param>
        public static void Server_StandUp(this PlayerBody playerBody) {
            if (!playerBody || !IsServer())
                return;

            _standUpMethod?.Invoke(playerBody, null);
        }

        private static bool IsServer() {
            return NetworkManager.Singleton != null && NetworkManager.Singleton.IsServer;
        }
        #endregion
    }
}
