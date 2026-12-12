using System;
using System.Reflection;
using UnityEngine;

namespace Codebase {
    /// <summary>
    /// Class giving access to the game's manager singletons.
    /// The game does not expose the instance of its MonoBehaviourSingleton/NetworkBehaviourSingleton classes anymore, so they are resolved here.
    /// </summary>
    public static class Managers {
        #region Fields and Properties
        /// <summary>
        /// GameManager, instance of the game manager or null.
        /// </summary>
        public static GameManager Game => Get<GameManager>();

        /// <summary>
        /// ChatManager, instance of the chat manager or null.
        /// </summary>
        public static ChatManager Chat => Get<ChatManager>();

        /// <summary>
        /// ServerManager, instance of the server manager or null.
        /// </summary>
        public static ServerManager Server => Get<ServerManager>();

        /// <summary>
        /// PhysicsManager, instance of the physics manager or null.
        /// </summary>
        public static PhysicsManager Physics => Get<PhysicsManager>();
        #endregion

        #region Methods/Functions
        /// <summary>
        /// Function that returns the instance of a game singleton.
        /// </summary>
        /// <typeparam name="T">Type of the singleton.</typeparam>
        /// <returns>T, instance of the singleton or null if it doesn't exist (yet).</returns>
        public static T Get<T>() where T : MonoBehaviour {
            T instance = Holder<T>.Instance;
            if ((UnityEngine.Object)instance != null)
                return instance;

            if (Holder<T>.InstanceField != null)
                instance = Holder<T>.InstanceField.GetValue(null) as T;
            else
                instance = UnityEngine.Object.FindFirstObjectByType<T>();

            if ((UnityEngine.Object)instance == null)
                instance = null;

            Holder<T>.Instance = instance;
            return instance;
        }
        #endregion

        #region Classes
        /// <summary>
        /// Class caching the instance of a singleton and the field of the game that contains it.
        /// </summary>
        /// <typeparam name="T">Type of the singleton.</typeparam>
        private static class Holder<T> where T : MonoBehaviour {
            internal static T Instance;

            internal static readonly FieldInfo InstanceField = FindInstanceField();

            private static FieldInfo FindInstanceField() {
                try {
                    for (Type type = typeof(T).BaseType; type != null; type = type.BaseType) {
                        if (!type.IsGenericType)
                            continue;

                        Type definition = type.GetGenericTypeDefinition();
                        if (definition == typeof(MonoBehaviourSingleton<>) || definition == typeof(NetworkBehaviourSingleton<>))
                            return type.GetField("instance", BindingFlags.NonPublic | BindingFlags.Static);
                    }
                }
                catch (Exception ex) {
                    Debug.LogError($"[{nameof(Managers)}] Could not find the instance field of {typeof(T).Name}.\n{ex}");
                }

                return null;
            }
        }
        #endregion
    }
}
