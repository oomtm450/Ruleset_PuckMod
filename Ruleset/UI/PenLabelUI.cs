using Codebase;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading;
using UnityEngine;
using UnityEngine.UIElements;

namespace oomtm450PuckMod_Ruleset.UI {
    internal static class PenLabelUI {
        private const string PEN_LABEL_UI_FOLDER = "ui";
        private const string PEN_LABEL_UI_ASSET_BUNDLE = "penlabelui";
        private const string PEN_LABEL_UI_OVERLAY_ROOT_NAME = "penalty-overlay-root";

        private static readonly Color BLUE_TEAM_LABEL_COLOR = new Color32(64, 128, 255, 255);
        private static readonly Color RED_TEAM_LABEL_COLOR = new Color32(230, 60, 60, 255);

        internal static GameObject GameObject { get; set; } = null;

        private static AssetBundle _assetBundle = null;

        private static VisualElement _root = null;
        private static VisualElement _bluePanel = null;
        private static VisualElement _redPanel = null;

        private static int _hasPendingUpdate = 0;
        private static readonly LockDictionary<PlayerTeam, string> _pendingLabelText = new LockDictionary<PlayerTeam, string> {
            { PlayerTeam.Blue, ""},
            { PlayerTeam.Red, ""},
        };

        private static readonly LockDictionary<PlayerTeam, Label> _activeLabels = new LockDictionary<PlayerTeam, Label>();

        internal static LockList<(string SteamId, PausableTimer Timer)> PenaltyTimers { get; } = new LockList<(string SteamId, PausableTimer Timer)>();

        private static Timer _penaltiesLabelTimer = null;

        internal static void Initialize(VisualElement root) {
            _root = root;
            _bluePanel = _root.Q<VisualElement>("blue-team-panel");
            _redPanel = _root.Q<VisualElement>("red-team-panel");

            ApplyLayoutStyles(_root.Q<VisualElement>(PEN_LABEL_UI_OVERLAY_ROOT_NAME));

            AddTeamLabel(PlayerTeam.Blue);
            AddTeamLabel(PlayerTeam.Red);
        }

        internal static void AddTeamLabel(PlayerTeam team) {
            var label = new Label();
            label.AddToClassList("player-label");
            label.AddToClassList("player-name");
            label.AddToClassList(team == PlayerTeam.Blue ? "player-name--blue" : "player-name--red");
            ApplyLabelStyles(label, team);
            label.style.fontSize = Ruleset.ClientConfig.PenaltyLabelUIFontSize;

            GetPanel(team).Add(label);
            _activeLabels[team] = label;
        }

        private static VisualElement GetPanel(PlayerTeam team) => team == PlayerTeam.Blue ? _bluePanel : _redPanel;

        /// <summary>
        /// Method that sets the layout of the penalty timers from code : a strip at the bottom of the screen, with the blue team on the left half and the red team on the right half.
        /// The stylesheets of the asset bundle (its own and the default theme of Unity) only work with the Unity version that built it, so the styles they contain are set here instead.
        /// </summary>
        /// <param name="overlayRoot">VisualElement, element containing the two team panels.</param>
        private static void ApplyLayoutStyles(VisualElement overlayRoot) {
            // Default theme : the root of the document fills the screen.
            _root.style.position = Position.Absolute;
            _root.style.left = 0;
            _root.style.top = 0;
            _root.style.right = 0;
            _root.style.bottom = 0;

            if (overlayRoot != null) {
                overlayRoot.style.position = Position.Absolute;
                overlayRoot.style.left = 0;
                overlayRoot.style.right = 0;
                overlayRoot.style.bottom = 4;
                overlayRoot.style.flexDirection = FlexDirection.Row;
                overlayRoot.style.alignItems = Align.FlexEnd;
            }

            foreach (VisualElement panel in new VisualElement[] { _bluePanel, _redPanel }) {
                if (panel == null)
                    continue;

                panel.style.width = Length.Percent(50);
                panel.style.flexDirection = FlexDirection.Column;
                panel.style.alignItems = Align.Center;
            }
        }

