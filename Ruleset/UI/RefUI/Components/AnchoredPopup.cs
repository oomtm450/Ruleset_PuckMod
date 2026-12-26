using UnityEngine;
using UnityEngine.UIElements;

namespace oomtm450PuckMod_Ruleset.UI.RefUI.Components {
    /// <summary>
    /// A popup attached to an anchor panel: below it when there's room, otherwise above it
    /// (e.g. Linesman Calls dragged to the bottom of the screen), and kept inside the screen.
    /// Shared by the linesman team-select, disallow-goal and remove-penalty popups.
    /// </summary>
    public sealed class AnchoredPopup {
        private const float Gap = 8f;

        private readonly VisualElement _popup;
        private readonly VisualElement _anchor;

        public AnchoredPopup(VisualElement popup, VisualElement anchor) {
            _popup = popup;
            _anchor = anchor;

            // The popup's real size is only known after layout: reposition once it is.
            _popup?.RegisterCallback<GeometryChangedEvent>(evt => { if (IsVisible) Reposition(); });
        }

        public bool IsVisible => _popup != null && _popup.ClassListContains(UiClasses.PopupVisible);

        public void Show() {
            if (_popup == null) return;
            _popup.style.display = StyleKeyword.Null;
            _popup.AddToClassList(UiClasses.PopupVisible);
            _popup.BringToFront();
            Reposition();
        }

        public void Hide() => _popup?.RemoveFromClassList(UiClasses.PopupVisible);

        public void Toggle() {
            if (IsVisible) Hide();
            else Show();
        }

        private void Reposition() {
            if (_popup == null || _anchor == null) return;

            Rect anchor = _anchor.layout;
            float height = _popup.resolvedStyle.height;
            float width = _popup.resolvedStyle.width;
            float parentHeight = _popup.parent != null ? _popup.parent.resolvedStyle.height : float.NaN;
            float parentWidth = _popup.parent != null ? _popup.parent.resolvedStyle.width : float.NaN;

            float top = anchor.yMax + Gap;
            bool sizeKnown = !float.IsNaN(height) && !float.IsNaN(parentHeight) && parentHeight > 0f;
            if (sizeKnown && top + height > parentHeight)
                top = anchor.y - Gap - height; // no room below: open above the panel

            float left = anchor.x;
            if (!float.IsNaN(width) && !float.IsNaN(parentWidth) && parentWidth > 0f)
                left = Mathf.Min(left, parentWidth - width);

            _popup.style.top = Mathf.Max(0f, top);
            _popup.style.left = Mathf.Max(0f, left);
        }
    }
}
