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

        private static readonly FieldInfo _stickShaftHandlePIDControllerField = typeof(Stick).GetField("shaftHandlePIDController", PRIVATE_INSTANCE_FLAGS);

        private static readonly FieldInfo _stickBladeHandlePIDControllerField = typeof(Stick).GetField("bladeHandlePIDController", PRIVATE_INSTANCE_FLAGS);

        private static readonly FieldInfo _stickPositionerLastBladeTargetPositionField = typeof(StickPositioner).GetField("lastBladeTargetPosition", PRIVATE_INSTANCE_FLAGS);
        #endregion

        #region Methods/Functions
        /// <summary>
        /// Method that moves a player body and its stick to a position and rotation on the server. The clients follow with the synchronization of the game.
        /// </summary>
        /// <param name="playerBody">PlayerBody, player body to teleport.</param>
        /// <param name="position">Vector3, new position.</param>
        /// <param name="rotation">Quaternion, new rotation.</param>
        public static void Server_Teleport(this PlayerBody playerBody, Vector3 position, Quaternion rotation) {
            if (!playerBody || !IsServer())
                return;

            Rigidbody rigidbody = playerBody.Rigidbody;
            Vector3 oldPosition = rigidbody ? rigidbody.position : playerBody.transform.position;
            Quaternion oldRotation = rigidbody ? rigidbody.rotation : playerBody.transform.rotation;

            if (rigidbody) {
                rigidbody.position = position;
                rigidbody.rotation = rotation;
            }

            // The stick positioner is a child of the player body, so the stick targets follow the transform right away.
            playerBody.transform.SetPositionAndRotation(position, rotation);

            Server_TeleportStick(playerBody, oldPosition, oldRotation, position, rotation);
        }

        /// <summary>
        /// Method that moves the stick of a player body with it after a teleport.
        /// The stick is a separate rigidbody that is pulled towards its targets, so it would be dragged at full force to the player otherwise.
        /// </summary>
        /// <param name="playerBody">PlayerBody, player body that has been teleported.</param>
        /// <param name="oldPosition">Vector3, position of the player body before the teleport.</param>
        /// <param name="oldRotation">Quaternion, rotation of the player body before the teleport.</param>
        /// <param name="position">Vector3, position of the player body after the teleport.</param>
        /// <param name="rotation">Quaternion, rotation of the player body after the teleport.</param>
        private static void Server_TeleportStick(PlayerBody playerBody, Vector3 oldPosition, Quaternion oldRotation, Vector3 position, Quaternion rotation) {
            Stick stick = playerBody.Stick;
            if (!stick || !stick.Rigidbody)
                return;

            StickPositioner stickPositioner = stick.StickPositioner;

            // Keep the stick where it was relatively to the player body.
            Quaternion rotationDelta = rotation * Quaternion.Inverse(oldRotation);
            Vector3 stickPosition = position + (rotationDelta * (stick.Rigidbody.position - oldPosition));
            Quaternion stickRotation = rotationDelta * stick.Rigidbody.rotation;

            // If the stick was not with the player body to begin with, place it like the game does when it spawns it.
            if (stickPositioner && Vector3.Distance(stickPosition, stickPositioner.RaycastOriginPosition) > stickPositioner.Reach + stick.Length + 1f) {
                stickPosition = stickPositioner.RaycastOriginPosition;
                stickRotation = Quaternion.LookRotation(playerBody.transform.right, Vector3.up);
            }

            stick.Rigidbody.position = stickPosition;
            stick.Rigidbody.rotation = stickRotation;
            stick.transform.SetPositionAndRotation(stickPosition, stickRotation);

            if (!stick.Rigidbody.isKinematic) {
                stick.Rigidbody.linearVelocity = playerBody.Rigidbody ? playerBody.Rigidbody.linearVelocity : Vector3.zero;
                stick.Rigidbody.angularVelocity = Vector3.zero;
            }

            // The controllers of the stick measure its speed from its last position, so they have to forget it.
            (_stickShaftHandlePIDControllerField?.GetValue(stick) as Vector3PIDController)?.Reset();
            (_stickBladeHandlePIDControllerField?.GetValue(stick) as Vector3PIDController)?.Reset();

            if (stickPositioner)
                _stickPositionerLastBladeTargetPositionField?.SetValue(stickPositioner, stickPositioner.BladeTargetPosition);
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
