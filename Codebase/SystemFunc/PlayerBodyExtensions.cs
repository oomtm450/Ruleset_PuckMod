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

        private static readonly MethodInfo _setStaminaMethod = typeof(PlayerBody).GetMethod("SetStamina", PRIVATE_INSTANCE_FLAGS, null, new Type[] { typeof(float) }, null);

        private static readonly MethodInfo _setSpeedMethod = typeof(PlayerBody).GetMethod("SetSpeed", PRIVATE_INSTANCE_FLAGS, null, new Type[] { typeof(float) }, null);

        private static readonly MethodInfo _standUpMethod = typeof(PlayerBody).GetMethod("StandUp", PRIVATE_INSTANCE_FLAGS, null, Type.EmptyTypes, null);

        private static readonly FieldInfo _stickShaftHandlePIDControllerField = typeof(Stick).GetField("shaftHandlePIDController", PRIVATE_INSTANCE_FLAGS);

        private static readonly FieldInfo _stickBladeHandlePIDControllerField = typeof(Stick).GetField("bladeHandlePIDController", PRIVATE_INSTANCE_FLAGS);

        private static readonly FieldInfo _stickPositionerLastBladeTargetPositionField = typeof(StickPositioner).GetField("lastBladeTargetPosition", PRIVATE_INSTANCE_FLAGS);
        #endregion

        #region Methods/Functions
        /// <summary>
        /// Method that moves a player body and its stick to a position and rotation on the server and stops them. The clients follow with the synchronization of the game.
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

            // The stick positioner is a child of the player body, so the stick targets follow the transform right away.
            playerBody.transform.SetPositionAndRotation(position, rotation);

            if (rigidbody) {
                rigidbody.position = position;
                rigidbody.rotation = rotation;

                if (!rigidbody.isKinematic) {
                    rigidbody.linearVelocity = Vector3.zero;
                    rigidbody.angularVelocity = Vector3.zero;
                }
            }

            Server_TeleportStick(playerBody.Stick, oldPosition, oldRotation, position, rotation);

            // Keeps the blade target speed of the stick positioner (only used for the stick sounds) from seeing the jump.
            StickPositioner stickPositioner = playerBody.Player ? playerBody.Player.StickPositioner : null;
            if (stickPositioner)
                _stickPositionerLastBladeTargetPositionField?.SetValue(stickPositioner, stickPositioner.BladeTargetPosition);
        }

        /// <summary>
        /// Method that moves the stick of a player body with it after a teleport.
        /// The stick is a separate rigidbody that is pulled towards its targets, so it would be dragged at full force to the player otherwise.
        /// </summary>
        /// <param name="stick">Stick, stick of the player body that has been teleported.</param>
        /// <param name="oldPosition">Vector3, position of the player body before the teleport.</param>
        /// <param name="oldRotation">Quaternion, rotation of the player body before the teleport.</param>
        /// <param name="position">Vector3, position of the player body after the teleport.</param>
        /// <param name="rotation">Quaternion, rotation of the player body after the teleport.</param>
        private static void Server_TeleportStick(Stick stick, Vector3 oldPosition, Quaternion oldRotation, Vector3 position, Quaternion rotation) {
            if (!stick)
                return;

            Rigidbody rigidbody = stick.Rigidbody;
            if (!rigidbody || rigidbody.isKinematic)
                return;

            // Apply the motion of the player body to the stick, so it stays in the same pose relatively to the player body.
            Quaternion rotationDelta = rotation * Quaternion.Inverse(oldRotation);
            Vector3 stickPosition = position + (rotationDelta * (rigidbody.position - oldPosition));
            Quaternion stickRotation = rotationDelta * rigidbody.rotation;

            stick.transform.SetPositionAndRotation(stickPosition, stickRotation);
            rigidbody.position = stickPosition;
            rigidbody.rotation = stickRotation;
            rigidbody.linearVelocity = Vector3.zero;
            rigidbody.angularVelocity = Vector3.zero;

            // The controllers of the stick measure its speed from its last position, so they have to forget it.
            (_stickShaftHandlePIDControllerField?.GetValue(stick) as Vector3PIDController)?.Reset();
            (_stickBladeHandlePIDControllerField?.GetValue(stick) as Vector3PIDController)?.Reset();
        }

        /// <summary>
        /// Method that sets the stamina of a player body on the server.
        /// </summary>
        /// <param name="playerBody">PlayerBody, player body to set the stamina of.</param>
        /// <param name="stamina">Float, new stamina (0 to 1).</param>
        public static void Server_SetStamina(this PlayerBody playerBody, float stamina) {
            if (!playerBody || !IsServer())
                return;

            SetSynchronizedValue(playerBody, _setStaminaMethod, _staminaField, Mathf.Clamp01(stamina));
        }

        /// <summary>
        /// Method that sets the synchronized speed value of a player body on the server.
        /// </summary>
        /// <param name="playerBody">PlayerBody, player body to set the speed of.</param>
        /// <param name="speed">Float, new speed.</param>
        public static void Server_SetSpeed(this PlayerBody playerBody, float speed) {
            if (!playerBody || !IsServer())
                return;

            SetSynchronizedValue(playerBody, _setSpeedMethod, _speedField, speed);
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

        /// <summary>
        /// Method that sets the stamina or the speed of a player body on the server.
        /// The game keeps them as plain floats that it sends to the owner by itself, and changes them with a private setter that also triggers the changed event.
        /// Older builds of the game kept them in a network variable.
        /// </summary>
        /// <param name="playerBody">PlayerBody, player body to set the value of.</param>
        /// <param name="setter">MethodInfo, private setter of the game or null if the game does not have it.</param>
        /// <param name="field">FieldInfo, field of the game containing the value.</param>
        /// <param name="value">Float, new value.</param>
        private static void SetSynchronizedValue(PlayerBody playerBody, MethodInfo setter, FieldInfo field, float value) {
            if (setter != null) {
                setter.Invoke(playerBody, new object[] { value });
                return;
            }

            if (field == null)
                return;

            if (field.FieldType == typeof(float))
                field.SetValue(playerBody, value);
            else if (field.GetValue(playerBody) is CompressedNetworkVariable<float, byte> variable)
                variable.Value = value;
        }

        private static bool IsServer() {
            return NetworkManager.Singleton != null && NetworkManager.Singleton.IsServer;
        }
        #endregion
    }
}
