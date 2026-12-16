using oomtm450PuckMod_Ruleset.UI.RefUI.Game;
using UnityEngine.UIElements;

namespace oomtm450PuckMod_Ruleset.UI.RefUI.Components {
    /// <summary>
    /// Switches input between the UI (cursor free, game input blocked, panels clickable)
    /// and the game (cursor locked, game input on, panels click-through).
    /// Puck is told about it through <see cref="RefUIInputView"/>, so the cursor and the game input are
    /// handled by Puck itself, in agreement with its own menus and chat.
    /// </summary>
    public sealed class InputFocusController {
        private readonly RefUIInputView _inputView;
        private readonly VisualElement[] _pickablePanels;
        private bool _hasFocus = true;
        private bool _isTyping;

        public bool HasFocus => _hasFocus;

        /// <summary>A ref UI text box (e.g. the referee name box) has keyboard focus.</summary>
        public bool IsTyping => _isTyping;

        public InputFocusController(RefUIInputView inputView, params VisualElement[] pickablePanels) {
            _inputView = inputView;
            _pickablePanels = pickablePanels;
        }

        public void Reset() => SetFocus(true);

        /// <summary>Gives the mouse to the UI (true) or to the game (false).</summary>
        public void SetFocus(bool uiHasFocus) {
            _hasFocus = uiHasFocus;
            Apply();
        }

        public void Toggle() {
            SetFocus(!_hasFocus);
            RefUILog.Log($"Input focus toggled. UI has focus: {_hasFocus}");
        }

        private void Apply() {
            if (_inputView != null)
                _inputView.WantsMouse = _hasFocus;

            var mode = _hasFocus ? PickingMode.Position : PickingMode.Ignore;
            foreach (var panel in _pickablePanels)
                if (panel != null) panel.pickingMode = mode;
        }

        /// <summary>
        /// The ref UI is hidden (closed, or stepping aside for a Puck menu): it no longer needs the mouse,
        /// so Puck decides the cursor and the game input from its own screens.
        /// </summary>
        public void Release() {
            SetTyping(false);
            if (_inputView != null)
                _inputView.WantsMouse = false;
        }

        /// <summary>
        /// While a ref UI text box has keyboard focus, the keys that open Puck's chat or scoreboard are
        /// ignored by Puck, so typing letters doesn't open the chat and Tab doesn't hide the ref UI.
        /// </summary>
        public void SetTyping(bool isTyping) {
            if (_isTyping == isTyping) return;
            _isTyping = isTyping;
            _inputView?.SetTyping(isTyping);
        }
    }
}
