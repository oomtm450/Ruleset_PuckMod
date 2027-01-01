using System;
using UnityEngine;
using UnityEngine.UIElements;

namespace oomtm450PuckMod_Ruleset.UI.RefUI.Components {
    /// <summary>
    /// Makes a panel draggable by its whole header strip: from the panel's top edge down to just
    /// below its title. This is an invisible zone rather than an overlay element, so buttons in the
    /// header (minimize, theme, settings, versions) keep working: presses on controls never start
    /// a drag. Pressing a panel also brings it to the front. The last position is remembered
    /// (and saved by the layout store through <see cref="Moved"/>); <see cref="ResetPosition"/>
    /// puts the panel back where the UXML/USS place it.
    /// </summary>
    public sealed class DraggablePanel {
        private const float FallbackHeaderHeight = 32f;
        private const float HeaderPaddingBelowTitle = 6f;

        private readonly VisualElement _panel;
        private readonly VisualElement _title;

        private bool _isDragging;
        private Vector2 _dragStartPointerPos;
        private Vector2 _dragStartPanelPos;
        private Vector2? _savedPosition;
        private bool _movedDuringDrag;

        // Inline position styles from the UXML, restored by ResetPosition.
        private readonly StyleEnum<Position> _defaultPosition;
        private readonly StyleLength _defaultLeft, _defaultTop, _defaultRight, _defaultBottom, _defaultMarginLeft, _defaultMarginRight;

        /// <summary>Raised when a drag ends with the panel at a new position.</summary>
        public event Action Moved;

        /// <summary>Position after the last drag (or restored from the saved layout); null = default.</summary>
        public Vector2? SavedPosition => _savedPosition;

        public DraggablePanel(VisualElement panel, VisualElement title) {
            _panel = panel;
            _title = title;
            if (_panel == null) return;

            _defaultPosition = _panel.style.position;
            _defaultLeft = _panel.style.left;
            _defaultTop = _panel.style.top;
            _defaultRight = _panel.style.right;
            _defaultBottom = _panel.style.bottom;
            _defaultMarginLeft = _panel.style.marginLeft;
            _defaultMarginRight = _panel.style.marginRight;

            // TrickleDown lets us see the press even when it lands on the title label.
            _panel.RegisterCallback<PointerDownEvent>(OnPointerDown, TrickleDown.TrickleDown);
            _panel.RegisterCallback<PointerMoveEvent>(OnPointerMove);
            _panel.RegisterCallback<PointerUpEvent>(OnPointerUp);
            _panel.RegisterCallback<PointerCaptureOutEvent>(evt => _isDragging = false);
        }

        /// <summary>Sets the position to restore (from the saved layout); applied by <see cref="RestorePosition"/>.</summary>
        public void SetSavedPosition(Vector2? position) => _savedPosition = position;

        /// <summary>Applies the saved position, pulled back on screen if it's outside (e.g. new resolution).</summary>
        public void RestorePosition() {
            if (_savedPosition == null || _panel == null) return;
            SetTopLeft(ClampToParent(_savedPosition.Value));
        }

        /// <summary>Forgets the saved position and puts the panel back at its default place.</summary>
        public void ResetPosition() {
            _savedPosition = null;
            if (_panel == null) return;
            _panel.style.position = _defaultPosition;
            _panel.style.left = _defaultLeft;
            _panel.style.top = _defaultTop;
            _panel.style.right = _defaultRight;
            _panel.style.bottom = _defaultBottom;
            _panel.style.marginLeft = _defaultMarginLeft;
            _panel.style.marginRight = _defaultMarginRight;
        }

        private Vector2 ClampToParent(Vector2 position) {
            VisualElement parent = _panel.parent;
            if (parent == null) return position;
            float parentWidth = parent.resolvedStyle.width, parentHeight = parent.resolvedStyle.height;
            if (float.IsNaN(parentWidth) || float.IsNaN(parentHeight) || parentWidth <= 0f || parentHeight <= 0f)
                return position; // layout not known yet

            // Keep at least the header reachable, so the panel can always be dragged back.
            float width = float.IsNaN(_panel.resolvedStyle.width) ? 0f : _panel.resolvedStyle.width;
            float x = Mathf.Clamp(position.x, 0f, Mathf.Max(0f, parentWidth - Mathf.Min(width, parentWidth)));
            float y = Mathf.Clamp(position.y, 0f, Mathf.Max(0f, parentHeight - FallbackHeaderHeight));
            return new Vector2(x, y);
        }

        private float HeaderHeight {
            get {
                if (_title == null || float.IsNaN(_title.worldBound.yMax)) return FallbackHeaderHeight;
                return _title.worldBound.yMax - _panel.worldBound.y + HeaderPaddingBelowTitle;
            }
        }

        private void OnPointerDown(PointerDownEvent evt) {
            if (evt.button != (int)MouseButton.LeftMouse) return;

            _panel.BringToFront();

            float localY = evt.position.y - _panel.worldBound.y;
            if (localY > HeaderHeight || IsOnControl(evt.target as VisualElement)) return;

            // Normalize to top/left before every drag: the panel may still have a `bottom`
            // or `right` from USS that would otherwise fight `top`/`left` during the drag.
            Rect panelWorld = _panel.worldBound;
            Rect parentWorld = _panel.parent.worldBound;
            SetTopLeft(new Vector2(panelWorld.x - parentWorld.x, panelWorld.y - parentWorld.y));

            _isDragging = true;
            _movedDuringDrag = false;
            _dragStartPointerPos = evt.position;
            _dragStartPanelPos = new Vector2(_panel.resolvedStyle.left, _panel.resolvedStyle.top);

            _panel.CapturePointer(evt.pointerId);
            evt.StopPropagation();
        }

        private void OnPointerMove(PointerMoveEvent evt) {
            if (!_isDragging || !_panel.HasPointerCapture(evt.pointerId)) return;

            Vector2 newPos = _dragStartPanelPos + ((Vector2)evt.position - _dragStartPointerPos);
            _panel.style.left = newPos.x;
            _panel.style.top = newPos.y;
            _savedPosition = newPos;
            _movedDuringDrag = true;
            evt.StopPropagation();
        }

        private void OnPointerUp(PointerUpEvent evt) {
            if (!_isDragging) return;
            _panel.ReleasePointer(evt.pointerId);
            _isDragging = false;
            evt.StopPropagation();
            if (_movedDuringDrag) Moved?.Invoke();
        }

        /// <summary>True if the press is on something clickable that must keep its own behavior.</summary>
        private bool IsOnControl(VisualElement target) {
            for (VisualElement e = target; e != null && e != _panel; e = e.parent) {
                if (e is Button || e is Toggle || e is TextField || e is IntegerField ||
                    e is DropdownField || e is ScrollView || e is Scroller)
                    return true;
            }
            return false;
        }

        private void SetTopLeft(Vector2 position) {
            _panel.style.position = Position.Absolute;
            _panel.style.left = position.x;
            _panel.style.top = position.y;
            _panel.style.right = StyleKeyword.Auto;
            _panel.style.bottom = StyleKeyword.Auto;
            _panel.style.marginLeft = 0;
            _panel.style.marginRight = 0;
        }
    }
}
