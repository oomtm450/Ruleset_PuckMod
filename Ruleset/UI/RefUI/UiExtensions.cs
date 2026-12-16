using System;
using UnityEngine.UIElements;

namespace oomtm450PuckMod_Ruleset.UI.RefUI {
    /// <summary>Small helpers that remove repeated UI Toolkit boilerplate from the panels.</summary>
    internal static class UiExtensions {
        public static void SetVisible(this VisualElement element, bool visible) {
            if (element == null) return;
            element.style.display = visible ? DisplayStyle.Flex : DisplayStyle.None;
        }

        /// <summary>
        /// Whether the element is shown: its inline display if one was set (via <see cref="SetVisible"/>
        /// or UXML), otherwise its resolved display from USS.
        /// </summary>
        public static bool IsShown(this VisualElement element) {
            if (element == null) return false;
            StyleEnum<DisplayStyle> inline = element.style.display;
            if (inline.keyword == StyleKeyword.Undefined) return inline.value != DisplayStyle.None;
            return element.resolvedStyle.display != DisplayStyle.None;
        }

        /// <summary>Registers a click handler on the named button, if it exists.</summary>
        public static void BindClick(this VisualElement root, string buttonName, Action onClick) {
            root?.Q<Button>(buttonName)?.RegisterCallback<ClickEvent>(evt => onClick());
        }

        /// <summary>
        /// Registers left/right pointer-down handlers. Either may be null. The event is stopped
        /// whenever a handler ran, so clicks don't fall through to the game or parent panels.
        /// </summary>
        public static void OnPointerButtons(this VisualElement element, Action onLeft, Action onRight = null) {
            element?.RegisterCallback<PointerDownEvent>(evt => {
                Action handler = evt.button == (int)MouseButton.LeftMouse ? onLeft
                               : evt.button == (int)MouseButton.RightMouse ? onRight
                               : null;
                if (handler == null) return;
                handler();
                evt.StopPropagation();
            });
        }
    }
}
