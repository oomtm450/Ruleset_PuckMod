using oomtm450PuckMod_Ruleset.UI.RefUI.Game;
using oomtm450PuckMod_Ruleset.UI.RefUI.Components;
using oomtm450PuckMod_Ruleset.UI.RefUI.Panels;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

namespace oomtm450PuckMod_Ruleset.UI.RefUI {
    /// <summary>
    /// Builds the referee UI from the AssetBundle and drives its lifecycle (load, show, hide, unload).
    /// Panels are created once per load and handled uniformly through <see cref="IRefPanel"/>,
    /// so adding a panel means adding one line to <see cref="CreatePanels"/>.
    /// </summary>
    public class RefUIManager : MonoBehaviour {
        /// <summary>
        /// Floating panels: draggable by their header, minimizable to the taskbar, and
        /// click-through when the game has focus. The title class marks the header's title label.
        /// </summary>
        private static readonly (string PanelName, string TitleClass)[] FloatingPanels = {
            (UiNames.RedTeamPanel, UiClasses.TeamPanelTitle),
            (UiNames.BlueTeamPanel, UiClasses.TeamPanelTitle),
            (UiNames.LinesmanPanel, UiClasses.CallsPanelTitle),
            (UiNames.OptionsPanel, UiClasses.OptionsPanelTitle),
            (UiNames.StoppagePanel, UiClasses.CallsPanelTitle),
            (UiNames.HelpPanel, UiClasses.HelpPanelTitle),
            (UiNames.FaceoffPanel, UiClasses.FaceoffPanelTitle),
            (UiNames.ChangelogPanel, UiClasses.ChangelogPanelTitle),
        };

        private readonly ICommandSender _commands = new RulesetCommandSender();
        private readonly List<IRefPanel> _panels = new List<IRefPanel>();
        private readonly List<DraggablePanel> _draggables = new List<DraggablePanel>();

        // Per floating panel, same order as FloatingPanels: element, taskbar title, default display.
        private VisualElement[] _floating;
        private string[] _titles;
        private StyleEnum<DisplayStyle>[] _defaultDisplay;
        private bool _applyingLayout; // don't save while the saved layout is being applied or reset

        private UIDocument _uiDocument;
        private VisualElement _root;
        private InputFocusController _focus;
        private PopupMenu _menu;
        private HintBar _hint;
        private Taskbar _taskbar;
        private PanelVisibility _visibility;
        private RefUIInputView _inputView;

        public bool IsLoaded { get; private set; }
        public bool IsVisible { get; private set; }

        /// <summary>Hidden because a Puck menu is open; <see cref="Resume"/> brings it back.</summary>
        public bool IsSuspended { get; private set; }

        /// <summary>A ref UI text box has keyboard focus (hotkeys are ignored meanwhile).</summary>
        public bool IsTyping => _focus != null && _focus.IsTyping;
        private bool _resumeWithUiFocus = true;

        public void LoadUI() {
            if (IsLoaded) {
                RefUILog.Log("UI already loaded, skipping.");
                return;
            }

            UiAssets assets = UiAssetLoader.Load();
            if (assets == null) return;

            _uiDocument = gameObject.AddComponent<UIDocument>();
            _uiDocument.panelSettings = assets.PanelSettings;
            _uiDocument.visualTreeAsset = assets.VisualTree;

            _root = _uiDocument.rootVisualElement;
            _root.styleSheets.Add(assets.StyleSheet);

            _floating = FloatingPanels.Select(p => _root.Q<VisualElement>(p.PanelName)).ToArray();
            _titles = new string[_floating.Length];
            _defaultDisplay = new StyleEnum<DisplayStyle>[_floating.Length];
            if (_inputView == null) {
                _inputView = gameObject.AddComponent<RefUIInputView>();
                _inputView.CancelHandler = HandleCancel;
            }
            _focus = new InputFocusController(_inputView, _floating);
            _visibility = new PanelVisibility(_root.Q<VisualElement>(UiNames.Root));
            _taskbar = new Taskbar(_root, _visibility);
            for (int i = 0; i < FloatingPanels.Length; i++) {
                VisualElement panel = _floating[i];
                Label title = panel?.Q<Label>(className: FloatingPanels[i].TitleClass);
                _titles[i] = title?.text ?? FloatingPanels[i].PanelName;
                _defaultDisplay[i] = panel != null ? panel.style.display : default(StyleEnum<DisplayStyle>);
                _draggables.Add(new DraggablePanel(panel, title));
                _taskbar.Register(panel, _titles[i]);
            }

            // Track keyboard focus in ref UI text boxes, so typing doesn't open chat or fire hotkeys.
            _root.RegisterCallback<FocusInEvent>(evt => _focus?.SetTyping(IsTextInput(evt.target)));
            _root.RegisterCallback<FocusOutEvent>(evt => { if (IsTextInput(evt.target)) _focus?.SetTyping(false); });

            _menu = new PopupMenu(_root);
            _hint = new HintBar(_root.Q<Label>(UiNames.ScreenHint));
            var theme = new ThemeController(_root);
            _hint.SetLightTheme(theme.IsLightTheme);
            theme.Changed += _hint.SetLightTheme;

            CreatePanels(assets);

            ApplySavedLayout();
            foreach (DraggablePanel draggable in _draggables)
                draggable.Moved += SaveLayout;
            _visibility.Changed += SaveLayout;

            _root.style.display = DisplayStyle.None;
            IsLoaded = true;
            RefUILog.Log("Ref UI loaded.");
        }

