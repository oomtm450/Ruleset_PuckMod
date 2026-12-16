using Codebase;
using oomtm450PuckMod_Ruleset.UI.RefUI.Game;
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

namespace oomtm450PuckMod_Ruleset.UI.RefUI {
    /// <summary>
    /// Referee UI : panels drawn on top of the game to give penalties, make linesman calls, stop and revert the play,
    /// pick the next faceoff spot and manage the referee mode of the server. Every button uses a chat command of the mod.
    /// Originally the RefModeUI mod by Platinumlynx08 and oomtm450.
    /// <para>
    /// This class owns the lifecycle of the UI and the rules deciding when it may be shown (hotkeys, camera rules, scene rules).
    /// The visibility state has a single source of truth: <see cref="RefUIManager.IsVisible"/>.
    /// </para>
    /// </summary>
    internal static class RefUIController {
        #region Constants
        /// <summary>
        /// Const string, version of the ref UI shown in its changelog panel.
        /// </summary>
        internal const string VERSION = "1.2.0";

        /// <summary>
        /// Const string, name of the assembly of the standalone RefModeUI mod. The built-in UI stays closed if it is loaded, so that the two do not open on top of each other.
        /// </summary>
        private const string STANDALONE_MOD_ASSEMBLY_NAME = "RefModeUI_Mod";

        /// <summary>
        /// Const float, how long the game menus must stay closed before the ref UI comes back.
        /// Covers gaps like Escape > Select team, where the pause menu closes before the server opens the team select.
        /// </summary>
        private const float RESUME_DELAY_SECONDS = 0.2f;
        #endregion

        #region Fields and Properties
        private static readonly HashSet<GameCameraType> _camerasKeepingUIOpen = new HashSet<GameCameraType> {
            GameCameraType.Spectator, GameCameraType.Replay, GameCameraType.Player
        };

        private static RefUIManager _uiManager = null;

        private static float _menusClosedSince = -1f;

        /// <summary>
        /// Bool, true if a menu that can hand over to another menu has been open since the ref UI stepped aside, so the ref UI waits <see cref="RESUME_DELAY_SECONDS"/> before coming back.
        /// </summary>
        private static bool _resumeNeedsDelay = false;

        private static GameCameraType _lastCameraType = GameCameraType.None;

        private static bool _standaloneModWarningShown = false;

        private static bool _updateErrorLogged = false;

        private static string _toggleKeyName = null;

        private static Key _toggleKey = Key.F7;

        /// <summary>
        /// Key, key that shows and hides the ref UI, from the RefUIKey client config.
        /// </summary>
        internal static Key ToggleKey {
            get {
                string keyName = Ruleset.ClientConfig?.RefUIKey;
                if (keyName != _toggleKeyName) {
                    _toggleKeyName = keyName;
                    if (!TryParseKey(keyName, out _toggleKey))
                        TryParseKey(Ruleset.REF_UI_DEFAULT_KEY, out _toggleKey);
                }

                return _toggleKey;
            }
        }

        /// <summary>
        /// String, name of the key that shows and hides the ref UI, as shown to the player.
        /// </summary>
        internal static string ToggleKeyName => ToggleKey.ToString();

        /// <summary>
        /// Bool, true if the ref UI is currently shown.
        /// </summary>
        internal static bool IsVisible => _uiManager != null && _uiManager.IsVisible;
        #endregion

        #region Methods/Functions
        /// <summary>
        /// Method that creates the ref UI manager. Called when the mod is enabled on a client.
        /// </summary>
        internal static void Initialize() {
            if (_uiManager != null)
                return;

            _uiManager = new GameObject("Ruleset_RefUI").AddComponent<RefUIManager>();
            UnityEngine.Object.DontDestroyOnLoad(_uiManager.gameObject);

            // The mod can be enabled while a level is already loaded.
            OnSceneLoaded(SceneManager.GetActiveScene());
        }

