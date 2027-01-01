namespace oomtm450PuckMod_Ruleset.UI.RefUI {
    /// <summary>Element names from RefModeUI.uxml. Keep in sync with the Unity project in /UI.</summary>
    internal static class UiNames {
        // Panels
        internal const string Root = "root";
        internal const string RedTeamPanel = "red-team-panel";
        internal const string BlueTeamPanel = "blue-team-panel";
        internal const string LinesmanPanel = "linesman-panel";
        internal const string StoppagePanel = "stoppage-panel";
        internal const string HelpPanel = "help-panel";
        internal const string OptionsPanel = "options-panel";
        internal const string FaceoffPanel = "faceoff-panel";
        internal const string ChangelogPanel = "changelog-panel";

        // Changelog
        internal const string HelpVersionsButton = "help-versions-button";
        internal const string ChangelogCloseButton = "changelog-close-button";
        internal const string ChangelogScroll = "changelog-scroll";

        // Header buttons
        internal const string ToggleLightTheme = "toggle-light-theme";
        internal const string SettingsToggleButton = "settings-toggle-button";

        // Player lists / penalties
        internal const string RedTeamList = "red-team-list";
        internal const string BlueTeamList = "blue-team-list";
        internal const string ScreenHint = "screen-hint";
        internal const string RemoveAllPenaltiesButton = "btn-remove-all-penalties";

        // Linesman team-select popup
        internal const string TeamSelectPopup = "team-select-popup";
        internal const string TeamSelectLabel = "team-select-label";
        internal const string TeamSelectRed = "team-select-red";
        internal const string TeamSelectBlue = "team-select-blue";

        // Stoppage
        internal const string StoppagePause = "stoppage-btn-pause";
        internal const string StoppageUnpause = "stoppage-btn-unpause";
        internal const string StoppageDisallowGoal = "stoppage-btn-disallow-goal";
        internal const string DisallowGoalPopup = "disallow-goal-popup";
        internal const string DisallowGoalRed = "disallow-goal-red";
        internal const string DisallowGoalBlue = "disallow-goal-blue";
        internal const string StoppageRevertCount = "stoppage-revert-count";
        internal const string StoppageRevertN = "stoppage-btn-revert-n";
        internal const string StoppageRevertMinus = "stoppage-revert-minus";
        internal const string StoppageRevertPlus = "stoppage-revert-plus";

        // Options
        internal const string ToggleDisplayNames = "toggle-display-names";
        internal const string PanelChipTeams = "panel-chip-teams";
        internal const string PanelChipLinesman = "panel-chip-linesman";
        internal const string PanelChipStoppage = "panel-chip-stoppage";
        internal const string PanelChipFaceoff = "panel-chip-faceoff";
        internal const string PanelChipHelp = "panel-chip-help";
        internal const string ResetLayoutButton = "btn-reset-layout";
        internal const string AskToBeRefButton = "btn-asktoberef";
        internal const string VoteRemoveRefTarget = "voteremoveref-target";
        internal const string VoteRemoveRefButton = "btn-voteremoveref";
        internal const string RefModeSegments = "refmode-segments";
        internal const string SetRefModeButton = "btn-setrefmode";

        // Faceoff
        internal const string FaceoffRinkContainer = "faceoff-rink-container";
        internal const string FaceoffSetButton = "faceoff-set-button";
        internal const string FaceoffSpotPrefix = "faceoff-spot-";
    }

    /// <summary>USS class names from RefModeUI.uss.</summary>
    internal static class UiClasses {
        internal const string LightTheme = "light-theme";
        internal const string PopupVisible = "team-select-popup--visible";
        internal const string CallsButton = "calls-button";
        internal const string CallsButtonSelected = "calls-button--selected";
        internal const string PlayerButton = "player-button";
        internal const string PlayerPenalized = "player-button--penalized";
        internal const string PlayerVictim = "player-button--victim";
        internal const string FaceoffSpotSelected = "faceoff-spot-toggle--selected";
        internal const string ConfirmPending = "referee-action-button--confirm";
        internal const string ChangelogVersion = "changelog__version";
        internal const string ChangelogVersionCurrent = "changelog__version--current";
        internal const string ChangelogChange = "changelog__change";
        internal const string ChangelogCategory = "changelog__category";
        internal const string ChangelogCategoryAdded = "changelog__category--added";
        internal const string ChangelogCategoryRemoved = "changelog__category--removed";
        internal const string ChangelogCategoryFixed = "changelog__category--fixed";
        internal const string ChangelogPanelTitle = "changelog-panel__title";
        internal const string MinimizeButton = "panel-minimize-button";
        internal const string Taskbar = "taskbar";
        internal const string TaskbarChip = "taskbar__chip";
        internal const string ChipToggleOn = "chip-toggle--on";
        internal const string OptionsButtonAccent = "options-button--accent";
        internal const string SegmentButton = "segment-button";
        internal const string SegmentButtonSelected = "segment-button--selected";
        internal const string ContextMenu = "context-menu";
        internal const string ContextMenuItem = "context-menu__item";
        internal const string ContextMenuItemActive = "context-menu__item--active";
        internal const string ContextMenuArrow = "context-menu__arrow";
        internal const string ContextMenuHeader = "context-menu__header";
        internal const string ContextMenuSeparator = "context-menu__separator";

        // Drag-handle titles
        internal const string TeamPanelTitle = "team-panel__title";
        internal const string CallsPanelTitle = "calls-panel__title";
        internal const string OptionsPanelTitle = "options-panel__title";
        internal const string HelpPanelTitle = "help-panel__title";
        internal const string FaceoffPanelTitle = "faceoff-panel__title";
    }

    /// <summary>Paths of the assets inside the refuimenu AssetBundle.</summary>
    internal static class UiAssetPaths {
        internal const string BundleFolder = "ui";
        internal const string BundleName = "refuimenu";
        internal const string VisualTree = "assets/refmodeui.uxml";
        internal const string PanelSettings = "assets/refuipanelsettings.asset";
        internal const string StyleSheet = "assets/refmodeui.uss";
        internal const string RinkBackground = "assets/hockey_rink.png";
    }
}