        private void CreatePanels(UiAssets assets) {
            _panels.Add(new PlayerListPanel(_root, _commands, _menu));
            _panels.Add(new GameCallPanel(_root, _commands));
            _panels.Add(new StoppagePanel(_root, _commands));
            _panels.Add(new OptionsPanel(_root, _commands, _visibility, ResetLayout));
            _panels.Add(new FaceoffSpotPanel(_root, _commands, assets.RinkBackground));
            _panels.Add(new ChangelogPanel(_root, _commands, _visibility));
        }

        public void UnloadUI() {
            if (!IsLoaded) return;

            if (IsVisible) HideUI();
            IsSuspended = false;
            SaveLayout();

            foreach (IRefPanel panel in _panels)
                panel.Dispose();
            _panels.Clear();
            _draggables.Clear();

            if (_uiDocument != null)
                Destroy(_uiDocument);
            if (_inputView != null)
                Destroy(_inputView);

            _uiDocument = null;
            _root = null;
            _focus = null;
            _menu = null;
            _hint = null;
            _taskbar = null;
            _visibility = null;
            _inputView = null;
            IsLoaded = false;
            RefUILog.Log("Ref UI unloaded.");
        }

        public void ShowUI() {
            if (!IsLoaded) {
                RefUILog.LogError("ShowUI called before LoadUI.");
                return;
            }

            IsVisible = true;
            _root.style.display = DisplayStyle.Flex;

            foreach (IRefPanel panel in _panels)
                panel.OnShow();
            foreach (DraggablePanel draggable in _draggables)
                draggable.RestorePosition();

            _focus.Reset();
            _hint.Update(_focus.HasFocus);
        }

        public void HideUI() {
            if (!IsLoaded) return;

            IsSuspended = false;
            IsVisible = false;
            DropKeyboardFocus();
            _menu.Close();
            _root.style.display = DisplayStyle.None;
            _focus.Release();
        }

        /// <summary>
        /// Steps aside for a Puck menu (pause menu, scoreboard, ...): hides the UI and gives the
        /// mouse back to the game, which the menu now owns.
        /// </summary>
        public void Suspend() {
            if (!IsLoaded || !IsVisible) return;

            DropKeyboardFocus();
            _resumeWithUiFocus = _focus.HasFocus;
            IsVisible = false;
            IsSuspended = true;
            _menu.Close();
            _root.style.display = DisplayStyle.None;
            _focus.Release();
            RefUILog.Log("Game menu opened, ref UI suspended.");
        }

        /// <summary>Shows the UI again after the Puck menu closed, with the focus it had before.</summary>
        public void Resume() {
            if (!IsSuspended) return;
            IsSuspended = false;
            ShowUI();
            _focus.SetFocus(_resumeWithUiFocus);
            _hint.Update(_focus.HasFocus);
            RefUILog.Log("Game menu closed, ref UI restored.");
        }

        /// <summary>Shows the current key of the ref UI in the hint at the top of the screen.</summary>
        public void RefreshHint() => _hint?.Refresh();

        /// <summary>Forgets a pending resume (e.g. the camera changed while a menu was open).</summary>
        public void CancelResume() => IsSuspended = false;

        public void ToggleInputFocus() {
            if (!IsVisible) return;
            DropKeyboardFocus();
            _menu.Close(); // the menu can't be used while the game has the mouse
            _focus.Toggle();
            _hint.Update(_focus.HasFocus);
        }

        // ---- Saved layout ----

