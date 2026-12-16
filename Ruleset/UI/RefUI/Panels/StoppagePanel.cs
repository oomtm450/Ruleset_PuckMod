using oomtm450PuckMod_Ruleset.UI.RefUI.Game;
using oomtm450PuckMod_Ruleset.UI.RefUI.Components;
using UnityEngine.UIElements;

namespace oomtm450PuckMod_Ruleset.UI.RefUI.Panels {
    /// <summary>
    /// Stoppage controls: pause/unpause, disallow a goal, and revert to a previous faceoff with the
    /// – / + stepper (1 = last faceoff), which replaces the separate Revert Last / 2nd Last buttons.
    /// </summary>
    public sealed class StoppagePanel : RefPanel {
        private readonly AnchoredPopup _disallowGoalPopup;
        private const int MinRevert = 1;
        private const int MaxRevert = 20;
        private const int DefaultRevert = 1; // 1 = the last faceoff

        private readonly Label _revertCountLabel;
        private int _revertCount = DefaultRevert;

        public StoppagePanel(VisualElement root, ICommandSender commands) : base(root, commands) {
            _revertCountLabel = root.Q<Label>(UiNames.StoppageRevertCount);
            root.BindClick(UiNames.StoppageRevertMinus, () => SetRevertCount(_revertCount - 1));
            root.BindClick(UiNames.StoppageRevertPlus, () => SetRevertCount(_revertCount + 1));
            root.BindClick(UiNames.StoppageRevertN, () => Send(RefCommands.RevertToFaceoff(_revertCount)));
            SetRevertCount(DefaultRevert);
            root.BindClick(UiNames.StoppagePause, () => Send(RefCommands.Pause()));
            root.BindClick(UiNames.StoppageUnpause, () => Send(RefCommands.Unpause()));

            _disallowGoalPopup = new AnchoredPopup(root.Q<VisualElement>(UiNames.DisallowGoalPopup),
                                                   root.Q<VisualElement>(UiNames.StoppagePanel));
            root.BindClick(UiNames.StoppageDisallowGoal, _disallowGoalPopup.Toggle);

            BindDisallowGoalTeam(UiNames.DisallowGoalRed, PlayerTeam.Red);
            BindDisallowGoalTeam(UiNames.DisallowGoalBlue, PlayerTeam.Blue);
        }

        public override void OnShow() => _disallowGoalPopup.Hide();

        public override void OnClickOutside() => _disallowGoalPopup.Hide();

        /// <summary>Stepper instead of a number box: no typing, and always a valid value.</summary>
        private void SetRevertCount(int value) {
            _revertCount = value < MinRevert ? MinRevert : value > MaxRevert ? MaxRevert : value;
            if (_revertCountLabel != null) _revertCountLabel.text = _revertCount.ToString();
        }

        private void BindDisallowGoalTeam(string name, PlayerTeam team) {
            Root.Q<VisualElement>(name).OnPointerButtons(
                onLeft: () => {
                    Send(RefCommands.DisallowGoal(team));
                    _disallowGoalPopup.Hide();
                },
                onRight: _disallowGoalPopup.Hide);
        }
    }
}
