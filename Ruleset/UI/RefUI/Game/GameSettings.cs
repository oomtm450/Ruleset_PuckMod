namespace oomtm450PuckMod_Ruleset.UI.RefUI.Game {
    /// <summary>Settings of the game that the ref UI lets a referee change from its Options panel.</summary>
    public static class GameSettings {
        /// <summary>The names shown above the players ("Player names" checkbox). Changed the same way the settings menu of the game does.</summary>
        public static bool ShowPlayerUsernames {
            get => SettingsManager.ShowPlayerUsernames;
            set => EventManager.Trigger(new SettingsShowPlayerUsernamesChangeRequested(value));
        }
    }
}
