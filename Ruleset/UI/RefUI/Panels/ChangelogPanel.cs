using oomtm450PuckMod_Ruleset.UI.RefUI.Game;
using oomtm450PuckMod_Ruleset.UI.RefUI.Components;
using System.Collections.Generic;
using UnityEngine.UIElements;

namespace oomtm450PuckMod_Ruleset.UI.RefUI.Panels {
    /// <summary>Scrollable "Versions" panel, opened from the Help panel, listing changelog.json.</summary>
    public sealed class ChangelogPanel : RefPanel {
        private readonly VisualElement _panel;

        public ChangelogPanel(VisualElement root, ICommandSender commands, PanelVisibility visibility) : base(root, commands) {
            _panel = root.Q<VisualElement>(UiNames.ChangelogPanel);
            root.BindClick(UiNames.HelpVersionsButton, () => visibility.Toggle(_panel));
            root.BindClick(UiNames.ChangelogCloseButton, () => visibility.Hide(_panel));

            Render(root.Q<ScrollView>(UiNames.ChangelogScroll), Changelog.LoadEmbedded());
        }

        private static void Render(ScrollView scroll, Changelog changelog) {
            if (scroll == null) return;
            scroll.Clear();

            foreach (ChangelogVersion entry in changelog.Versions) {
                bool isCurrent = entry.Version == RefUIController.VERSION;

                var header = new Label(isCurrent ? $"v{entry.Version}  ·  {entry.Date}  (installed)"
                                                 : $"v{entry.Version}  ·  {entry.Date}");
                header.AddToClassList(UiClasses.ChangelogVersion);
                if (isCurrent) header.AddToClassList(UiClasses.ChangelogVersionCurrent);
                scroll.Add(header);

                AddCategory(scroll, "Added", UiClasses.ChangelogCategoryAdded, entry.Added);
                AddCategory(scroll, "Removed", UiClasses.ChangelogCategoryRemoved, entry.Removed);
                AddCategory(scroll, "Fixed", UiClasses.ChangelogCategoryFixed, entry.Fixed);
            }
        }

        private static void AddCategory(ScrollView scroll, string title, string colorClass, List<string> items) {
            if (items == null || items.Count == 0) return;

            var heading = new Label(title.ToUpperInvariant());
            heading.AddToClassList(UiClasses.ChangelogCategory);
            heading.AddToClassList(colorClass);
            scroll.Add(heading);

            foreach (string item in items) {
                var line = new Label("•  " + item);
                line.AddToClassList(UiClasses.ChangelogChange);
                scroll.Add(line);
            }
        }
    }
}
