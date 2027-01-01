using System;
using System.Collections.Generic;

namespace Codebase {
    /// <summary>
    /// Class containing code for named events shared between mods.
    /// The game's EventManager is typed now, so named events are sent through one typed channel made of types that every mod assembly can see.
    /// </summary>
    public static class ModEvents {
        #region Fields and Properties
        /// <summary>
        /// Dictionary of the listeners registered by this assembly and their wrapper subscribed to the game's EventManager.
        /// </summary>
        private static readonly Dictionary<(string EventName, Action<Dictionary<string, object>> Listener), Action<KeyValuePair<string, Dictionary<string, object>>>> _wrappers =
            new Dictionary<(string, Action<Dictionary<string, object>>), Action<KeyValuePair<string, Dictionary<string, object>>>>();

        private static readonly object _locker = new object();
        #endregion

        #region Methods/Functions
        /// <summary>
        /// Method that adds a listener to a named event.
        /// </summary>
        /// <param name="eventName">String, name of the event.</param>
        /// <param name="listener">Action, method to call when the event is triggered.</param>
        public static void AddEventListener(string eventName, Action<Dictionary<string, object>> listener) {
            Action<KeyValuePair<string, Dictionary<string, object>>> wrapper;
            lock (_locker) {
                if (_wrappers.ContainsKey((eventName, listener)))
                    return;

                wrapper = namedEvent => {
                    if (namedEvent.Key == eventName)
                        listener(namedEvent.Value);
                };
                _wrappers.Add((eventName, listener), wrapper);
            }

            EventManager.Subscribe(wrapper);
        }

        /// <summary>
        /// Method that removes a listener from a named event.
        /// </summary>
        /// <param name="eventName">String, name of the event.</param>
        /// <param name="listener">Action, method that was added with AddEventListener.</param>
        public static void RemoveEventListener(string eventName, Action<Dictionary<string, object>> listener) {
            Action<KeyValuePair<string, Dictionary<string, object>>> wrapper;
            lock (_locker) {
                if (!_wrappers.TryGetValue((eventName, listener), out wrapper))
                    return;

                _wrappers.Remove((eventName, listener));
            }

            EventManager.Unsubscribe(wrapper);
        }

        /// <summary>
        /// Method that triggers a named event.
        /// </summary>
        /// <param name="eventName">String, name of the event.</param>
        /// <param name="message">Dictionary of string and object, content of the event.</param>
        public static void TriggerEvent(string eventName, Dictionary<string, object> message = null) {
            EventManager.Trigger(new KeyValuePair<string, Dictionary<string, object>>(eventName, message ?? new Dictionary<string, object>()));
        }
        #endregion
    }
}
