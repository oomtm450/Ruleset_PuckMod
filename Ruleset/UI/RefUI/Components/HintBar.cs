using UnityEngine.UIElements;

namespace oomtm450PuckMod_Ruleset.UI.RefUI.Components {
    /// <summary>
    /// Compact hint pill at the top of the screen: the hotkeys and which side currently has focus.
    /// Keys are highlighted with rich text so they read at a glance over the game.
    /// </summary>
    public sealed class HintBar {
        private const string KeyColorDark = "#FFBE3C";  // amber, readable on the dark pill
        private const string KeyColorLight = "#B35F00"; // darker amber, readable on the light pill

        private readonly Label _label;
        private bool _uiHasFocus = true;
        private bool _isLightTheme;

        public HintBar(Label label) {
            _label = label;
            if (_label == null) return;
            _label.pickingMode = PickingMode.Ignore; // never blocks clicks
            _label.enableRichText = true;
        }

        public void Update(bool uiHasFocus) {
            _uiHasFocus = uiHasFocus;
            Render();
        }

        /// <summary>Renders the hint again, after the key of the ref UI has been changed.</summary>
        public void Refresh() => Render();

        public void SetLightTheme(bool isLightTheme) {
            _isLightTheme = isLightTheme;
            Render();
        }

        private void Render() {
            if (_label == null) return;
            string focus = _uiHasFocus ? "UI" : "Game";
            _label.text = $"{Key(RefUIController.ToggleKeyName)} Hide UI   ·   {Key("Alt")} Focus: {focus}";
        }

        private string Key(string key) => $"<color={(_isLightTheme ? KeyColorLight : KeyColorDark)}>{key}</color>";
    }
}
