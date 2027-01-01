using oomtm450PuckMod_Ruleset.UI.RefUI.Components;
using oomtm450PuckMod_Ruleset.UI.RefUI.Game;
using System.Collections.Generic;
using UnityEngine.UIElements;

namespace oomtm450PuckMod_Ruleset.UI.RefUI.Panels {
    /// <summary>
    /// Linesman Calls. Each call button opens a team-select popup.
    /// Two-stage calls: left click raises a pending signal for that team, a second left click
    /// formally calls it, right click cancels the pending signal. Single-stage calls are sent at once.
    /// A call can be pending for both teams independently; pending calls clear at the next faceoff.
    /// </summary>
    public sealed class GameCallPanel : RefPanel {
        private readonly AnchoredPopup _popup;
        private readonly Label _label;
        private readonly HashSet<(GameCallType Type, PlayerTeam Team)> _pendingCalls =
            new HashSet<(GameCallType, PlayerTeam)>();

        private GameCallDefinition _openCall; // call whose popup is open, or null

        public GameCallPanel(VisualElement root, ICommandSender commands) : base(root, commands) {
            _popup = new AnchoredPopup(root.Q<VisualElement>(UiNames.TeamSelectPopup),
                                       root.Q<VisualElement>(UiNames.LinesmanPanel));
            _label = root.Q<Label>(UiNames.TeamSelectLabel);

            foreach (GameCallDefinition call in GameCallDefinitions.All) {
                GameCallDefinition captured = call;
                root.BindClick(call.ButtonName, () => TogglePopup(captured));
            }

            BindTeamButton(UiNames.TeamSelectRed, PlayerTeam.Red);
            BindTeamButton(UiNames.TeamSelectBlue, PlayerTeam.Blue);

            Subscribe<GameStateChanged>(OnGameStateChanged);
        }

        public override void OnShow() => ClosePopup();

        public override void OnClickOutside() => ClosePopup();

        private void BindTeamButton(string name, PlayerTeam team) {
            Root.Q<VisualElement>(name).OnPointerButtons(
                onLeft: () => OnTeamLeftClick(team),
                onRight: () => OnTeamRightClick(team));
        }

        private bool IsPending(GameCallType type, PlayerTeam team) => _pendingCalls.Contains((type, team));

        private void TogglePopup(GameCallDefinition call) {
            if (_openCall == call) {
                ClosePopup();
                return;
            }

            _openCall = call;
            UpdateLabel();
            _popup.Show();
        }

        private void ClosePopup() {
            _openCall = null;
            _popup.Hide();
        }

        private void OnTeamLeftClick(PlayerTeam team) {
            GameCallDefinition call = _openCall;
            if (call == null) return;

            if (!call.UsesTwoStageCall) {
                Send(call.BuildCallCommand(team));
                ClosePopup();
                return;
            }

            if (IsPending(call.Type, team)) {
                Send(call.BuildCallCommand(team));
                _pendingCalls.Remove((call.Type, team));
                RefUILog.Log($"Called {call.Type} for {team}.");
                ClosePopup();
            }
            else {
                Send(call.BuildPendingCommand(team, showRef: true));
                _pendingCalls.Add((call.Type, team));
                RefUILog.Log($"Pending {call.Type} raised for {team}.");
                UpdateLabel(); // popup stays open so either team can be clicked next
            }
        }

        private void OnTeamRightClick(PlayerTeam team) {
            GameCallDefinition call = _openCall;
            if (call == null) return;

            if (IsPending(call.Type, team)) {
                Send(call.BuildPendingCommand(team, showRef: false));
                _pendingCalls.Remove((call.Type, team));
                RefUILog.Log($"Cancelled pending {call.Type} for {team}.");
            }
            ClosePopup();
        }

        private void UpdateLabel() {
            if (_label == null || _openCall == null) return;

            var parts = new List<string>();
            if (IsPending(_openCall.Type, PlayerTeam.Blue)) parts.Add("Blue pending — click Blue again to call");
            if (IsPending(_openCall.Type, PlayerTeam.Red)) parts.Add("Red pending — click Red again to call");

            _label.text = parts.Count == 0
                ? $"Select team for: {_openCall.DisplayName}"
                : $"{_openCall.DisplayName}: {string.Join(" | ", parts)}";
        }

        private void OnGameStateChanged(GameStateChanged message) {
            if (message.NewGameState.Phase != GamePhase.FaceOff || _pendingCalls.Count == 0) return;

            RefUILog.Log($"Faceoff phase detected, clearing {_pendingCalls.Count} pending call(s).");
            _pendingCalls.Clear();
            ClosePopup();
        }
    }
}
