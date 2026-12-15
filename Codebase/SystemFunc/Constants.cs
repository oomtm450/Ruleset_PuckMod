namespace Codebase {
    internal static class Constants {
        /// <summary>
        /// Const string, added current Puck Application.version to check for mod compatibility.
        /// </summary>
        internal const string CURRENT_APPLICATION_VERSION = "1572";

        /// <summary>
        /// Const string, prefix of all the mod's names.
        /// </summary>
        private const string MODS_PREFIX = "oomtm450_";

        /// <summary>
        /// Const string, name of the Stats mod.
        /// </summary>
        internal const string STATS_MOD_NAME = MODS_PREFIX + "stats";

        /// <summary>
        /// Const string, name of the Ruleset mod.
        /// </summary>
        internal const string RULESET_MOD_NAME = MODS_PREFIX + "ruleset";

        /// <summary>
        /// Const string, name of the Sounds mod.
        /// </summary>
        internal const string SOUNDS_MOD_NAME = MODS_PREFIX + "sounds";

        /// <summary>
        /// Const string, name of the Sounds mod.
        /// </summary>
        internal const string SOUNDSPACK_MOD_NAME = MODS_PREFIX + "soundspack";

        /// <summary>
        /// Const string, used for the communication from the server for the Sounds mod.
        /// </summary>
        internal const string SOUNDS_FROM_SERVER_TO_CLIENT = SOUNDS_MOD_NAME + "_server";

        /// <summary>
        /// Const string, used for the communication from the client for the Sounds mod.
        /// </summary>
        internal const string SOUNDS_FROM_CLIENT_TO_SERVER = SOUNDS_MOD_NAME + "_client";

        /// <summary>
        /// Const float, radius of the puck.
        /// </summary>
        internal const float PUCK_RADIUS = 0.14f;

        /// <summary>
        /// Const float, radius of a player.
        /// </summary>
        internal const float PLAYER_RADIUS = 0.25f;

        /// <summary>
        /// Const float, height of the net's crossbar.
        /// </summary>
        internal const float CROSSBAR_HEIGHT = 1.81f;

        /// <summary>
        /// Const float, height of a player's shoulders.
        /// </summary>
        internal const float SHOULDERS_HEIGHT = 1.882f;

        /// <summary>
        /// Const string, data name for SOG.
        /// </summary>
        public const string SOG = STATS_MOD_NAME + "SOG";

        /// <summary>
        /// Const string, data name for the save percentage.
        /// </summary>
        public const string SAVEPERC = STATS_MOD_NAME + "SAVEPERC";

        /// <summary>
        /// Const string, data name for blocked shots.
        /// </summary>
        public const string BLOCK = STATS_MOD_NAME + "BLOCK";

        /// <summary>
        /// Const string, data name for passes.
        /// </summary>
        public const string PASS = STATS_MOD_NAME + "PASS";

        /// <summary>
        /// Const string, data name for hits.
        /// </summary>
        public const string HIT = STATS_MOD_NAME + "HIT";

        /// <summary>
        /// Const string, data name for takeways.
        /// </summary>
        public const string TAKEAWAY = STATS_MOD_NAME + "TAKEAWAY";

        /// <summary>
        /// Const string, data name for turnovers.
        /// </summary>
        public const string TURNOVER = STATS_MOD_NAME + "TURNOVER";

        /// <summary>
        /// Const string, data name for +/-.
        /// </summary>
        public const string PLUSMINUS = STATS_MOD_NAME + "PLUSMINUS";

        /// <summary>
        /// Const string, data name for post.
        /// </summary>
        public const string POST = STATS_MOD_NAME + "POST";

        /// <summary>
        /// Const string, data name for pausing mods.
        /// </summary>
        public const string PAUSE = "pause";

        /// <summary>
        /// Const string, data name for enabling or disabling the logic in mods.
        /// </summary>
        public const string LOGIC = "logic";

        /// <summary>
        /// Const string, data name for telling mods that Ruleset changed phase manually.
        /// </summary>
        public const string CHANGED_PHASE = "chphase";

        /// <summary>
        /// Const string, data name for telling mods that Ruleset is going to do a faceoff.
        /// </summary>
        public const string NEXT_FACEOFF = "nextfaceoff";

        /// <summary>
        /// Const string, data name for telling Ruleset to do a faceoff now.
        /// </summary>
        public const string INSTANT_FACEOFF = "instantfaceoff";

        /// <summary>
        /// Const string, data name for giving a penalty. Also used by other mods with the Ruleset named event (server-side) : the value is the penalized player's Steam Id.
        /// </summary>
        public const string GIVE_PENALTY_DATANAME = "pen";

        /// <summary>
        /// Const string, data name for the penalty type (PenaltyType name, case insensitive, or its number) when another mod gives a penalty through the Ruleset named event.
        /// </summary>
        public const string PENALTY_TYPE_DATANAME = "pentype";

        /// <summary>
        /// Const string, data name for the optional Steam Id of the player who received the infraction when another mod gives a penalty through the Ruleset named event.
        /// </summary>
        public const string PENALTY_RECEIVING_PLAYER_DATANAME = "penreceiver";

        public const string REMOVE_PENALTY_DATANAME = "removepen";
        public const string PENALIZED_PLAYER_PENDING_DATANAME = "penplayerpending";
        public const string PENALIZED_PLAYERS_DATANAME = "penplayers";
        public const string UNPENALIZED_PLAYER_DATANAME = "unpenplayer";
        public const string PENALTIES_PAUSED_DATANAME = "penpaused";
        public const string PENALTIES_UNPAUSED_DATANAME = "penunpaused";
        public const string REMOVED_ALL_PENALTIES_DATANAME = "removedallpen";
        public const string REMOVE_ALL_PENALTIES_DATANAME = "removeallpen";
        public const string REMOVED_ALL_PENALTIES_REFMODE_DATANAME = REMOVED_ALL_PENALTIES_DATANAME + "ref";
        public const string REF_PAUSE_DATANAME = "refpause";
        public const string REF_UNPAUSE_DATANAME = "refunpause";
        public const string REF_NEXTFACEOFFSPOT_DATANAME = "refnextfaceoffspot";
        public const string REF_REVERTTOLASTFACEOFF_DATANAME = "refreverttolastfaceoff";
        public const string REF_CALLPENDING_DATANAME = "refcallpending";
        public const string REF_VOTE_DATANAME = "refvote";
        public const string REF_VOTEREMOVE_DATANAME = "refvoteremove";
        public const string REF_DISALLOWGOAL_DATANAME = "refdisallowgoal";
        public const string REF_FACEOFFVIOLATION_DATANAME = "reffaceoffviolation";
        public const string REF_INTENTIONALOFFSIDE_DATANAME = "refintentionaloff";
        public const string REFMODE_DATANAME = "refmode";
    }
}
