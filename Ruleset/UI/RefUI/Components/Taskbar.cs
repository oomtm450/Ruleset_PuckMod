using System.Collections.Generic;
using UnityEngine.UIElements;

namespace oomtm450PuckMod_Ruleset.UI.RefUI.Components {
    /// <summary>
    /// View for minimized panels: adds a "–" button to each floating panel, and shows one chip per
    /// minimized panel at the bottom of the screen. All state lives in <see cref="PanelVisibility"/>;
    /// the taskbar only reacts to its events, so chips never outlive their minimized state.
    /// </summary>
    public sealed class Taskbar {
        private readonly VisualElement _bar;
        private readonly PanelVisibility _visibility;
        private readonly Dictionary<VisualElement, Button> _chips = new Dictionary<VisualElement, Button>();

        /// <param name="overlay">Element the taskbar is drawn in, above the panels.</param>
        public Taskbar(VisualElement overlay, PanelVisibility visibility) {
            _visibility = visibility;
            _bar = new VisualElement { name = UiClasses.Taskbar, pickingMode = PickingMode.Ignore };
            _bar.AddToClassList(UiClasses.Taskbar);
            overlay.Add(_bar);

            _visibility.Minimized += AddChip;
            _visibility.Unminimized += RemoveChip;
        }

        /// <summary>Adds a minimize button to the panel; <paramref name="title"/> labels its chip.</summary>
        public void Register(VisualElement panel, string title) {
            if (panel == null) return;

            var button = new Button(() => _visibility.Minimize(panel, title)) { text = "–", tooltip = "Minimize" };
            button.AddToClassList(UiClasses.MinimizeButton);
            panel.Add(button);
        }

        private void AddChip(VisualElement panel, string title) {
            if (_chips.ContainsKey(panel)) return;
            var chip = new Button(() => _visibility.Show(panel)) { text = title };
            chip.AddToClassList(UiClasses.TaskbarChip);
            _chips[panel] = chip;
            _bar.Add(chip);
        }

        private void RemoveChip(VisualElement panel) {
            if (!_chips.TryGetValue(panel, out Button chip)) return;
            chip.RemoveFromHierarchy();
            _chips.Remove(panel);
        }
    }
}