        /// <summary>
        /// Method that unloads the ref UI and destroys its manager. Called when the mod is disabled.
        /// </summary>
        internal static void Dispose() {
            if (_uiManager == null)
                return;

            _uiManager.UnloadUI();
            UnityEngine.Object.Destroy(_uiManager.gameObject);
            _uiManager = null;
            _menusClosedSince = -1f;
            _lastCameraType = GameCameraType.None;
        }

        /// <summary>
        /// Method called when a scene has been loaded. The ref UI is loaded in the level (rink) scenes and unloaded everywhere else.
        /// </summary>
        /// <param name="scene">Scene, scene that has been loaded.</param>
        internal static void OnSceneLoaded(Scene scene) {
            try {
                if (_uiManager == null)
                    return;

                if (SystemFunc.IsLevelScene(scene))
                    _uiManager.LoadUI();
                else
                    _uiManager.UnloadUI();
            }
            catch (Exception ex) {
                RefUILog.LogError($"Error in {nameof(OnSceneLoaded)}.\n{ex}");
            }
        }

        /// <summary>
        /// Method called every frame on the client to read the hotkeys of the ref UI and to apply the rules that hide it.
        /// </summary>
        internal static void Update() {
            try {
                if (_uiManager == null || !_uiManager.IsLoaded)
                    return;

                UpdateInternal();
                _updateErrorLogged = false;
            }
            catch (Exception ex) {
                // Logged once per streak of errors, this is called every frame.
                if (!_updateErrorLogged) {
                    _updateErrorLogged = true;
                    RefUILog.LogError($"Error in {nameof(Update)}.\n{ex}");
                }
            }
        }

        private static void UpdateInternal() {
            CheckCamera();

            // Step aside while a Puck menu (Escape menu, scoreboard, settings...) is open, and come back once they're all closed.
            if (GameMenus.AnyOpen()) {
                _menusClosedSince = -1f;
                if (_uiManager.IsVisible) {
                    _uiManager.Suspend();
                    _resumeNeedsDelay = false;
                }

                // Only the menus that can hand over to another menu need the delay : after the scoreboard, the ref UI comes back at once.
                if (GameMenus.AnyScreenOpen())
                    _resumeNeedsDelay = true;

                return; // The hotkeys do nothing while a game menu is open.
            }

            if (_uiManager.IsSuspended) {
                if (_menusClosedSince < 0f)
                    _menusClosedSince = Time.unscaledTime;

                if (_resumeNeedsDelay && Time.unscaledTime - _menusClosedSince < RESUME_DELAY_SECONDS)
                    return;

                _menusClosedSince = -1f;
                _uiManager.Resume();
            }

            // Typing in Puck's chat or a ref UI text box: keys belong to the text, not to hotkeys.
            // (AltGr is Ctrl+Alt on French keyboards and would otherwise switch focus)
            Keyboard keyboard = Keyboard.current;
            if (keyboard == null || GameMenus.ChatIsTyping() || _uiManager.IsTyping)
                return;

            if (keyboard[ToggleKey].wasPressedThisFrame)
                Toggle();

            if (_uiManager.IsVisible && keyboard.altKey.wasPressedThisFrame)
                _uiManager.ToggleInputFocus();
        }

