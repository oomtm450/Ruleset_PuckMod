namespace oomtm450PuckMod_Ruleset.UI.RefUI.Game {
    public static class TeamExtensions {
        /// <summary>"red" / "blue", as used in commands such as /icred.</summary>
        public static string ToArg(this PlayerTeam team) => team == PlayerTeam.Red ? "red" : "blue";

        /// <summary>"r" / "b", as used in commands such as /refdisallowgoal r.</summary>
        public static string ToShortArg(this PlayerTeam team) => team == PlayerTeam.Red ? "r" : "b";
    }
}
