using System.Collections.Generic;
using UnityEngine.UIElements;

namespace oomtm450PuckMod_Ruleset.UI.RefUI.Components {
    /// <summary>
    /// Radio-style selection over visual elements: selecting an item highlights it with a USS
    /// class, selecting it again clears the selection. Used by the penalty list and faceoff spots.
    /// </summary>
    public sealed class SingleSelection<T> {
        private readonly string _selectedClass;
        private VisualElement _selectedElement;

        public SingleSelection(string selectedClass) {
            _selectedClass = selectedClass;
        }

        public bool HasValue { get; private set; }
        public T Value { get; private set; }

        /// <summary>Selects the item, or clears the selection if it was already selected.</summary>
        /// <returns>True if the item is now selected, false if it was deselected.</returns>
        public bool Toggle(T value, VisualElement element) {
            if (HasValue && EqualityComparer<T>.Default.Equals(Value, value)) {
                Clear();
                return false;
            }

            _selectedElement?.RemoveFromClassList(_selectedClass);
            element?.AddToClassList(_selectedClass);
            _selectedElement = element;
            Value = value;
            HasValue = true;
            return true;
        }

        public void Clear() {
            _selectedElement?.RemoveFromClassList(_selectedClass);
            _selectedElement = null;
            Value = default(T);
            HasValue = false;
        }
    }
}
