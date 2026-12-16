using Codebase;

namespace oomtm450PuckMod_Ruleset.UI.RefUI.Game {
    /// <summary>
    /// Reads which of Puck's own menus are open. The ref UI steps aside while any of them is
    /// visible, so nothing overlaps the menus of the game.
    /// Polled every frame instead of hooking events: when the pause menu hands over to Settings
    /// or Team select, one closes before the other opens, and polling never sees that gap.
    /// </summary>
    public static class GameMenus {
        /// <summary>True if the pause menu, the scoreboard, the team/position select or a menu opened from them is showing.</summary>
        public static bool AnyOpen() {
            UINavigation navigation = GlobalStateManager.UINavigation;
            return navigation.IsScoreboardOpen || navigation.IsFriendsOpen || AnyScreenOpen();
        }

        /// <summary>
        /// True if a menu that can hand over to another menu is showing: the pause menu and the menus opened from it, the team select or the position select.
        /// The scoreboard is not one of them: it only shows while its key is held and nothing opens from it.
        /// </summary>
        public static bool AnyScreenOpen() {
            if (GlobalStateManager.UINavigation.Screen != UIScreen.None)
                return true;

            // The team select and the position select are shown from the phase of the local player.
            Player localPlayer = PlayerRegistry.LocalPlayer;
            if (!localPlayer)
                return false;

            PlayerPhase phase = localPlayer.GameState.Phase;
            return phase == PlayerPhase.TeamSelect || phase == PlayerPhase.PositionSelect;
        }

        /// <summary>True while the player is typing in Puck's chat (All or Team chat).</summary>
        public static bool ChatIsTyping() {
            UIChat chat = Managers.Get<UIChat>();
            return chat != null && chat.IsFocused;
        }
    }
}