        /// <summary>Restores positions, shown/hidden and minimized panels from the last session.</summary>
        private void ApplySavedLayout() {
            IReadOnlyDictionary<string, PanelLayout> saved = SettingsStore.Layout;
            if (saved.Count == 0) return;

            _applyingLayout = true;
            try {
                for (int i = 0; i < FloatingPanels.Length; i++) {
                    VisualElement panel = _floating[i];
                    if (panel == null || !saved.TryGetValue(FloatingPanels[i].PanelName, out PanelLayout layout)) continue;

                    if (layout.X.HasValue && layout.Y.HasValue)
                        _draggables[i].SetSavedPosition(new Vector2(layout.X.Value, layout.Y.Value));
                    panel.SetVisible(layout.Shown);
                    if (layout.Shown && layout.Minimized)
                        _visibility.Minimize(panel, _titles[i]);
                }
                foreach (DraggablePanel draggable in _draggables)
                    draggable.RestorePosition();
                RefUILog.Log($"Saved layout restored ({saved.Count} panels).");
            }
            finally {
                _applyingLayout = false;
            }
        }

        private void SaveLayout() {
            if (_applyingLayout || !IsLoaded || _floating == null) return;

            var layout = new Dictionary<string, PanelLayout>();
            for (int i = 0; i < FloatingPanels.Length; i++) {
                VisualElement panel = _floating[i];
                if (panel == null) continue;
                Vector2? position = _draggables[i].SavedPosition;
                layout[FloatingPanels[i].PanelName] = new PanelLayout {
                    X = position?.x,
                    Y = position?.y,
                    Shown = panel.IsShown(),
                    Minimized = _visibility.IsMinimized(panel),
                };
            }
            SettingsStore.SaveLayout(layout);
        }

        /// <summary>Back to the default layout: default positions and panels, nothing minimized.</summary>
        public void ResetLayout() {
            if (!IsLoaded) return;

            _applyingLayout = true;
            try {
                for (int i = 0; i < FloatingPanels.Length; i++) {
                    VisualElement panel = _floating[i];
                    if (panel == null) continue;
                    _visibility.Unminimize(panel);
                    _draggables[i].ResetPosition();
                    // Options stays open: the reset was just clicked there.
                    if (FloatingPanels[i].PanelName != UiNames.OptionsPanel)
                        panel.style.display = _defaultDisplay[i];
                }
            }
            finally {
                _applyingLayout = false;
            }

            SettingsStore.ClearLayout();
            RefUILog.Log("Layout reset to default.");
        }

        private void Update() {
            if (!IsVisible) return;

            foreach (IRefPanel panel in _panels)
                panel.OnUpdate();
            if (_focus.HasFocus) CloseMenusOnEmptyClick();
        }

        /// <summary>
        /// Clicking empty space (not on any ref UI panel, menu or popup) closes the player menu and
        /// any open team popup. Empty space isn't part of the UI, so it never gets a click event:
        /// the pointer is checked against the UI each time a mouse button goes down.
        /// </summary>
        private void CloseMenusOnEmptyClick() {
            Mouse mouse = Mouse.current;
            if (mouse == null || (!mouse.leftButton.wasPressedThisFrame && !mouse.rightButton.wasPressedThisFrame)) return;
            if (GameMenus.AnyOpen() || _root?.panel == null) return;

            Vector2 screen = mouse.position.ReadValue();
            screen.y = Screen.height - screen.y; // Input System is bottom-up, panels are top-down
            VisualElement picked = _root.panel.Pick(RuntimePanelUtils.ScreenToPanel(_root.panel, screen));
            bool onEmptySpace = picked == null || picked == _root || picked.name == UiNames.Root;
            if (!onEmptySpace) return;

            _menu.Close();
            foreach (IRefPanel panel in _panels)
                panel.OnClickOutside();
        }

        private static bool IsTextInput(IEventHandler target) {
            var element = target as VisualElement;
            return element != null && (element is TextField || element.GetFirstAncestorOfType<TextField>() != null);
        }

        /// <summary>Removes keyboard focus from any ref UI text box (and resumes the chat keys).</summary>
        private void DropKeyboardFocus() {
            _root?.focusController?.focusedElement?.Blur();
            _focus?.SetTyping(false);
        }

        /// <summary>
        /// Escape while the ref UI has the mouse: leaves a text box or closes the open menu and popups first.
        /// Returns false when there was nothing to close, so that Puck opens its pause menu as usual.
        /// </summary>
        private bool HandleCancel() {
            if (!IsVisible || _focus == null) return false;

            if (_focus.IsTyping) {
                DropKeyboardFocus();
                return true;
            }

            if (_menu != null && _menu.IsOpen) {
                _menu.Close();
                return true;
            }

            return false;
        }
    }
}
