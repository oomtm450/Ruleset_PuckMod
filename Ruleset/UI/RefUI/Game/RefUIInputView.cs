using System;
using UnityEngine.UIElements;

namespace oomtm450PuckMod_Ruleset.UI.RefUI.Game {
    /// <summary>
    /// Declares the needs of the ref UI to the UI system of the game, as one of its views.
    /// <para>
    /// Puck decides every frame if the mouse is shown and if the game input is blocked from its registered views
    /// (see UIManager.RefreshUIState). While the ref UI has the mouse, this view is "visible" and captures the input :
    /// Puck shows and frees the cursor itself, the spectator camera stops moving, and the chat, pause and scoreboard keys keep working.
    /// While a ref UI text box is being typed in, the view is also focused, which makes Puck ignore the chat and scoreboard keys.
    /// </para>
    /// The view has nothing to draw in the UI of the game : its element is an empty anchor.
    /// </summary>
    public sealed class RefUIInputView : UIView {
        private VisualElement _anchor;

        /// <summary>True while the ref UI is shown and has the mouse.</summary>
        public bool WantsMouse { get; set; }

        /// <summary>Called when Escape is pressed while the ref UI has the mouse. Returns true if the ref UI used the key (closed a menu, left a text box).</summary>
        public Func<bool> CancelHandler { get; set; }

        protected override bool ShouldBeVisible => WantsMouse;

        public override void Awake() {
            base.Awake();
            InputCapture = UIInputCapture.WhileVisible;
            UIManager.RegisterView(this);
        }

        public override void OnDestroy() {
            UIManager.UnregisterView(this);
            _anchor = null;
            base.OnDestroy();
        }

        /// <summary>A ref UI text box has (or lost) the keyboard.</summary>
        public void SetTyping(bool isTyping) {
            IsFocused = isTyping;
        }

        protected override VisualElement ResolveView(VisualElement root) {
            _anchor?.RemoveFromHierarchy();

            _anchor = new VisualElement { name = "RulesetRefUIInputAnchor", pickingMode = PickingMode.Ignore };
            _anchor.style.position = Position.Absolute;
            _anchor.style.width = 0;
            _anchor.style.height = 0;
            root.Add(_anchor);
            return _anchor;
        }

        protected override bool HandleCancel() {
            if (!IsVisible || CancelHandler == null)
                return false;

            try {
                return CancelHandler();
            }
            catch (Exception ex) {
                RefUILog.LogError($"Error in {nameof(HandleCancel)}.\n{ex}");
                return false;
            }
        }
    }
}