        /// <summary>
        /// Method that sets the look of a penalty timers label from code. See <see cref="ApplyLayoutStyles"/> for the reason.
        /// </summary>
        /// <param name="label">Label, label to style.</param>
        /// <param name="team">PlayerTeam, team of the label.</param>
        private static void ApplyLabelStyles(Label label, PlayerTeam team) {
            // Default theme of the labels.
            label.style.flexGrow = 0;
            label.style.flexShrink = 0;
            label.style.flexBasis = StyleKeyword.Auto;
            label.style.whiteSpace = WhiteSpace.NoWrap;
            label.style.marginTop = 4;
            label.style.marginRight = 4;
            label.style.marginBottom = 2;
            label.style.marginLeft = 2;

            // Penalty timers label.
            label.style.paddingTop = 4;
            label.style.paddingRight = 10;
            label.style.paddingBottom = 4;
            label.style.paddingLeft = 10;
            label.style.unityFontStyleAndWeight = FontStyle.Bold;
            label.style.color = team == PlayerTeam.Blue ? BLUE_TEAM_LABEL_COLOR : RED_TEAM_LABEL_COLOR;
        }

        internal static void ChangeLabelsFontSize(int fontSize) {
            foreach (Label label in _activeLabels.Values)
                label.style.fontSize = fontSize;
        }

        internal static void AddPenaltiesLabel() {
            try {
                if (_activeLabels.Count != 0)
                    return;

                string bundlePath = SystemFunc.GetModContentPath(PEN_LABEL_UI_FOLDER, PEN_LABEL_UI_ASSET_BUNDLE);

                if (_assetBundle == null)
                    _assetBundle = AssetBundle.LoadFromFile(bundlePath);

                if (_assetBundle == null) {
                    Logging.LogError($"Failed to load AssetBundle !!! ({bundlePath})", Ruleset.ClientConfig);
                    return;
                }

                VisualTreeAsset visualTree = _assetBundle.LoadAsset<VisualTreeAsset>("assets/penlabelui.uxml");
                PanelSettings panelSettings = _assetBundle.LoadAsset<PanelSettings>("assets/penlabeluipanelsettings.asset");
                StyleSheet styleSheet = _assetBundle.LoadAsset<StyleSheet>("assets/penlabelui.uss");

                if (visualTree == null) {
                    Logging.LogError($"Missing {nameof(visualTree)} in asset bundle !!!", Ruleset.ClientConfig);
                    _assetBundle.Unload(false);
                    return;
                }

                if (panelSettings == null) {
                    Logging.LogError($"Missing {nameof(panelSettings)} in asset bundle !!!", Ruleset.ClientConfig);
                    _assetBundle.Unload(false);
                    return;
                }

                if (styleSheet == null) {
                    Logging.LogError($"Missing {nameof(styleSheet)} in asset bundle !!!", Ruleset.ClientConfig);
                    _assetBundle.Unload(false);
                    return;
                }

                _assetBundle.Unload(false);

                GameObject = new GameObject("PenLabelUI");
                GameObject.DontDestroyOnLoad(GameObject);
                UIDocument uiDocument = GameObject.AddComponent<UIDocument>();
                uiDocument.panelSettings = panelSettings;
                uiDocument.visualTreeAsset = visualTree;

                _root = uiDocument.rootVisualElement;
                _root.styleSheets.Add(styleSheet);

                Initialize(_root);

                _penaltiesLabelTimer = new Timer(PenaltiesLabelTimerCallback, null, 0, 1000);
            }
            catch (Exception ex) {
                Logging.LogError($"Error in {nameof(AddPenaltiesLabel)}.\n{ex}", Ruleset.ClientConfig);
            }
        }

