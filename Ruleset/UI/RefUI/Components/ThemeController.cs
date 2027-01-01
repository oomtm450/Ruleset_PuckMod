using System;
using UnityEngine.UIElements;

namespace oomtm450PuckMod_Ruleset.UI.RefUI.Components {
    /// <summary>Light/dark theme, switched by the "Light theme" checkbox in Options and saved by <see cref="SettingsStore"/>.</summary>
    public sealed class ThemeController {
        private readonly VisualElement _root;
        private bool _isLightTheme;

        public bool IsLightTheme => _isLightTheme;

        /// <summary>Raised after the theme changes, with true for light.</summary>
        public event Action<bool> Changed;

        public ThemeController(VisualElement root) {
            _root = root;
            _isLightTheme = SettingsStore.LightTheme;

            Toggle toggle = root.Q<Toggle>(UiNames.ToggleLightTheme);
            if (toggle != null) {
                toggle.SetValueWithoutNotify(_isLightTheme);
                toggle.RegisterValueChangedCallback(evt => SetLightTheme(evt.newValue));
            }
            Apply();
        }

        private void SetLightTheme(bool isLight) {
            if (_isLightTheme == isLight) return;
            _isLightTheme = isLight;
            Apply();
            Changed?.Invoke(_isLightTheme);
            SettingsStore.LightTheme = _isLightTheme;
        }

        private void Apply() => _root.EnableInClassList(UiClasses.LightTheme, _isLightTheme);
    }
}