        /// <summary>
        /// Function that reads the name of a key that can be used to show and hide the ref UI.
        /// The names are the ones of the input system of Unity (F8, K, Numpad0, etc.), a single digit being the digit key of the top row.
        /// Escape, Enter, Tab and Alt are refused, they are used by the game and by the ref UI.
        /// </summary>
        /// <param name="keyName">String, name of the key. Not case sensitive.</param>
        /// <param name="key">Key, key found.</param>
        /// <returns>Bool, true if the name is the name of a usable key.</returns>
        internal static bool TryParseKey(string keyName, out Key key) {
            key = Key.None;
            if (string.IsNullOrWhiteSpace(keyName))
                return false;

            keyName = keyName.Trim();
            if (keyName.Length == 1 && char.IsDigit(keyName[0]))
                keyName = "Digit" + keyName;

            // A number would be read as the value of the enum instead of the name of a key.
            if (!char.IsLetter(keyName[0]) || !Enum.TryParse(keyName, true, out Key parsedKey) || !Enum.IsDefined(typeof(Key), parsedKey))
                return false;

            switch (parsedKey) {
                case Key.None:
                case Key.Escape:
                case Key.Enter:
                case Key.NumpadEnter:
                case Key.Tab:
                case Key.LeftAlt:
                case Key.RightAlt:
                    return false;
            }

            // Dummy key of the input system, it is never pressed.
            if (parsedKey.ToString() == "IMESelected")
                return false;

            key = parsedKey;
            return true;
        }

        /// <summary>
        /// Method that updates what shows the key of the ref UI, after it has been changed in the client config.
        /// </summary>
        internal static void OnToggleKeyChanged() {
            if (_uiManager != null)
                _uiManager.RefreshHint();
        }

        /// <summary>
        /// Method that hides the ref UI if it is shown. Used when the ref UI gets disabled in the client config.
        /// </summary>
        internal static void Hide() {
            if (_uiManager == null)
                return;

            _uiManager.CancelResume();
            if (_uiManager.IsVisible)
                _uiManager.HideUI();
        }

        /// <summary>
        /// Method that shows the ref UI if it is hidden, or hides it if it is shown.
        /// It can only be shown from the spectator camera, with the ref UI enabled in the client config.
        /// </summary>
        private static void Toggle() {
            if (_uiManager.IsVisible) {
                _uiManager.HideUI();
                return;
            }

            if (!Ruleset.ClientConfig.RefUI) {
                RefUILog.Log($"{ToggleKeyName} pressed, but the ref UI is disabled. (/refui true to enable)");
                return;
            }

            if (StandaloneModIsLoaded()) {
                if (!_standaloneModWarningShown) {
                    _standaloneModWarningShown = true;
                    SystemFunc.AddClientChatMessage("The RefModeUI mod is also enabled, so the ref UI of Ruleset stays closed. RefModeUI is now part of Ruleset : you can unsubscribe from it.");
                }

                return;
            }

            if (GameCamera.ActiveType() != GameCameraType.Spectator) {
                RefUILog.Log($"{ToggleKeyName} pressed, but not in spectator camera.");
                return;
            }

            _uiManager.ShowUI();
        }

        /// <summary>
        /// Method that closes the ref UI when the game switches to a camera that is not a spectating one (joined a team, etc.).
        /// </summary>
        private static void CheckCamera() {
            GameCameraType type = GameCamera.ActiveType();
            if (type == _lastCameraType)
                return;

            _lastCameraType = type;
            if (type == GameCameraType.None || _camerasKeepingUIOpen.Contains(type))
                return;

            if (_uiManager.IsSuspended) {
                // e.g. joined a team from the Escape menu: don't bring the ref UI back.
                RefUILog.Log($"Camera switched to {type} while a game menu was open, ref UI stays closed.");
                _uiManager.CancelResume();
                return;
            }

            if (!_uiManager.IsVisible)
                return;

            RefUILog.Log($"Camera switched to {type}, closing the ref UI.");
            _uiManager.HideUI();
        }

        /// <summary>
        /// Function that returns true if the standalone RefModeUI mod is loaded by the game.
        /// </summary>
        /// <returns>Bool, true if the standalone mod is loaded.</returns>
        private static bool StandaloneModIsLoaded() {
            try {
                return AppDomain.CurrentDomain.GetAssemblies().Any(x => x.GetName().Name == STANDALONE_MOD_ASSEMBLY_NAME);
            }
            catch (Exception ex) {
                RefUILog.LogError($"Error in {nameof(StandaloneModIsLoaded)}.\n{ex}");
                return false;
            }
        }
        #endregion
    }
}
