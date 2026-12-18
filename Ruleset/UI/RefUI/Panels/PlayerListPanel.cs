using oomtm450PuckMod_Ruleset.UI.RefUI.Components;
using oomtm450PuckMod_Ruleset.UI.RefUI.Game;
using System.Collections.Generic;
using System.Text;
using UnityEngine;
using UnityEngine.UIElements;

namespace oomtm450PuckMod_Ruleset.UI.RefUI.Panels {
    /// <summary>
    /// Red and blue roster lists. Clicking a player (left or right) highlights them and opens
    /// the penalty menu built by <see cref="PenaltyMenuBuilder"/>. Rebuilds when the roster changes:
    /// the rosters are compared a few times per second while the UI is shown, which catches every
    /// kind of change (join, leave, team, position, number, name) without depending on game events.
    /// </summary>
    public sealed class PlayerListPanel : RefPanel {
        private readonly Dictionary<PlayerTeam, VisualElement> _lists;
        private readonly PopupMenu _menu;
        private readonly PenaltyMenuBuilder _menuBuilder;

        /// <summary>Seconds between two roster checks while the UI is shown.</summary>
        private const float RosterCheckInterval = 0.5f;

        private VisualElement _highlighted;
        private string _rosterSignature = "";
        private float _nextRosterCheck;

        public PlayerListPanel(VisualElement root, ICommandSender commands, PopupMenu menu)
            : base(root, commands) {
            _menu = menu;
            _menuBuilder = new PenaltyMenuBuilder(commands);
            _lists = new Dictionary<PlayerTeam, VisualElement> {
                { PlayerTeam.Red, root.Q<VisualElement>(UiNames.RedTeamList) },
                { PlayerTeam.Blue, root.Q<VisualElement>(UiNames.BlueTeamList) },
            };

            _menu.Closed += ClearHighlight;
        }

        public override void OnShow() {
            _menu.Close();
            Repopulate();
        }

        protected override void OnDispose() {
            _menu.Closed -= ClearHighlight;
        }

        public override void OnUpdate() {
            if (Time.unscaledTime < _nextRosterCheck) return;
            _nextRosterCheck = Time.unscaledTime + RosterCheckInterval;

            var rosters = ReadRosters();
            if (Signature(rosters) == _rosterSignature) return;

            RefUILog.Log("Roster changed, refreshing player lists.");
            _menu.Close(); // its victim list may be stale
            Populate(rosters);
        }

        private void Repopulate() {
            _nextRosterCheck = Time.unscaledTime + RosterCheckInterval;
            Populate(ReadRosters());
        }

        private Dictionary<PlayerTeam, List<PlayerInfo>> ReadRosters() {
            var rosters = new Dictionary<PlayerTeam, List<PlayerInfo>>();
            foreach (PlayerTeam team in _lists.Keys)
                rosters[team] = PlayerInfo.GetRoster(team);
            return rosters;
        }

        private void Populate(Dictionary<PlayerTeam, List<PlayerInfo>> rosters) {
            foreach (var entry in _lists) {
                VisualElement container = entry.Value;
                if (container == null) continue;
                container.Clear();

                foreach (PlayerInfo player in rosters[entry.Key])
                    container.Add(CreatePlayerButton(player));
            }
            _rosterSignature = Signature(rosters);
        }

        /// <summary>Text that changes whenever something shown in the lists or used by the menu changes.</summary>
        private static string Signature(Dictionary<PlayerTeam, List<PlayerInfo>> rosters) {
            var builder = new StringBuilder();
            foreach (var entry in rosters) {
                builder.Append(entry.Key).Append(':');
                foreach (PlayerInfo player in entry.Value)
                    builder.Append(player.SteamId).Append('|').Append(player.DisplayName).Append('|').Append(player.IsGoalie ? 'G' : 'S').Append(';');
                builder.Append('\n');
            }
            return builder.ToString();
        }

        private VisualElement CreatePlayerButton(PlayerInfo player) {
            var btn = new VisualElement();
            btn.AddToClassList(UiClasses.PlayerButton);
            btn.Add(new Label(player.DisplayName));
            btn.RegisterCallback<PointerDownEvent>(evt => {
                if (evt.button != (int)MouseButton.LeftMouse && evt.button != (int)MouseButton.RightMouse) return;
                OpenMenu(player, btn, evt.position);
                evt.StopPropagation();
            });
            return btn;
        }

        private void OpenMenu(PlayerInfo player, VisualElement btn, Vector2 position) {
            // Victims are read at click time so the list always matches the current roster.
            List<PlayerInfo> opponents = PlayerInfo.GetRoster(player.Team.Opponent());
            _menu.Show(position, _menuBuilder.Build(player, opponents));

            _highlighted = btn;
            _highlighted.AddToClassList(UiClasses.PlayerPenalized);
        }

        private void ClearHighlight() {
            _highlighted?.RemoveFromClassList(UiClasses.PlayerPenalized);
            _highlighted = null;
        }
    }
}
