using System;
using System.Collections.Generic;
using UnityEngine.UIElements;

namespace oomtm450PuckMod_Ruleset.UI.RefUI.Components {
    /// <summary>
    /// Single source of truth for whether a floating panel is shown, hidden or minimized (Mediator).
    /// Options, the taskbar, the gear button and the Versions button all go through here, so they
    /// can never disagree: hiding a minimized panel removes its taskbar chip, and restoring a panel
    /// from the taskbar updates the Options chips through <see cref="Changed"/>.
    /// </summary>
    public sealed class PanelVisibility {
        private readonly VisualElement _popupRoot;
        private readonly HashSet<VisualElement> _minimized = new HashSet<VisualElement>();

        /// <summary>Any panel was shown, hidden, minimized or restored.</summary>
        public event Action Changed;

        /// <summary>A panel was minimized; the string is its title for the taskbar.</summary>
        public event Action<VisualElement, string> Minimized;

        /// <summary>A panel left the minimized state (restored, shown or hidden).</summary>
        public event Action<VisualElement> Unminimized;

        /// <param name="popupRoot">Element containing the popups to close when a panel is minimized.</param>
        public PanelVisibility(VisualElement popupRoot) {
            _popupRoot = popupRoot;
        }

        public bool IsMinimized(VisualElement panel) => panel != null && _minimized.Contains(panel);

        /// <summary>Visible on screen: shown and not minimized.</summary>
        public bool IsOnScreen(VisualElement panel) => panel != null && panel.IsShown() && !IsMinimized(panel);

        public void Show(VisualElement panel) {
            if (panel == null) return;
            ClearMinimized(panel);
            panel.SetVisible(true);
            panel.BringToFront();
            Changed?.Invoke();
        }

        public void Hide(VisualElement panel) {
            if (panel == null) return;
            ClearMinimized(panel);
            panel.SetVisible(false);
            Changed?.Invoke();
        }

        /// <summary>Hides the panel if it's on screen; otherwise shows it (restoring it if minimized).</summary>
        public void Toggle(VisualElement panel) {
            if (IsOnScreen(panel)) Hide(panel);
            else Show(panel);
        }

        /// <summary>Takes a panel out of the minimized state without changing whether it's shown.</summary>
        public void Unminimize(VisualElement panel) {
            if (panel == null || !IsMinimized(panel)) return;
            ClearMinimized(panel);
            Changed?.Invoke();
        }

        public void Minimize(VisualElement panel, string title) {
            if (panel == null || !_minimized.Add(panel)) return;
            // visibility (not display) keeps the panel's layout and position while it's minimized.
            panel.style.visibility = Visibility.Hidden;
            CloseOpenPopups();
            Minimized?.Invoke(panel, title);
            Changed?.Invoke();
        }

        private void ClearMinimized(VisualElement panel) {
            if (!_minimized.Remove(panel)) return;
            panel.style.visibility = StyleKeyword.Null;
            Unminimized?.Invoke(panel);
        }

        /// <summary>Popups are anchored to panels, so they shouldn't linger after a panel is minimized.</summary>
        private void CloseOpenPopups() {
            _popupRoot?.Query<VisualElement>(className: UiClasses.PopupVisible)
                       .ForEach(popup => popup.RemoveFromClassList(UiClasses.PopupVisible));
        }
    }
}
