using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

namespace oomtm450PuckMod_Ruleset.UI.RefUI.Components {
    /// <summary>
    /// One entry of a <see cref="PopupMenu"/>. An item either runs an action or opens a submenu
    /// (Composite: a submenu is just a list of items), or is a header / separator.
    /// </summary>
    public sealed class MenuItem {
        public string Label { get; }
        public Action OnSelect { get; }
        public IReadOnlyList<MenuItem> Children { get; }
        public bool IsHeader { get; private set; }
        public bool IsSeparator { get; private set; }

        public bool HasChildren => Children != null && Children.Count > 0;

        private MenuItem(string label, Action onSelect, IReadOnlyList<MenuItem> children) {
            Label = label;
            OnSelect = onSelect;
            Children = children;
        }

        public static MenuItem Item(string label, Action onSelect) => new MenuItem(label, onSelect, null);
        public static MenuItem Submenu(string label, IReadOnlyList<MenuItem> children) => new MenuItem(label, null, children);
        public static MenuItem Header(string label) => new MenuItem(label, null, null) { IsHeader = true };
        public static MenuItem Separator() => new MenuItem(null, null, null) { IsSeparator = true };
    }

    /// <summary>
    /// Cascading popup menu drawn on top of the UI. Submenus open on hover or click to the right
    /// of their parent (or to the left near the screen edge). Clicking a leaf runs it and closes
    /// the menu; clicking anywhere outside closes it.
    /// </summary>
    public sealed class PopupMenu {
        /// <summary>Minimum column width; columns grow to fit their longest item.</summary>
        private const float MinColumnWidth = 170f;

        private readonly VisualElement _layer;
        private readonly List<VisualElement> _columns = new List<VisualElement>();

        /// <summary>Raised whenever the menu closes, whatever the reason.</summary>
        public event Action Closed;

        public bool IsOpen => _columns.Count > 0;

        /// <param name="layer">Full-screen element the menu is drawn in (the UI root).</param>
        public PopupMenu(VisualElement layer) {
            _layer = layer;
            // Trickle-down so the menu closes before the clicked element handles the event.
            _layer.RegisterCallback<PointerDownEvent>(OnLayerPointerDown, TrickleDown.TrickleDown);
        }

        /// <param name="panelPosition">Pointer position in panel coordinates (evt.position).</param>
        public void Show(Vector2 panelPosition, IReadOnlyList<MenuItem> items) {
            Close();
            Vector2 local = _layer.WorldToLocal(panelPosition);
            OpenColumn(0, items, local.x, local.y);
        }

        public void Close() {
            if (!IsOpen) return;
            CloseColumnsFrom(0);
            Closed?.Invoke();
        }

        private void OnLayerPointerDown(PointerDownEvent evt) {
            if (!IsOpen) return;
            var target = evt.target as VisualElement;
            foreach (VisualElement column in _columns)
                if (target != null && column.Contains(target)) return;
            Close();
        }

        private void OpenColumn(int level, IReadOnlyList<MenuItem> items, float x, float y) {
            CloseColumnsFrom(level);

            var column = new VisualElement { pickingMode = PickingMode.Position };
            column.AddToClassList(UiClasses.ContextMenu);
            column.style.position = Position.Absolute;
            column.style.minWidth = MinColumnWidth; // auto width: long labels never spill out
            column.style.left = x;
            column.style.top = y;

            foreach (MenuItem item in items)
                column.Add(CreateRow(level, item, column));

            _layer.Add(column);
            _columns.Add(column);

            // Keep the column on screen once its size is known.
            VisualElement parentColumn = level > 0 ? _columns[level - 1] : null;
            column.RegisterCallback<GeometryChangedEvent>(evt => ClampToLayer(column, parentColumn));
        }

        private VisualElement CreateRow(int level, MenuItem item, VisualElement column) {
            if (item.IsSeparator) {
                var sep = new VisualElement();
                sep.AddToClassList(UiClasses.ContextMenuSeparator);
                return sep;
            }

            if (item.IsHeader) {
                var header = new Label(item.Label);
                header.AddToClassList(UiClasses.ContextMenuHeader);
                return header;
            }

            var row = new VisualElement();
            row.AddToClassList(UiClasses.ContextMenuItem);
            row.Add(new Label(item.Label));
            if (item.HasChildren) {
                var arrow = new Label("▸");
                arrow.AddToClassList(UiClasses.ContextMenuArrow);
                row.Add(arrow);
            }

            void Activate() {
                foreach (VisualElement sibling in column.Children())
                    sibling.RemoveFromClassList(UiClasses.ContextMenuItemActive);
                row.AddToClassList(UiClasses.ContextMenuItemActive);

                if (item.HasChildren)
                    OpenSubmenu(level, item, row, column);
                else
                    CloseColumnsFrom(level + 1);
            }

            row.RegisterCallback<PointerEnterEvent>(evt => Activate());
            row.RegisterCallback<PointerDownEvent>(evt => {
                if (evt.button != (int)MouseButton.LeftMouse) return;
                evt.StopPropagation();
                if (item.HasChildren) {
                    Activate();
                    return;
                }
                Close();
                item.OnSelect?.Invoke();
            });

            return row;
        }

        private void OpenSubmenu(int level, MenuItem item, VisualElement row, VisualElement column) {
            if (_columns.Count > level + 1 && _columns[level + 1].userData == item) return; // already open

            // Right of the parent's actual width; ClampToLayer flips it left if it doesn't fit.
            float x = column.resolvedStyle.left + column.resolvedStyle.width;
            float y = column.resolvedStyle.top + row.layout.y;

            OpenColumn(level + 1, item.Children, x, y);
            _columns[level + 1].userData = item;
        }

        private void CloseColumnsFrom(int level) {
            for (int i = _columns.Count - 1; i >= level; i--) {
                _columns[i].RemoveFromHierarchy();
                _columns.RemoveAt(i);
            }
        }

        /// <summary>
        /// Keeps a column on screen once its real size is known. A submenu that would run off the
        /// right edge opens on the left of its parent instead; anything else is pushed back inside.
        /// </summary>
        private void ClampToLayer(VisualElement column, VisualElement parentColumn) {
            float maxTop = _layer.resolvedStyle.height - column.resolvedStyle.height;
            if (column.resolvedStyle.top > maxTop)
                column.style.top = Mathf.Max(0f, maxTop);

            float width = column.resolvedStyle.width;
            float maxLeft = _layer.resolvedStyle.width - width;
            if (column.resolvedStyle.left <= maxLeft) return;

            if (parentColumn != null && parentColumn.resolvedStyle.left - width >= 0f)
                column.style.left = parentColumn.resolvedStyle.left - width;
            else
                column.style.left = Mathf.Max(0f, maxLeft);
        }
    }
}
