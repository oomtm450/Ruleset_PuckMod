using System;
using UnityEngine.UIElements;

namespace oomtm450PuckMod_Ruleset.UI.RefUI.Components {
    /// <summary>
    /// Two-click confirmation for destructive actions: the first click arms the button
    /// (changes its text and style), a second click within <see cref="ArmedDurationMs"/> runs the action.
    /// </summary>
    public sealed class ConfirmButton {
        private const long ArmedDurationMs = 3000;
        private const string ConfirmText = "Click again to confirm";

        private readonly Button _button;
        private readonly Action _onConfirmed;
        private readonly string _originalText;
        private IVisualElementScheduledItem _disarmTimer;
        private bool _armed;

        public ConfirmButton(Button button, Action onConfirmed) {
            _button = button;
            _onConfirmed = onConfirmed;
            if (_button == null) return;

            _originalText = _button.text;
            _button.RegisterCallback<ClickEvent>(evt => OnClick());
        }

        public void Disarm() {
            if (_button == null) return;
            _armed = false;
            _disarmTimer?.Pause();
            _button.text = _originalText;
            _button.RemoveFromClassList(UiClasses.ConfirmPending);
        }

        private void OnClick() {
            if (_armed) {
                Disarm();
                _onConfirmed();
                return;
            }

            _armed = true;
            _button.text = ConfirmText;
            _button.AddToClassList(UiClasses.ConfirmPending);
            _disarmTimer = _button.schedule.Execute(Disarm);
            _disarmTimer.ExecuteLater(ArmedDurationMs);
        }
    }
}
