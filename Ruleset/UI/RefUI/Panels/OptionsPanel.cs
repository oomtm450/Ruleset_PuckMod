using oomtm450PuckMod_Ruleset.UI.RefUI.Game;
using oomtm450PuckMod_Ruleset.UI.RefUI.Components;
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine.UIElements;

namespace oomtm450PuckMod_Ruleset.UI.RefUI.Panels {
    /// <summary>
    /// Options, in three sections:
    ///   View    — player-name display, and one chip per panel to show/hide it (highlighted while shown).
    ///   Referee — vote to become ref; vote out a ref by number/name/SteamID, or step down when empty.
    ///   Mode    — pick a ref mode, then apply it (the apply button lights up while a change is pending).
    /// </summary>
    public sealed class OptionsPanel : RefPanel {
        private const string VoteTargetPlaceholder = "#, name, SteamID";

        private readonly VisualElement _optionsPanel;
        private readonly PanelVisibility _visibility;
        private readonly ConfirmButton _resetLayout;
        private readonly List<(Button Chip, VisualElement[] Panels)> _panelChips = new List<(Button, VisualElement[])>();

        private RefMode _selectedRefMode = RefMode.AI;
        private RefMode? _appliedRefMode; // unknown until applied from here
        private Button _applyButton;

        public OptionsPanel(VisualElement root, ICommandSender commands, PanelVisibility visibility, Action resetLayout)
            : base(root, commands) {
            _visibility = visibility;
            // Two clicks, like Remove All Penalties: a misclick shouldn't throw away a layout.
            _resetLayout = new ConfirmButton(root.Q<Button>(UiNames.ResetLayoutButton), () => {
                resetLayout();
                RefreshPanelChips();
            });
            _optionsPanel = root.Q<VisualElement>(UiNames.OptionsPanel);
            root.BindClick(UiNames.SettingsToggleButton, () => _visibility.Toggle(_optionsPanel));
            _visibility.Changed += RefreshPanelChips; // e.g. a panel restored from the taskbar

            BindDisplayNamesToggle();
            BindPanelChips();
            BindRefereeVotes();
            BindRefMode();
        }

        public override void OnShow() {
            RefreshPanelChips();
            _resetLayout.Disarm();
        }

        protected override void OnDispose() {
            _visibility.Changed -= RefreshPanelChips;
        }

        // ---- View ----

        private void BindDisplayNamesToggle() {
            Toggle toggle = Root.Q<Toggle>(UiNames.ToggleDisplayNames);
            if (toggle == null) return;
            toggle.SetValueWithoutNotify(GameSettings.ShowPlayerUsernames);
            toggle.RegisterValueChangedCallback(evt => GameSettings.ShowPlayerUsernames = evt.newValue);
        }

        private void BindPanelChips() {
            AddPanelChip(UiNames.PanelChipTeams, UiNames.RedTeamPanel, UiNames.BlueTeamPanel);
            AddPanelChip(UiNames.PanelChipLinesman, UiNames.LinesmanPanel);
            AddPanelChip(UiNames.PanelChipStoppage, UiNames.StoppagePanel);
            AddPanelChip(UiNames.PanelChipFaceoff, UiNames.FaceoffPanel);
            AddPanelChip(UiNames.PanelChipHelp, UiNames.HelpPanel);
        }

        private void AddPanelChip(string chipName, params string[] panelNames) {
            Button chip = Root.Q<Button>(chipName);
            VisualElement[] panels = panelNames.Select(n => Root.Q<VisualElement>(n)).Where(p => p != null).ToArray();
            if (chip == null || panels.Length == 0) return;

            chip.clicked += () => {
                // Hiding also clears a minimized state (and its taskbar chip);
                // showing restores a minimized panel.
                bool show = !_visibility.IsOnScreen(panels[0]);
                foreach (VisualElement panel in panels) {
                    if (show) _visibility.Show(panel);
                    else _visibility.Hide(panel);
                }
                _optionsPanel?.BringToFront(); // keep Options on top while using it
            };
            _panelChips.Add((chip, panels));
        }

        private void RefreshPanelChips() {
            foreach (var (chip, panels) in _panelChips)
                chip.EnableInClassList(UiClasses.ChipToggleOn, _visibility.IsOnScreen(panels[0]));
        }

        // ---- Referee ----

        private void BindRefereeVotes() {
            Root.BindClick(UiNames.AskToBeRefButton, () => Send(RefCommands.VoteRef()));

            TextField target = Root.Q<TextField>(UiNames.VoteRemoveRefTarget);
            Button voteOut = Root.Q<Button>(UiNames.VoteRemoveRefButton);
            if (target == null || voteOut == null) return;

            target.textEdition.placeholder = VoteTargetPlaceholder;
            target.textEdition.hidePlaceholderOnFocus = true;

            // The button says what will happen: empty box = step down yourself, otherwise vote that ref out.
            void UpdateVoteButton() => voteOut.text = string.IsNullOrWhiteSpace(target.value) ? "Step down" : "Vote out";
            target.RegisterValueChangedCallback(evt => UpdateVoteButton());
            UpdateVoteButton();

            voteOut.clicked += () => Send(RefCommands.VoteRemoveRef(target.value));
        }

        // ---- Mode ----

        private void BindRefMode() {
            _applyButton = Root.Q<Button>(UiNames.SetRefModeButton);
            if (_applyButton != null) {
                _applyButton.clicked += () => {
                    Send(RefCommands.SetRefMode(_selectedRefMode));
                    _appliedRefMode = _selectedRefMode;
                    UpdateApplyButton();
                };
            }

            BuildRefModeButtons();
            UpdateApplyButton();
        }

        /// <summary>One button per <see cref="RefMode"/>, built from the enum; the selected one is highlighted.</summary>
        private void BuildRefModeButtons() {
            VisualElement container = Root.Q<VisualElement>(UiNames.RefModeSegments);
            if (container == null) return;
            container.Clear();

            var buttons = new List<Button>();
            foreach (RefMode option in Enum.GetValues(typeof(RefMode))) {
                var button = new Button { text = DisplayName(option) };
                button.AddToClassList(UiClasses.SegmentButton);
                button.clicked += () => {
                    _selectedRefMode = option;
                    foreach (Button b in buttons)
                        b.EnableInClassList(UiClasses.SegmentButtonSelected, b == button);
                    UpdateApplyButton();
                };
                button.EnableInClassList(UiClasses.SegmentButtonSelected, option == _selectedRefMode);
                buttons.Add(button);
                container.Add(button);
            }
        }

        /// <summary>"Linesman" and "Referee" instead of LinesmanOnly and RefereeOnly, to fit the buttons.</summary>
        private static string DisplayName(RefMode mode) => mode.ToString().Replace("Only", "");

        private void UpdateApplyButton() {
            if (_applyButton == null) return;
            bool pending = _appliedRefMode != _selectedRefMode;
            _applyButton.text = pending ? $"Apply {DisplayName(_selectedRefMode)}" : $"{DisplayName(_selectedRefMode)} applied";
            _applyButton.EnableInClassList(UiClasses.OptionsButtonAccent, pending);
        }
    }
}