        private static void PenaltiesLabelTimerCallback(object stateInfo) {
            try {
                if (Ruleset.Paused)
                    return;

                List<(string PlayerIdentity, PausableTimer Timer)> penaltyTimers = new List<(string, PausableTimer)>(PenaltyTimers);

                // Blue team.
                string penaltyTimersTextBlueTeam = "";
                var bluePenaltyTimers = penaltyTimers.Where(x => x.PlayerIdentity.StartsWith("B"));

                foreach (var timer in bluePenaltyTimers) {
                    TimeSpan ts = TimeSpan.FromMilliseconds(timer.Timer.MillisecondsLeft);
                    penaltyTimersTextBlueTeam += $"{timer.PlayerIdentity.Remove(0, 2)} {string.Format("{0}:{1:00}", (int)ts.TotalMinutes, ts.Seconds)}\n";
                }

                if (!string.IsNullOrEmpty(penaltyTimersTextBlueTeam))
                    penaltyTimersTextBlueTeam = penaltyTimersTextBlueTeam.Remove(penaltyTimersTextBlueTeam.Length - 1);

                var redPenaltyTimers = penaltyTimers.Where(x => x.PlayerIdentity.StartsWith("R"));

                // Red team.
                string penaltyTimersTextRedTeam = "";
                foreach (var timer in redPenaltyTimers) {
                    TimeSpan ts = TimeSpan.FromMilliseconds(timer.Timer.MillisecondsLeft);
                    penaltyTimersTextRedTeam += $"{timer.PlayerIdentity.Remove(0, 2)} {string.Format("{0}:{1:00}", (int)ts.TotalMinutes, ts.Seconds)}\n";
                }

                if (!string.IsNullOrEmpty(penaltyTimersTextRedTeam))
                    penaltyTimersTextRedTeam = penaltyTimersTextRedTeam.Remove(penaltyTimersTextRedTeam.Length - 1);

                // Queue for main-thread application instead of touching VisualElements here.
                _pendingLabelText[PlayerTeam.Blue] = penaltyTimersTextBlueTeam;
                _pendingLabelText[PlayerTeam.Red] = penaltyTimersTextRedTeam;
                Interlocked.Exchange(ref _hasPendingUpdate, 1);
            }
            catch (Exception ex) {
                _penaltiesLabelTimer.Change(Timeout.Infinite, Timeout.Infinite);
                _penaltiesLabelTimer.Dispose();
                _penaltiesLabelTimer = null;
                Logging.LogError($"Error in {nameof(PenaltiesLabelTimerCallback)}.\n{ex}", Ruleset.ClientConfig);
            }
        }

        internal static void ApplyPendingLabelUpdates() {
            if (_hasPendingUpdate != 1)
                return;

            try {
                if (_activeLabels.TryGetValue(PlayerTeam.Blue, out Label blueTeamLabel) && blueTeamLabel != null
                    && _pendingLabelText.TryGetValue(PlayerTeam.Blue, out string blueText)) {
                    blueTeamLabel.text = blueText;
                }

                if (_activeLabels.TryGetValue(PlayerTeam.Red, out Label redTeamLabel) && redTeamLabel != null
                    && _pendingLabelText.TryGetValue(PlayerTeam.Red, out string redText)) {
                    redTeamLabel.text = redText;
                }
            }
            catch (Exception ex) {
                Logging.LogError($"Error in {nameof(ApplyPendingLabelUpdates)}.\n{ex}", Ruleset.ClientConfig);
            }
            finally {
                Interlocked.Exchange(ref _hasPendingUpdate, 0);
            }
        }

        internal static void Dispose() {
            if (GameObject == null)
                return;

            GameObject.Destroy(GameObject);

            if (_penaltiesLabelTimer != null) {
                _penaltiesLabelTimer.Change(Timeout.Infinite, Timeout.Infinite);
                _penaltiesLabelTimer.Dispose();
                _penaltiesLabelTimer = null;
            }

            _root = null;
            _bluePanel = null;
            _redPanel = null;

            _activeLabels.Clear();
            PenaltyTimers.Clear();

            GameObject = null;
        }
    }
}
