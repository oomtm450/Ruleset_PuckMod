namespace oomtm450PuckMod_Ruleset.UI.RefUI.Game {
    /// <summary>
    /// Single place where every referee command string is built (Factory).
    /// The commands are the chat commands of the mod, see <see cref="RulesetCommandSender"/>.
    /// </summary>
    public static class RefCommands {
        // ---- Linesman calls ----

        /// <summary>Stage 1 of a two-stage call: raise (or, with showRef = false, cancel) the pending signal.</summary>
        public static string CallPending(bool showRef, PlayerTeam team, string callCode) =>
            $"/refcallpending {(showRef ? "true" : "false")} {team.ToShortArg()} {callCode}";

        /// <summary>Commands of the form /{prefix}{red|blue}, e.g. /icred, /gintblue.</summary>
        public static string TeamSuffixed(string prefix, PlayerTeam team) => $"/{prefix}{team.ToArg()}";

        public static string FaceoffViolation(PlayerTeam team) => $"/reffaceoffviolation {team.ToShortArg()}";

        // ---- Referee calls ----

        /// <summary>/pen {code} {penalized} {victim}. Penalties without a victim pass "0".</summary>
        public static string Penalty(string penaltyCode, string penalizedSteamId, string victimSteamId) =>
            $"/pen {penaltyCode} {penalizedSteamId} {victimSteamId}";

        /// <summary>Removes one penalty from the team (requires ref powers).</summary>
        public static string RemovePenalty(PlayerTeam team) => $"/removepen {team.ToShortArg()}";

        /// <summary>Removes every active penalty (requires ref powers).</summary>
        public static string RemoveAllPenalties() => "/removeallpen";

        // ---- Stoppage ----

        public static string DisallowGoal(PlayerTeam team) => $"/refdisallowgoal {team.ToShortArg()}";
        public static string RevertToFaceoff(int stepsBack) => $"/refreverttolastfaceoff {stepsBack}";
        public static string Pause() => "/refpause";
        public static string Unpause() => "/refunpause";

        // ---- Faceoff ----

        // Codes : c, bbll, bblr, rbll, rblr, bdzl, bdzr, rdzl, rdzr.
        // The server ignores it unless the game phase is Play.
        public static string NextFaceoffSpot(string spotCode) => $"/refnextfaceoffspot {spotCode}";

        // ---- Options ----

        public static string VoteRef() => "/voteref";

        /// <summary>
        /// Starts (or votes in) a vote to remove a ref. Target is a player number, name or SteamID;
        /// null/empty means the caller steps down as ref.
        /// </summary>
        public static string VoteRemoveRef(string target) =>
            string.IsNullOrWhiteSpace(target) ? "/voteremoveref" : $"/voteremoveref {target.Trim()}";
        public static string SetRefMode(RefMode mode) => $"/refmode {(int)mode}";
    }
}
