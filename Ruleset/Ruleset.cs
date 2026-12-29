using Codebase;
using HarmonyLib;
using oomtm450PuckMod_Ruleset.Configs;
using oomtm450PuckMod_Ruleset.FaceoffViolation;
using oomtm450PuckMod_Ruleset.UI;
using oomtm450PuckMod_Ruleset.UI.RefUI;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.InputSystem.Utilities;
using UnityEngine.SceneManagement;
using UnityEngine.UIElements;

namespace oomtm450PuckMod_Ruleset {
    /// <summary>
    /// Class containing the main code for the Ruleset patch.
    /// </summary>
    public class Ruleset : IPuckPlugin {
        #region Constants
        /// <summary>
        /// Const string, version of the mod.
        /// </summary>
        private static readonly string MOD_VERSION = "1.2.0";

        /// <summary>
        /// ReadOnlyCollection of string, last released versions of the mod.
        /// </summary>
        private static readonly ReadOnlyCollection<string> OLD_MOD_VERSIONS = new ReadOnlyCollection<string>(new List<string> {
            "1.0.0",
            "1.0.0a",
            "1.0.0b",
            "1.0.1",
            "1.0.1a",
            "1.0.1b",
            "1.0.1c",
            "1.0.2",
            "1.0.3",
            "1.0.4",
            "1.0.4a",
            "1.0.5",
            "1.0.6",
            "1.0.6a",
            "1.0.6b",
            "1.0.7",
            "1.0.8",
            "1.1.0",
            "1.2.0DEV", // TODO
            "1.2.0DEV2",
            "1.2.0DEV3",
            "1.2.0DEV4",
            "1.2.0DEV5",
            "1.2.0DEV7",
            "1.2.0DEV8",
            "1.2.0DEV9",
            "1.2.0DEV10",
            "1.2.0DEV11",
            "1.2.0DEV12",
            "1.2.0DEV13",
        });

        /// <summary>
        /// ReadOnlyCollection of string, collection of datanames to not log.
        /// </summary>
        private static readonly ReadOnlyCollection<string> DATA_NAMES_TO_IGNORE = new ReadOnlyCollection<string>(new List<string> {
            "eventName",
            RefSignals.SHOW_SIGNAL_BLUE,
            RefSignals.SHOW_SIGNAL_RED,
            RefSignals.STOP_SIGNAL_BLUE,
            RefSignals.STOP_SIGNAL_RED,
            RefSignals.STOP_SIGNAL,
            RefSignals.SIGNAL_LABEL_BLUE,
            RefSignals.SIGNAL_LABEL_RED,
            "dive",
            "duration",
            Codebase.Constants.PENALTIES_PAUSED_DATANAME,
            Codebase.Constants.PENALTIES_UNPAUSED_DATANAME,
            Codebase.Constants.PAUSE,
            Codebase.Constants.CHANGED_PHASE,
            Codebase.Constants.REMOVED_ALL_PENALTIES_DATANAME,
            Codebase.Constants.PENALIZED_PLAYERS_DATANAME,
            Codebase.Constants.UNPENALIZED_PLAYER_DATANAME,
            Codebase.Constants.PENALIZED_PLAYER_PENDING_DATANAME,
            "pim",
        });

        private const int HARDCODED_SEED = 450;

        /// <summary>
        /// Const string, name of the directory of the sounds in the content of the mod.
        /// </summary>
        private const string SOUNDS_DIRECTORY_NAME = "sounds";

        /// <summary>
        /// Const string, extension of the sound files.
        /// </summary>
        private const string SOUND_EXTENSION = ".ogg";

        // Prefixes of the ref sounds. The files are named with the prefix followed by a number (icing_on_1.ogg, icing_on_2.ogg, etc.).
        // The number of sounds of each prefix is counted from the files of the sounds directory.
        private const string OFFSIDE_PENDING_AUDIO_PREFIX = "offside_on_";
        private const string OFFSIDE_CANCELLED_AUDIO_PREFIX = "offside_off_";

        private const string ICING_PENDING_AUDIO_PREFIX = "icing_on_";
        private const string ICING_CANCELLED_AUDIO_PREFIX = "icing_off_";

        internal const string REF_UI_DEFAULT_KEY = "F7";

        /// <summary>
        /// Const string, end of the chat messages of the server that announce a new referee. The clients replace the key with their own. (/refuikey)
        /// </summary>
        internal const string REF_UI_KEY_MESSAGE_SUFFIX = "(" + REF_UI_DEFAULT_KEY + " for UI)";

        private static Dictionary<PlayerTeam, Dictionary<string, Quaternion>> POSITION_ROTATION_ON_FACEOFF = null;

        /// <summary>
        /// Bool, true if the error telling that the goal credits of the game were not found has been logged.
        /// </summary>
        private static bool _goalCreditsErrorLogged = false;

        /// <summary>
        /// Bool, true if the error telling that the barrier collider of the level was not found has been logged.
        /// </summary>
        private static bool _barrierColliderNotFoundLogged = false;

        private const string TOGGLE_HIGHSTICK_DATANAME = Constants.MOD_NAME + "togglehs";
        private const string TOGGLE_ICING_DATANAME = Constants.MOD_NAME + "toggleicing";
        private const string TOGGLE_DEFERRED_ICING_DATANAME = Constants.MOD_NAME + "toggledeficing";
        private const string TOGGLE_OFFSIDE_DATANAME = Constants.MOD_NAME + "toggleoff";
        private const string TOGGLE_GINTERFERENCE_DATANAME = Constants.MOD_NAME + "togglegint";

        private const float Y_NETWORK_BOUND = 50f;
        #endregion

        #region Fields
        /// <summary>
        /// Harmony, harmony instance to patch the Puck's code.
        /// </summary>
        private static readonly Harmony _harmony = new Harmony(Constants.MOD_NAME);

        /// <summary>
        /// Bool, true if the mod has been patched in.
        /// </summary>
        private static bool _harmonyPatched = false;

        /// <summary>
        /// Dictionary of PlayerTeam and Random, client-side random of each team used to pick the ref sounds.
        /// Reseeded with the seed that the server sends with every ref signal of the team, so that every client picks the same sound.
        /// </summary>
        private static readonly Dictionary<PlayerTeam, System.Random> _refSoundsRNG = new Dictionary<PlayerTeam, System.Random> {
            { PlayerTeam.Blue, new System.Random(HARDCODED_SEED) },
            { PlayerTeam.Red, new System.Random(HARDCODED_SEED + 1) },
        };

        /// <summary>
        /// Dictionary of PlayerTeam and Random, server-side random of each team used to generate the seed sent with every ref signal of the team.
        /// </summary>
        private static readonly Dictionary<PlayerTeam, System.Random> _refSignalSeedRNG = new Dictionary<PlayerTeam, System.Random> {
            { PlayerTeam.Blue, new System.Random() },
            { PlayerTeam.Red, new System.Random(Guid.NewGuid().GetHashCode()) },
        };

        /// <summary>
        /// HashSet of string, keys (signal + team) of the ref calls whose pending sound was actually played.
        /// A cancelled sound is only played if its pending sound was played.
        /// </summary>
        private static readonly HashSet<string> _refSoundsPendingPlayed = new HashSet<string>();

        /// <summary>
        /// Dictionary of string and list of int, numbers of the ref sound files found in the sounds directory for each prefix, in ascending order.
        /// Filled the first time that a sound of the prefix is picked.
        /// </summary>
        private static readonly Dictionary<string, List<int>> _refSoundNumbers = new Dictionary<string, List<int>>();

        /// <summary>
        /// Bool, true if glass barriers have been lowered.
        /// </summary>
        private static bool _barriersLowered = false;

        /// <summary>
        /// Int, duration of a faceoff.
        /// </summary>
        internal static int FaceoffDuration { get; set; } = 3;

        /// <summary>
        /// Int, duration of a period.
        /// </summary>
        private static int _playDuration = 299;

        /// <summary>
        /// DateTime, DateTime of last play phase start.
        /// </summary>
        internal static DateTime LastPlayPhaseStartDateTime = DateTime.MinValue;

        /// <summary>
        /// LockList of PlayerIcing, positions of the players on the ice for icing logic.
        /// </summary>
        private static readonly LockList<PlayerIcing> _dictPlayersPositionsForIcing = new LockList<PlayerIcing>();

        /// <summary>
        /// LockList of Stick, stick that has to stay frozen.
        /// </summary>
        private static readonly LockList<Stick> _frozenSticks = new LockList<Stick>();

        /// <summary>
        /// LockDictionary of string and OffsideObject, dictionary of offside status of each player with steam Id as a key.
        /// </summary>
        private static readonly LockDictionary<string, OffsideObject> _isOffside = new LockDictionary<string, OffsideObject>();

        /// <summary>
        /// LockDictionary of string and bool, dictionary of number of frames since player has been in a no high stick situation with steam Id as a key.
        /// </summary>
        private static readonly LockDictionary<string, int> _noHighStickFrames = new LockDictionary<string, int>();

        /// <summary>
        /// LockDictionary of PlayerTeam and bool, dictionary for teams if high stick has to be called next frame.
        /// </summary>
        private static readonly LockDictionary<PlayerTeam, bool> _callHighStickNextFrame = new LockDictionary<PlayerTeam, bool> {
            { PlayerTeam.Blue, false },
            { PlayerTeam.Red, false },
        };

        /// <summary>
        /// LockDictionary of PlayerTeam and IcingObject, dictionary for teams if icing is possible if it reaches the end of the ice and its delta.
        /// Stopwatch is null if it is not possible.
        /// </summary>
        private static readonly LockDictionary<PlayerTeam, IcingObject> _isIcingPossible = new LockDictionary<PlayerTeam, IcingObject> {
            { PlayerTeam.Blue, new IcingObject() },
            { PlayerTeam.Red, new IcingObject() },
        };

        /// <summary>
        /// LockDictionary of PlayerTeam and bool, dictionary for teams if icing is active.
        /// </summary>
        private static readonly LockDictionary<PlayerTeam, bool> _isIcingActive = new LockDictionary<PlayerTeam, bool> {
            { PlayerTeam.Blue, false },
            { PlayerTeam.Red, false },
        };

        /// <summary>
        /// LockDictionary of PlayerTeam and DateTime, dictionary for teams of the time their icing became active. Used for the logs.
        /// </summary>
        private static readonly LockDictionary<PlayerTeam, DateTime> _icingActiveSince = new LockDictionary<PlayerTeam, DateTime> {
            { PlayerTeam.Blue, DateTime.MinValue },
            { PlayerTeam.Red, DateTime.MinValue },
        };

        /// <summary>
        /// Int, number of times the deferred icing logic ran in the physics update without deciding, since an icing became active. Used for the logs.
        /// </summary>
        private static int _deferredIcingUndecidedCount = 0;

        /// <summary>
        /// String, reason why the deferred icing logic did not decide the last time it ran in the physics update. Used for the logs.
        /// </summary>
        private static string _deferredIcingUndecidedReason = "";

        /// <summary>
        /// LockDictionary of PlayerTeam and bool, dictionary for teams if puck is behind hashmarks.
        /// </summary>
        private static readonly LockDictionary<PlayerTeam, bool> _isPuckBehindHashmarks = new LockDictionary<PlayerTeam, bool> {
            { PlayerTeam.Blue, false },
            { PlayerTeam.Red, false },
        };

        private static readonly LockDictionary<PlayerTeam, Timer> _isIcingActiveTimers = new LockDictionary<PlayerTeam, Timer> {
            { PlayerTeam.Blue, new Timer(ResetIcingCallback, PlayerTeam.Blue, Timeout.Infinite, Timeout.Infinite) },
            { PlayerTeam.Red, new Timer(ResetIcingCallback, PlayerTeam.Red, Timeout.Infinite, Timeout.Infinite) },
        };

        private static readonly LockDictionary<PlayerTeam, HighStickObject> _isHighStickActive = new LockDictionary<PlayerTeam, HighStickObject> {
            { PlayerTeam.Blue, new HighStickObject() },
            { PlayerTeam.Red, new HighStickObject() },
        };

        private static readonly LockDictionary<PlayerTeam, Timer> _isHighStickActiveTimers = new LockDictionary<PlayerTeam, Timer> {
            { PlayerTeam.Blue, new Timer(ResetHighStickCallback, PlayerTeam.Blue, Timeout.Infinite, Timeout.Infinite) },
            { PlayerTeam.Red, new Timer(ResetHighStickCallback, PlayerTeam.Red, Timeout.Infinite, Timeout.Infinite) },
        };

        private static readonly LockDictionary<PlayerTeam, Stopwatch> _goalieIntTimer = new LockDictionary<PlayerTeam, Stopwatch> {
            { PlayerTeam.Blue, null },
            { PlayerTeam.Red, null },
        };

        /// <summary>
        /// LockDictionary of PlayerTeam and Stopwatch, time since the first push of the current goalie interference window.
        /// Used so that a goal scored right after the first push still counts (ServerConfig.GInt.PushGoalGraceMilliseconds).
        /// </summary>
        private static readonly LockDictionary<PlayerTeam, Stopwatch> _goalieIntFirstPushTimer = new LockDictionary<PlayerTeam, Stopwatch> {
            { PlayerTeam.Blue, null },
            { PlayerTeam.Red, null },
        };

        private static readonly LockDictionary<Rule, (Vector3 Position, Codebase.Zone Zone)> _puckLastStateBeforeCall = new LockDictionary<Rule, (Vector3, Codebase.Zone)> {
            { Rule.None, (Vector3.zero, ZoneFunc.DEFAULT_ZONE) },
            { Rule.Offside, (Vector3.zero, ZoneFunc.DEFAULT_ZONE) },
            { Rule.Icing, (Vector3.zero, ZoneFunc.DEFAULT_ZONE) },
            { Rule.HighStick, (Vector3.zero, ZoneFunc.DEFAULT_ZONE) },
            { Rule.GoalieInt, (Vector3.zero, ZoneFunc.DEFAULT_ZONE) },
            { Rule.DelayOfGame, (Vector3.zero, ZoneFunc.DEFAULT_ZONE) },
        };

        /// <summary>
        /// Float, default height of the windows of the boards.
        /// </summary>
        private static float _boardWindowsDefaultHeight = -20.4f;

        /// <summary>
        /// Zone, current zone of the puck.
        /// </summary>
        private static Codebase.Zone _puckZone = ZoneFunc.DEFAULT_ZONE;

        /// <summary>
        /// Zone, zone of the puck when it was last touched.
        /// </summary>
        private static Codebase.Zone _puckZoneLastTouched = ZoneFunc.DEFAULT_ZONE;

        /// <summary>
        /// Float, last registered speed of the puck OnCollisionEnter on a stick.
        /// </summary>
        private static float _lastPuckSpeedOnCollisionEnter = 0f;

        /// <summary>
        /// LockDictionary of string and (PlayerTeam and Zone), dictionary of all the players' zone by steam Id.
        /// </summary>
        private static readonly LockDictionary<string, (PlayerTeam Team, Codebase.Zone Zone)> _playersZone = new LockDictionary<string, (PlayerTeam, Codebase.Zone)>();

        /// <summary>
        /// LockDictionary of string and Stopwatch, dictionary of all players current puck touch time.
        /// </summary>
        private static readonly LockDictionary<string, Stopwatch> _playersCurrentPuckTouch = new LockDictionary<string, Stopwatch>();

        /// <summary>
        /// LockDictionary of string and Stopwatch, dictionary of all players last puck possession time.
        /// </summary>
        private static readonly LockDictionary<string, Stopwatch> _playersLastTimePuckPossession = new LockDictionary<string, Stopwatch>();

        /// <summary>
        /// LockDictionary of ulong and DateTime, last time a mod out of date message was sent to a client (ulong clientId).
        /// </summary>
        private static readonly LockDictionary<ulong, DateTime> _sentOutOfDateMessage = new LockDictionary<ulong, DateTime>();

        /// <summary>
        /// LockDictionary of string and Stopwatch, dictionary of all players last puck OnCollisionStay or OnCollisionExit time.
        /// </summary>
        private static readonly LockDictionary<string, Stopwatch> _lastTimeOnCollisionStayOrExitWasCalled = new LockDictionary<string, Stopwatch>();

        /// <summary>
        /// Bool, true if phase was changed by Ruleset.
        /// </summary>
        private static bool _changedPhase = false;

        private static int _periodTickRemaining = -1;

        private static PlayerTeam _lastPlayerOnPuckTeam = TeamFunc.DEFAULT_TEAM;

        private static PlayerTeam _lastPlayerOnPuckTeamTipIncluded = TeamFunc.DEFAULT_TEAM;

        private static readonly LockDictionary<PlayerTeam, string> _lastPlayerOnPuckSteamId = new LockDictionary<PlayerTeam, string> {
            { PlayerTeam.Blue, "" },
            { PlayerTeam.Red, "" },
        };

        private static readonly LockDictionary<PlayerTeam, string> _lastPlayerOnPuckTipIncludedSteamId = new LockDictionary<PlayerTeam, string> {
            { PlayerTeam.Blue, "" },
            { PlayerTeam.Red, "" },
        };

        /// <summary>
        /// LockDictionary of string and (PlayerTeam and DateTime), dictionary of all DateTime of every player last puck touch.
        /// </summary>
        private static readonly LockDictionary<string, (PlayerTeam Team, DateTime LastTouchTime)> _playersOnPuckTipIncludedTime = new LockDictionary<string, (PlayerTeam, DateTime)>();

        /// <summary>
        /// LockDictionary of string and (PlayerTeam and DateTime), dictionary of all DateTime of every player last puck touch, without tip.
        /// </summary>
        private static readonly LockDictionary<string, (PlayerTeam Team, DateTime LastTouchTime)> _playersOnPuckTime = new LockDictionary<string, (PlayerTeam, DateTime)>();

        private static DateTime _puckDeflectedTimeSinceLastTouch = DateTime.MinValue;

        /// <summary>
        /// LockDictionary of string and DateTime, steamId of a player that dived and when he's supposed to get up.
        /// </summary>
        private static readonly LockDictionary<string, DateTime> _dives = new LockDictionary<string, DateTime>();

        private static float _lastForceOnPlayer = 0;

        private static string _lastForceOnPlayerPlayerSteamId = "";

        /// <summary>
        /// LockList of PlayerCollision, tracker for all player collisions.
        /// </summary>
        private static readonly LockList<PlayerCollision> _playerCollisions = new LockList<PlayerCollision>();

        /// <summary>
        /// Bool, true if there's a pause in play.
        /// </summary>
        private static bool _paused = false;

        private static bool _doFaceoff = false;

        /// <summary>
        /// Bool, true if the mod has registered with the named message handler for server/client communication.
        /// </summary>
        private static bool _hasRegisteredWithNamedMessageHandler = false;

        /// <summary>
        /// FaceoffSpot, where the next faceoff has to be taken.
        /// </summary>
        private static FaceoffSpot _nextFaceoffSpot = FaceoffSpot.Center;

        /// <summary>
        /// Float, average scale of the puck's x and z coordinate.
        /// </summary>
        private static float _puckScale = 1f;

        /// <summary>
        /// Float, half of the Y scale. (Half of 1.1y would be 1.05y)
        /// </summary>
        private static float _puckScaleYHalf = 1f;

        private static Rule _lastStoppageReason = Rule.None;

        private static readonly LockDictionary<PlayerTeam, int> _lastIcing = new LockDictionary<PlayerTeam, int> {
            { PlayerTeam.Blue, int.MaxValue },
            { PlayerTeam.Red, int.MaxValue },
        };

        private static readonly LockDictionary<PlayerTeam, int> _icingStaminaDrainPenaltyAmount = new LockDictionary<PlayerTeam, int> {
            { PlayerTeam.Blue, 0 },
            { PlayerTeam.Red, 0 },
        };

        internal static LockList<FaceoffState> Faceoffs { get; } = new LockList<FaceoffState>();

        private static readonly LockDictionary<PlayerTeam, LockList<FaceoffState>> _goals = new LockDictionary<PlayerTeam, LockList<FaceoffState>> {
            { PlayerTeam.Blue, new LockList<FaceoffState>() },
            { PlayerTeam.Red, new LockList<FaceoffState>() },
        };

        private static FaceOffPlayerUnfreezer _playerUnfreezer = null;

        private static FaceOffPuckValidator _puckValidator = null;

        internal static readonly LockDictionary<string, int> CurrentRefsSteamId = new LockDictionary<string, int>();

        private static readonly LockList<string> _permaRefsSteamId = new LockList<string>();

        private static readonly LockDictionary<string, bool> _playersHasBlockedFromChangingTeams = new LockDictionary<string, bool>();

        private static readonly LockDictionary<string, DateTime> _playersLastSlipDateTime = new LockDictionary<string, DateTime>();

        private static readonly LockDictionary<string, PlayerSprint> _playersLastSprintTime = new LockDictionary<string, PlayerSprint>();

        private static readonly LockDictionary<string, (string ByPlayerSteamId, DateTime DateTime)> _playersWasLastDivedIntoTime = new LockDictionary<string, (string, DateTime)>();

        private static readonly LockDictionary<string, (string ByPlayerSteamId, DateTime DateTime)> _playersWasLastHitWithoutPuckTime = new LockDictionary<string, (string, DateTime)>();

        private static readonly LockDictionary<string, (string ByPlayerSteamId, DateTime DateTime)> _playersWasLastRanIntoWithoutPuckTime = new LockDictionary<string, (string, DateTime)>();

        private static readonly LockDictionary<string, (string ByPlayerSteamId, DateTime DateTime)> _playersWasLastJumpedIntoWithoutPuckTime = new LockDictionary<string, (string, DateTime)>();

        private static readonly LockDictionary<string, (string ByPlayerSteamId, DateTime DateTime)> _playersWasLastChargedTime = new LockDictionary<string, (string, DateTime)>();

        private static float _arenaScaleX = 1f;
        private static float _arenaScaleY = 1f;
        private static float _arenaScaleZ = 1f;

        internal static float ArenaOffsetX { get; set; } = 0;
        internal static float ArenaOffsetY { get; set; } = 0;
        internal static float ArenaOffsetZ { get; set; } = 0;

        // Client-side.
        private static Label _penaltiesLabelBlue = null;

        private static Label _penaltiesLabelRed = null;

        private static RefSignals _refSignalsBlueTeam = null;

        private static RefSignals _refSignalsRedTeam = null;

        /// <summary>
        /// DateTime, last time client asked the server for startup data.
        /// </summary>
        private static DateTime _lastDateTimeAskStartupData = DateTime.MinValue;

        /// <summary>
        /// Bool, true if the server has responded and sent the startup data.
        /// </summary>
        private static bool _serverHasResponded = false;

        /// <summary>
        /// LockList of string, client-side list of the SteamId of the players that have a penalty (pending or being served), as sent by the server.
        /// </summary>
        private static readonly LockList<string> _clientPenalizedPlayersSteamId = new LockList<string>();

        /// <summary>
        /// Bool, true if the client asked to be warned because of versionning problems.
        /// </summary>
        private static bool _askForModOutOfDateWarning = false;

        /// <summary>
        /// Bool, true if the client needs to notify the user that the server is running an out of date version of the mod.
        /// </summary>
        private static bool _addServerModVersionOutOfDateMessage = false;

        /// <summary>
        /// Int, number of time client asked the server for startup data.
        /// </summary>
        private static int _askServerForStartupDataCount = 0;
        #endregion

        #region Properties
        /// <summary>
        /// ServerConfig, config set by the server.
        /// </summary>
        internal static Configs.ServerConfig ServerConfig { get; set; } = new Configs.ServerConfig();

        /// <summary>
        /// ServerConfig, backup of the server config.
        /// </summary>
        internal static Configs.ServerConfig ServerConfigBackup { get; set; } = null;

        /// <summary>
        /// ClientConfig, config set by the client.
        /// </summary>
        internal static Configs.ClientConfig ClientConfig { get; set; } = new Configs.ClientConfig();

        /// <summary>
        /// LockList of Penalty, list of penalty timers that have elapsed and need to be removed.
        /// </summary>
        internal static LockList<Penalty> PenaltyTimersElapsed { get; } = new LockList<Penalty>();

        /// <summary>
        /// FaceoffSpot, property of _nextFaceoffSpot.
        /// </summary>
        internal static FaceoffSpot NextFaceoffSpot {
            get {
                return _nextFaceoffSpot;
            }
            set {
                if (_nextFaceoffSpot != value) {
                    _nextFaceoffSpot = value;

                    try {
                        ModEvents.TriggerEvent(Codebase.Constants.RULESET_MOD_NAME, new Dictionary<string, object> { { Codebase.Constants.NEXT_FACEOFF, _nextFaceoffSpot.ToString() } });
                        if (!NetworkCommunication.GetDataNamesToIgnore().Contains(Codebase.Constants.NEXT_FACEOFF))
                            Logging.Log($"Sent data \"{Codebase.Constants.NEXT_FACEOFF}\" to {Codebase.Constants.RULESET_MOD_NAME}.", ServerConfig);
                    }
                    catch (Exception ex) {
                        Logging.LogError($"Error in {nameof(NextFaceoffSpot)} setter.\n{ex}", ServerConfig);
                    }
                }
            }
        }

        internal static bool Paused {
            get { return _paused; }
            set {
                _paused = value;
                try {
                    ModEvents.TriggerEvent(Codebase.Constants.RULESET_MOD_NAME, new Dictionary<string, object> { { Codebase.Constants.PAUSE, _paused.ToString() } });
                    if (!NetworkCommunication.GetDataNamesToIgnore().Contains(Codebase.Constants.PAUSE))
                        Logging.Log($"Sent data \"{Codebase.Constants.PAUSE}\" to {Codebase.Constants.RULESET_MOD_NAME}.", ServerConfig);
                }
                catch (Exception ex) {
                    Logging.LogError($"Error in {nameof(Paused)} setter.\n{ex}", ServerConfig);
                }
            }
        }

        private static bool ChangedPhase {
            get { return _changedPhase; }
            set {
                _changedPhase = value;
                try {
                    ModEvents.TriggerEvent(Codebase.Constants.RULESET_MOD_NAME, new Dictionary<string, object> { { Codebase.Constants.CHANGED_PHASE, _changedPhase.ToString() } });
                    if (!NetworkCommunication.GetDataNamesToIgnore().Contains(Codebase.Constants.CHANGED_PHASE))
                        Logging.Log($"Sent data \"{Codebase.Constants.CHANGED_PHASE}\" to {Codebase.Constants.RULESET_MOD_NAME}.", ServerConfig);
                }
                catch (Exception ex) {
                    Logging.LogError($"Error in {nameof(ChangedPhase)} setter.\n{ex}", ServerConfig);
                }
            }
        }

        /// <summary>
        /// LockList of string, system chat messages to send next frame.
        /// </summary>
        internal static LockList<string> SystemChatMessages { get; } = new LockList<string>();

        /// <summary>
        /// LockList of list of string, system data to send to all next frame.
        /// </summary>
        internal static LockList<List<string>> DataToSendToAll { get; } = new LockList<List<string>>();

        /// <summary>
        /// LockList of PlayerWithCoordinate, players to teleport next frame.
        /// </summary>
        internal static LockList<PlayerWithCoordinate> PlayersToTeleport { get; } = new LockList<PlayerWithCoordinate>();

        /// <summary>
        /// Bool, true if the mod's logic has to be runned.
        /// </summary>
        internal static bool Logic { get; set; } = true;

        /// <summary>
        /// Float, radius of the puck using its current scale.
        /// </summary>
        internal static float PuckRadius => Codebase.Constants.PUCK_RADIUS * _puckScale;

        /// <summary>
        /// RefMode, current ref mode.
        /// </summary>
        internal static RefMode CurrentRefMode = RefMode.AI;
        #endregion

        #region Harmony Patches
        #region Puck_OnCollision
        /// <summary>
        /// Class that patches the OnCollisionEnter event from Puck.
        /// </summary>
        [HarmonyPatch(typeof(Puck), "OnCollisionEnter")]
        public class Puck_OnCollisionEnter_Patch {
            [HarmonyPostfix]
            public static void Postfix(Puck __instance, Collision collision) {
                // If this is not the server or game is not started, do not use the patch.
                if (!ServerFunc.IsDedicatedServer() || _paused || Managers.Game.Phase != GamePhase.Play || !Logic)
                    return;

                try {
                    _puckScale = (__instance.transform.localScale.x + __instance.transform.localScale.z) / 2;
                    _puckScaleYHalf = 1f + ((__instance.transform.localScale.y - 1f) / 2f);

                    Stick stick = SystemFunc.GetStick(collision.gameObject);
                    if (!stick) {
                        PlayerBody playerBody = SystemFunc.GetPlayerBody(collision.gameObject);
                        if (!playerBody || !playerBody.Player)
                            return;

                        _puckZoneLastTouched = _puckZone;

                        // Icing logic. With deferred icing, the race for the puck decides the icing before the touch does.
                        if (DecideDeferredIcing(__instance))
                            return;

                        PlayerTeam playerOtherTeam = TeamFunc.GetOtherTeam(playerBody.Player.Team);
                        if (IsIcing(playerOtherTeam)) {
                            WarnIcing(false, playerOtherTeam);
                            ResetIcings(true);
                        }
                        else if (IsIcingPossible(__instance, playerOtherTeam))
                            ResetIcings();
                        else if (IsIcing(playerBody.Player.Team)) {
                            if (_playersZone.TryGetValue(playerBody.Player.SteamId, out var playerZone)) {
                                if (ZoneFunc.GetTeamZones(playerOtherTeam, true).Any(x => x == playerZone.Zone)) {
                                    WarnIcing(false, playerBody.Player.Team);
                                }
                            }
                            ResetIcings(true);
                        }
                        else if (IsIcingPossible(__instance, playerBody.Player.Team))
                            ResetIcings();
                        return;
                    }

                    if (!stick.Player)
                        return;

                    string currentPlayerSteamId = stick.Player.SteamId;
                    if (string.IsNullOrEmpty(currentPlayerSteamId))
                        return;

                    FaceOffPuckCollisionTracker.NotifyCollision(__instance, stick);

                    _puckZoneLastTouched = _puckZone;

                    _lastPuckSpeedOnCollisionEnter = __instance.Speed;

                    //Logging.Log($"Puck was hit by \"{stick.Player.SteamId} {stick.Player.Username}\" (enter)!", ServerConfig);

                    // Start tipped timer.
                    if (!_playersCurrentPuckTouch.TryGetValue(currentPlayerSteamId, out Stopwatch watch)) {
                        watch = new Stopwatch();
                        watch.Start();
                        _playersCurrentPuckTouch.Add(currentPlayerSteamId, watch);
                    }

                    string lastPlayerOnPuckSteamId = _lastPlayerOnPuckSteamId[_lastPlayerOnPuckTeam];

                    if (!_lastTimeOnCollisionStayOrExitWasCalled.TryGetValue(currentPlayerSteamId, out Stopwatch lastTimeCollisionExitWatch)) {
                        lastTimeCollisionExitWatch = new Stopwatch();
                        lastTimeCollisionExitWatch.Start();
                        _lastTimeOnCollisionStayOrExitWasCalled.Add(currentPlayerSteamId, lastTimeCollisionExitWatch);
                    }
                    else if (lastTimeCollisionExitWatch.ElapsedMilliseconds > ServerConfig.MaxPossessionMilliseconds || (!string.IsNullOrEmpty(lastPlayerOnPuckSteamId) && lastPlayerOnPuckSteamId != currentPlayerSteamId)) {
                        //if (lastPlayerOnPuckTipIncludedSteamId == currentPlayerSteamId || string.IsNullOrEmpty(lastPlayerOnPuckTipIncludedSteamId))
                        //Logging.Log($"{stick.Player.Username} had the puck for {((double)(watch.ElapsedMilliseconds - lastTimeCollisionExitWatch.ElapsedMilliseconds)) / 1000d} seconds.", ServerConfig);
                        watch.Restart();

                        if (!string.IsNullOrEmpty(lastPlayerOnPuckSteamId) && lastPlayerOnPuckSteamId != currentPlayerSteamId) {
                            if (_playersCurrentPuckTouch.TryGetValue(lastPlayerOnPuckSteamId, out Stopwatch lastPlayerWatch)) {
                                //Logging.Log($"{lastPlayerOnPuckTipIncludedSteamId} had the puck for {((double)(lastPlayerWatch.ElapsedMilliseconds - _lastTimeOnCollisionExitWasCalled[lastPlayerOnPuckTipIncludedSteamId].ElapsedMilliseconds)) / 1000d} seconds.", ServerConfig);
                                lastPlayerWatch.Reset();
                            }
                        }
                    }

                    // High stick logic.
                    if (IsHighStick(stick.Player.Team)) {
                        Puck puck = PuckRegistry.GetPuck();
                        if (puck && puck.Rigidbody.transform.position.y < PuckRadius + ArenaOffsetY) {
                            if (_isHighStickActive[stick.Player.Team].HandPass && _isHighStickActive[stick.Player.Team].PlayerSteamId == currentPlayerSteamId) {
                                _isHighStickActive[stick.Player.Team] = new HighStickObject();
                                WarnHighStick(false, stick.Player.Team);
                            }
                            else {
                                _isHighStickActiveTimers.TryGetValue(stick.Player.Team, out Timer highStickTimer);
                                highStickTimer.Change(Timeout.Infinite, Timeout.Infinite);

                                CallHighStick(stick.Player.Team);
                            }
                        }
                    }

                    if (_isHighStickActive[stick.Player.Team].IsActive && !_isHighStickActive[stick.Player.Team].AboveShoulders) {
                        Puck puck = PuckRegistry.GetPuck();
                        if (puck && puck.Rigidbody.transform.position.y < (ServerConfig.HighStick.MaxHeightNoGoal * _puckScaleYHalf) + ArenaOffsetY) {
                            _isHighStickActive[stick.Player.Team] = new HighStickObject();
                            WarnHighStick(false, stick.Player.Team);
                        }
                    }

                    PlayerTeam otherTeam = TeamFunc.GetOtherTeam(stick.Player.Team);

                    if (_isHighStickActive[otherTeam].IsActive) {
                        Puck puck = PuckRegistry.GetPuck();
                        if (puck && puck.Rigidbody.transform.position.y < (ServerConfig.HighStick.MaxHeightNoGoal * _puckScaleYHalf) + ArenaOffsetY) {
                            _isHighStickActive[otherTeam] = new HighStickObject();
                            WarnHighStick(false, otherTeam);
                        }
                    }

                    if (IsHighStick(otherTeam)) {
                        _isHighStickActive[otherTeam] = new HighStickObject();
                        WarnHighStick(false, otherTeam);
                    }

                    // Icing logic.
                    IcingLogicOnStickTouch(stick.Player, __instance);
                }
                catch (Exception ex) {
                    Logging.LogError($"Error in {nameof(Puck_OnCollisionEnter_Patch)} Postfix().\n{ex}", ServerConfig);
                }
            }
        }

        /// <summary>
        /// Class that patches the OnCollisionStay event from Puck.
        /// </summary>
        [HarmonyPatch(typeof(Puck), "OnCollisionStay")]
        public class Puck_OnCollisionStay_Patch {
            [HarmonyPostfix]
            public static void Postfix(Puck __instance, Collision collision) {
                try {
                    // If this is not the server or game is not started, do not use the patch.
                    if (!ServerFunc.IsDedicatedServer() || Paused || Managers.Game.Phase != GamePhase.Play || !Logic)
                        return;

                    DateTime now = DateTime.UtcNow;
                    if (collision.gameObject.name != "Bottom Collider")
                        _puckDeflectedTimeSinceLastTouch = now;

                    Stick stick = SystemFunc.GetStick(collision.gameObject);
                    if (!stick) {
                        PlayerBody playerBody = SystemFunc.GetPlayerBody(collision.gameObject);
                        if (!playerBody || !playerBody.Player || playerBody.Player.Team == PlayerTeam.None)
                            return;

                        string playerBodySteamId = playerBody.Player.SteamId;

                        _lastPlayerOnPuckTeamTipIncluded = playerBody.Player.Team;
                        _lastPlayerOnPuckTipIncludedSteamId[playerBody.Player.Team] = playerBodySteamId;

                        _playersOnPuckTipIncludedTime.AddOrUpdate(playerBodySteamId, (playerBody.Player.Team, now));

                        return;
                    }

                    _puckZoneLastTouched = _puckZone;

                    string currentPlayerSteamId = stick.Player.SteamId;

                    if (string.IsNullOrEmpty(currentPlayerSteamId))
                        return;

                    bool playerHasPossession = GetPuckCarrierSteamId(false) == currentPlayerSteamId;

                    if (!_lastTimeOnCollisionStayOrExitWasCalled.TryGetValue(currentPlayerSteamId, out Stopwatch lastTimeCollisionWatch)) {
                        lastTimeCollisionWatch = new Stopwatch();
                        _lastTimeOnCollisionStayOrExitWasCalled.Add(currentPlayerSteamId, lastTimeCollisionWatch);
                    }
                    lastTimeCollisionWatch.Restart();

                    if (!_noHighStickFrames.TryGetValue(currentPlayerSteamId, out int _))
                        _noHighStickFrames.Add(currentPlayerSteamId, int.MaxValue);

                    if (__instance && __instance.Rigidbody.transform.position.y <= (ServerConfig.HighStick.MaxHeightNoGoal * _puckScaleYHalf) + ArenaOffsetY)
                        _noHighStickFrames[currentPlayerSteamId] = 0;

                    var puckLastStateBeforeCallOffside = _puckLastStateBeforeCall[Rule.Offside];

                    bool isGoalie = Codebase.PlayerFunc.IsGoalie(stick.Player);

                    if (__instance) {
                        if (_lastPlayerOnPuckSteamId[_lastPlayerOnPuckTeam] == currentPlayerSteamId ||
                            !PuckFunc.PuckIsTipped(currentPlayerSteamId, ServerConfig.MaxTippedMilliseconds, _playersCurrentPuckTouch, _lastTimeOnCollisionStayOrExitWasCalled,
                                __instance.Speed, ServerConfig.PuckSpeedTippingRatio, _lastPuckSpeedOnCollisionEnter, isGoalie, __instance.Rigidbody.transform.position.y,
                                (ServerConfig.Faceoff.PuckIceContactHeight * 2f * _puckScaleYHalf) + ArenaOffsetY)) {
                            _lastPlayerOnPuckTeam = stick.Player.Team;
                            if (!isGoalie && playerHasPossession)
                                ResetGoalAndAssistAttribution(TeamFunc.GetOtherTeam(stick.Player.Team), __instance);

                            _lastPlayerOnPuckSteamId[stick.Player.Team] = currentPlayerSteamId;
                            _playersOnPuckTime.AddOrUpdate(currentPlayerSteamId, (stick.Player.Team, now));

                            _puckLastStateBeforeCall[Rule.Offside] = (__instance.Rigidbody.transform.position, _puckZone);
                        }

                        _puckLastStateBeforeCall[Rule.DelayOfGame] = _puckLastStateBeforeCall[Rule.GoalieInt] = (__instance.Rigidbody.transform.position, _puckZone);
                    }

                    _lastPlayerOnPuckTeamTipIncluded = stick.Player.Team;
                    _lastPlayerOnPuckTipIncludedSteamId[stick.Player.Team] = currentPlayerSteamId;
                    _playersOnPuckTipIncludedTime.AddOrUpdate(currentPlayerSteamId, (stick.Player.Team, now));

                    if (!isGoalie && PenaltyModule.PenaltyToBeCalled[stick.Player.Team]) {
                        if (playerHasPossession) {
                            CallPenalty(stick.Player.Team);
                            return;
                        }
                    }

                    PlayerTeam otherTeam = TeamFunc.GetOtherTeam(stick.Player.Team);
                    // Offside logic.
                    List<Codebase.Zone> otherTeamZones = ZoneFunc.GetTeamZones(otherTeam);
                    if (IsOffside(stick.Player.Team) && (_puckZone == otherTeamZones[0] || _puckZone == otherTeamZones[1])) {
                        float blueLineOtherTeamMiddleCoordinate = (float)ZoneFunc.GetMiddleZCoordinateOfIceElement(ZoneFunc.GetBlueLineForTeam(otherTeam));

                        int count = 0;
                        foreach (var player in Codebase.PlayerFunc.GetSpawnedPlayersByTeam(stick.Player.Team)) {
                            try {
                                if (!Codebase.PlayerFunc.IsPlayerPlaying(player))
                                    continue;

                                if (player.PlayerBody.transform.position.z >= 0 && blueLineOtherTeamMiddleCoordinate < 0)
                                    continue;

                                if (player.PlayerBody.transform.position.z <= 0 && blueLineOtherTeamMiddleCoordinate > 0)
                                    continue;

                                if (Math.Abs(player.PlayerBody.transform.position.z) - Math.Abs(blueLineOtherTeamMiddleCoordinate) < 2f * _arenaScaleZ) // TODO : Config.
                                    continue;

                                if (_isOffside.TryGetValue(player.SteamId, out OffsideObject offside) && ++count > 0)
                                    break;
                            }
                            catch { }
                        }

                        bool checkForIntentionalOffside = count > 0; // If there is someone too far behind the blue line, it is intentional.

                        var temp = _puckLastStateBeforeCall[Rule.Offside];
                        _puckLastStateBeforeCall[Rule.Offside] = puckLastStateBeforeCallOffside;
                        CallOffside(stick.Player.Team, null, checkForIntentionalOffside);
                        _puckLastStateBeforeCall[Rule.Offside] = temp;
                    }

                    // Icing logic.
                    IcingLogicOnStickTouch(stick.Player, __instance);
                }
                catch (Exception ex) {
                    Logging.LogError($"Error in {nameof(Puck_OnCollisionStay_Patch)} Postfix().\n{ex}", ServerConfig);
                }
            }
        }

        /// <summary>
        /// Class that patches the OnCollisionExit event from Puck.
        /// </summary>
        [HarmonyPatch(typeof(Puck), "OnCollisionExit")]
        public class Puck_OnCollisionExit_Patch {
            [HarmonyPostfix]
            public static void Postfix(Puck __instance, Collision collision) {
                try {
                    // If this is not the server or game is not started, do not use the patch.
                    if (!ServerFunc.IsDedicatedServer() || Paused || Managers.Game.Phase != GamePhase.Play || !Logic)
                        return;

                    DateTime now = DateTime.UtcNow;
                    if (collision.gameObject.name != "Bottom Collider")
                        _puckDeflectedTimeSinceLastTouch = now;

                    //if (!__instance.IsTouchingStick)
                    //return;

                    Stick stick = SystemFunc.GetStick(collision.gameObject);
                    if (!stick)
                        return;

                    _puckZoneLastTouched = _puckZone;

                    string currentPlayerSteamId = stick.Player.SteamId;
                    if (string.IsNullOrEmpty(currentPlayerSteamId))
                        return;

                    bool playerHasPossession = GetPuckCarrierSteamId(false) == currentPlayerSteamId;

                    if (!_lastTimeOnCollisionStayOrExitWasCalled.TryGetValue(currentPlayerSteamId, out Stopwatch lastTimeCollisionWatch)) {
                        lastTimeCollisionWatch = new Stopwatch();
                        lastTimeCollisionWatch.Start();
                        _lastTimeOnCollisionStayOrExitWasCalled.Add(currentPlayerSteamId, lastTimeCollisionWatch);
                    }

                    lastTimeCollisionWatch.Restart();

                    bool isGoalie = Codebase.PlayerFunc.IsGoalie(stick.Player);

                    if (__instance) {
                        if (_lastPlayerOnPuckSteamId[_lastPlayerOnPuckTeam] == currentPlayerSteamId ||
                            !PuckFunc.PuckIsTipped(currentPlayerSteamId, ServerConfig.MaxTippedMilliseconds, _playersCurrentPuckTouch, _lastTimeOnCollisionStayOrExitWasCalled,
                                __instance.Speed, ServerConfig.PuckSpeedTippingRatio, _lastPuckSpeedOnCollisionEnter, isGoalie, __instance.Rigidbody.transform.position.y,
                                (ServerConfig.Faceoff.PuckIceContactHeight * 2f * _puckScaleYHalf) + ArenaOffsetY)) {
                            _lastPlayerOnPuckTeam = stick.Player.Team;
                            if (!isGoalie && playerHasPossession)
                                ResetGoalAndAssistAttribution(TeamFunc.GetOtherTeam(stick.Player.Team), __instance);

                            _lastPlayerOnPuckSteamId[stick.Player.Team] = currentPlayerSteamId;
                            _playersOnPuckTime.AddOrUpdate(currentPlayerSteamId, (stick.Player.Team, now));

                            _puckLastStateBeforeCall[Rule.Offside] = (__instance.Rigidbody.transform.position, _puckZone);
                        }

                        _puckLastStateBeforeCall[Rule.DelayOfGame] = _puckLastStateBeforeCall[Rule.GoalieInt] = (__instance.Rigidbody.transform.position, _puckZone);
                    }

                    _lastPlayerOnPuckTeamTipIncluded = stick.Player.Team;
                    _lastPlayerOnPuckTipIncludedSteamId[stick.Player.Team] = currentPlayerSteamId;
                    _playersOnPuckTipIncludedTime.AddOrUpdate(currentPlayerSteamId, (stick.Player.Team, now));

                    // Icing logic.
                    bool icingPossible = false;
                    if (((stick.Player.Team == PlayerTeam.Red && PenaltyModule.PenalizedPlayersCountBlueTeam >= PenaltyModule.PenalizedPlayersCountRedTeam) || (stick.Player.Team == PlayerTeam.Blue && PenaltyModule.PenalizedPlayersCountRedTeam >= PenaltyModule.PenalizedPlayersCountBlueTeam)) && ZoneFunc.GetTeamZones(stick.Player.Team, true).Any(x => x == _puckZone))
                        icingPossible = true;

                    if (icingPossible) {
                        Stopwatch icingPossibleWatch = new Stopwatch();
                        icingPossibleWatch.Start();
                        _isIcingPossible[stick.Player.Team] = new IcingObject(icingPossibleWatch, 1f / (__instance.Speed / ServerConfig.Icing.Delta), _dictPlayersPositionsForIcing.Any(x => stick.Player.Team == PlayerTeam.Red ? x.IsBehindBlueTeamHashmarks : x.IsBehindRedTeamHashmarks), _puckZoneLastTouched);
                    }
                    else
                        _isIcingPossible[stick.Player.Team] = new IcingObject();

                    // High stick logic.
                    if (IsHighStickEnabled(stick.Player.Team) && __instance && !isGoalie) {
                        bool isHandPass = false;
                        // If player has jumped, hand pass situation.
                        if (IsHandPassEnabled(stick.Player.Team) && (!ServerConfig.HighStick.HandPassWhileJumpingOnly || stick.Player.PlayerBody.transform.position.y > ServerConfig.Penalty.JumpHeightMinimum + ArenaOffsetY))
                            isHandPass = true;

                        if (!playerHasPossession &&
                        __instance.Rigidbody.transform.position.y > (ServerConfig.HighStick.MaxHeightNoGoal * _puckScaleYHalf) + ArenaOffsetY) {
                            if (!_noHighStickFrames.TryGetValue(currentPlayerSteamId, out int noHighStickFrames)) {
                                noHighStickFrames = int.MaxValue;
                                _noHighStickFrames.Add(currentPlayerSteamId, noHighStickFrames);
                            }

                            if (noHighStickFrames >= Managers.Server.ServerConfig.tickRate / ServerConfig.HighStick.Delta) {
                                _isHighStickActiveTimers.TryGetValue(stick.Player.Team, out Timer highStickTimer);

                                highStickTimer.Change(ServerConfig.HighStick.MaxMilliseconds, Timeout.Infinite);
                                if (!IsHighStick(stick.Player.Team)) {
                                    bool aboveShoulders = __instance.Rigidbody.transform.position.y > (ServerConfig.HighStick.MaxHeight * _puckScaleYHalf) + ArenaOffsetY;
                                    _isHighStickActive[stick.Player.Team] = new HighStickObject(stick.Player.Team, true, aboveShoulders, isHandPass,
                                        stick.Player.SteamId);

                                    _puckLastStateBeforeCall[Rule.HighStick] = (__instance.Rigidbody.transform.position, _puckZone);

                                    if (aboveShoulders)
                                        WarnHighStick(true, stick.Player.Team);
                                }
                            }
                        }
                    }
                }
                catch (Exception ex) {
                    Logging.LogError($"Error in {nameof(Puck_OnCollisionExit_Patch)} Postfix().\n{ex}", ServerConfig);
                }
            }
        }
        #endregion

        #region PlayerBody_OnCollision
        /// <summary>
        /// Class that patches the OnCollisionEnter event from PlayerBody.
        /// </summary>
        [HarmonyPatch(typeof(PlayerBody), "OnCollisionEnter")]
        public class PlayerBody_OnCollisionEnter_Patch {
            [HarmonyPostfix]
            public static void Postfix(Collision collision) {
                // If this is not the server or game is not started, do not use the patch.
                if (!ServerFunc.IsDedicatedServer() || Paused || Managers.Game.Phase != GamePhase.Play || !Logic)
                    return;

                try {
                    if (collision.gameObject.layer != LayerMask.NameToLayer("Player"))
                        return;

                    PlayerBody playerBody = SystemFunc.GetPlayerBody(collision.gameObject);

                    if (!playerBody || !playerBody.Player || !playerBody.Player.IsCharacterSpawned)
                        return;

                    float force = PhysicsUtils.GetCollisionForce(collision);

                    string currentPlayerSteamId = playerBody.Player.SteamId;

                    if (_lastForceOnPlayer != force || string.IsNullOrEmpty(_lastForceOnPlayerPlayerSteamId)) {
                        _lastForceOnPlayer = force;
                        _lastForceOnPlayerPlayerSteamId = currentPlayerSteamId;
                        return;
                    }

                    Player lastPlayerHit = PlayerRegistry.GetPlayerBySteamId(_lastForceOnPlayerPlayerSteamId);

                    if (lastPlayerHit == null || !lastPlayerHit)
                        return;

                    DateTime now = DateTime.UtcNow;

                    // Collision tracking system.
                    _playerCollisions.Add(new PlayerCollision(currentPlayerSteamId, _lastForceOnPlayerPlayerSteamId, playerBody.Player.Team, lastPlayerHit.Team, force, now));

                    Player goalie, hitter;
                    if (Codebase.PlayerFunc.IsGoalie(playerBody.Player)) {
                        _lastForceOnPlayerPlayerSteamId = "";

                        goalie = playerBody.Player;
                        hitter = lastPlayerHit;
                    }
                    else if (Codebase.PlayerFunc.IsGoalie(lastPlayerHit)) {
                        _lastForceOnPlayerPlayerSteamId = "";

                        goalie = lastPlayerHit;
                        hitter = playerBody.Player;
                    }
                    else {
                        // If the player has been hit by the same team, return.
                        if (playerBody.Player.Team == lastPlayerHit.Team)
                            return;

                        _lastForceOnPlayerPlayerSteamId = "";

                        bool hasLastPlayerBeenHit = false, hasOtherPlayerBeenHit = false;

                        string lastPlayerHitSteamId = lastPlayerHit.SteamId;

                        bool hasLastPlayerJumped = lastPlayerHit.PlayerBody.transform.position.y > ServerConfig.Penalty.JumpHeightMinimum + ArenaOffsetY;
                        bool hasCurrentPlayerJumped = playerBody.transform.position.y > ServerConfig.Penalty.JumpHeightMinimum + ArenaOffsetY;

                        // Is diving, regardless of the body height. Used so that a diving player can never be the victim of a hit.
                        bool isLastPlayerDiving = _dives.TryGetValue(lastPlayerHitSteamId, out DateTime lastPlayerHitDateTime) && lastPlayerHitDateTime > now;
                        bool isCurrentPlayerDiving = _dives.TryGetValue(currentPlayerSteamId, out DateTime otherPlayerHitDateTime) && otherPlayerHitDateTime > now;

                        // Dived low (not jumped). Used to call tripping instead of interference.
                        // A diving body tips over and sits higher than a standing one, so a dive has its own height limit.
                        float jumpHeightMinimumForDive = ServerConfig.Penalty.JumpHeightMinimumForDive + ArenaOffsetY;
                        bool hasLastPlayerDived = isLastPlayerDiving && lastPlayerHit.PlayerBody.transform.position.y <= jumpHeightMinimumForDive;
                        bool hasOtherPlayerDived = isCurrentPlayerDiving && playerBody.transform.position.y <= jumpHeightMinimumForDive;

                        bool lastPlayerDidntTouchPuck = !_playersOnPuckTipIncludedTime.TryGetValue(lastPlayerHitSteamId, out var lastTouchTimePlayerHit) || (now - lastTouchTimePlayerHit.LastTouchTime).TotalMilliseconds > ServerConfig.Penalty.InterferenceMillisecondsThreshold;
                        bool currentPlayerDidntTouchPuck = !_playersOnPuckTipIncludedTime.TryGetValue(currentPlayerSteamId, out var lastTouchTimeOtherPlayerHit) || (now - lastTouchTimeOtherPlayerHit.LastTouchTime).TotalMilliseconds > ServerConfig.Penalty.InterferenceMillisecondsThreshold;

                        // Register player was ran into.
                        if (lastPlayerDidntTouchPuck && currentPlayerDidntTouchPuck) {
                            _playersWasLastRanIntoWithoutPuckTime.AddOrUpdate(lastPlayerHitSteamId, (currentPlayerSteamId, now));
                            _playersWasLastRanIntoWithoutPuckTime.AddOrUpdate(currentPlayerSteamId, (lastPlayerHitSteamId, now));
                        }

                        bool lastPlayerWasCharged = playerBody.Speed > ServerConfig.Penalty.ChargingSpeedThreshold && _playersLastSprintTime.TryGetValue(currentPlayerSteamId, out var currentPlayerSprintTime) && currentPlayerSprintTime.WasSprinting(ServerConfig.Penalty.ChargingLastSprintTimeThreshold) && currentPlayerSprintTime.TotalSprintTime > ServerConfig.Penalty.ChargingMinimumTotalSprintTime && hasCurrentPlayerJumped;
                        bool currentPlayerWasCharged = lastPlayerHit.PlayerBody.Speed > ServerConfig.Penalty.ChargingSpeedThreshold && _playersLastSprintTime.TryGetValue(lastPlayerHitSteamId, out var lastPlayerSprintTime) && lastPlayerSprintTime.WasSprinting(ServerConfig.Penalty.ChargingLastSprintTimeThreshold) && lastPlayerSprintTime.TotalSprintTime > ServerConfig.Penalty.ChargingMinimumTotalSprintTime && hasLastPlayerJumped;

                        // Register player was charged.
                        if (lastPlayerWasCharged)
                            _playersWasLastChargedTime.AddOrUpdate(lastPlayerHitSteamId, (currentPlayerSteamId, now));

                        if (currentPlayerWasCharged)
                            _playersWasLastChargedTime.AddOrUpdate(currentPlayerSteamId, (lastPlayerHitSteamId, now));

                        // A player that slipped recently cannot be the victim of a hit.
                        bool lastPlayerSlippedRecently = _playersLastSlipDateTime.TryGetValue(lastPlayerHitSteamId, out DateTime lastPlayerHitSlipTime) && (now - lastPlayerHitSlipTime).TotalMilliseconds <= ServerConfig.Penalty.InterferenceOnSamePlayerMillisecondsThreshold;
                        bool currentPlayerSlippedRecently = _playersLastSlipDateTime.TryGetValue(currentPlayerSteamId, out DateTime otherPlayerHitSlipTime) && (now - otherPlayerHitSlipTime).TotalMilliseconds <= ServerConfig.Penalty.InterferenceOnSamePlayerMillisecondsThreshold;

                        // The hitter is allowed to hit a little sooner after touching the puck than the player hit.
                        bool currentPlayerDidntTouchPuckAsHitter = !_playersOnPuckTipIncludedTime.TryGetValue(currentPlayerSteamId, out var lastTouchTimeCurrentPlayerAsHitter) || (now - lastTouchTimeCurrentPlayerAsHitter.LastTouchTime).TotalMilliseconds > ServerConfig.Penalty.InterferenceMillisecondsThreshold - 600;
                        bool lastPlayerDidntTouchPuckAsHitter = !_playersOnPuckTipIncludedTime.TryGetValue(lastPlayerHitSteamId, out var lastTouchTimeLastPlayerAsHitter) || (now - lastTouchTimeLastPlayerAsHitter.LastTouchTime).TotalMilliseconds > ServerConfig.Penalty.InterferenceMillisecondsThreshold - 600;

                        if (lastPlayerHit.PlayerBody.HasFallen || lastPlayerHit.PlayerBody.HasSlipped || lastPlayerHit.PlayerBody.IsSlipping || lastPlayerHit.PlayerBody.IsSideways || lastPlayerHit.PlayerBody.HasSlipped) {
                            if (!lastPlayerSlippedRecently)
                                hasLastPlayerBeenHit = true;
                        }
                        else if (hasOtherPlayerDived)
                            _playersWasLastDivedIntoTime.AddOrUpdate(lastPlayerHitSteamId, (currentPlayerSteamId, now));
                        else if (hasCurrentPlayerJumped && !hasLastPlayerJumped && !isLastPlayerDiving && !lastPlayerWasCharged && !lastPlayerSlippedRecently && lastPlayerDidntTouchPuck && currentPlayerDidntTouchPuckAsHitter) {
                            // Register that a player standing on the ice was jumped into, so that a fall that comes right after this contact is a late interference.
                            // The late check then makes sure that no other player touched him around that contact.
                            _playersWasLastJumpedIntoWithoutPuckTime.AddOrUpdate(lastPlayerHitSteamId, (currentPlayerSteamId, now));
                        }

                        if (hasLastPlayerBeenHit && isLastPlayerDiving)
                            hasLastPlayerBeenHit = false;

                        if (playerBody.HasFallen || playerBody.HasSlipped || playerBody.IsSlipping || playerBody.IsSideways || playerBody.HasSlipped) {
                            if (!currentPlayerSlippedRecently)
                                hasOtherPlayerBeenHit = true;
                        }
                        else if (hasLastPlayerDived)
                            _playersWasLastDivedIntoTime.AddOrUpdate(currentPlayerSteamId, (lastPlayerHitSteamId, now));
                        else if (hasLastPlayerJumped && !hasCurrentPlayerJumped && !isCurrentPlayerDiving && !currentPlayerWasCharged && !currentPlayerSlippedRecently && currentPlayerDidntTouchPuck && lastPlayerDidntTouchPuckAsHitter) {
                            // Register that a player standing on the ice was jumped into, so that a fall that comes right after this contact is a late interference.
                            // The late check then makes sure that no other player touched him around that contact.
                            _playersWasLastJumpedIntoWithoutPuckTime.AddOrUpdate(currentPlayerSteamId, (lastPlayerHitSteamId, now));
                        }

                        if (hasOtherPlayerBeenHit && isCurrentPlayerDiving)
                            hasOtherPlayerBeenHit = false;

                        if (hasLastPlayerBeenHit) {
                            if (hasOtherPlayerDived)
                                PenaltyModule.GivePenalty(PenaltyType.Tripping, playerBody.Player, lastPlayerHitSteamId);
                            else {
                                if (lastPlayerWasCharged) { // If the player is too fast and was sprinting just recently.
                                    PenaltyModule.GivePenalty(PenaltyType.Charging, playerBody.Player, lastPlayerHitSteamId);
                                }
                                else if (!_playersOnPuckTipIncludedTime.TryGetValue(lastPlayerHitSteamId, out var _lastTouchTimePlayerHit) || (now - _lastTouchTimePlayerHit.LastTouchTime).TotalMilliseconds > ServerConfig.Penalty.InterferenceMillisecondsThreshold) {
                                    if (!_playersOnPuckTipIncludedTime.TryGetValue(currentPlayerSteamId, out var _lastTouchTimeOtherPlayerHit) || (now - _lastTouchTimeOtherPlayerHit.LastTouchTime).TotalMilliseconds > ServerConfig.Penalty.InterferenceMillisecondsThreshold - 600) {
                                        // Register player hit.
                                        _playersWasLastHitWithoutPuckTime.AddOrUpdate(lastPlayerHitSteamId, (currentPlayerSteamId, now));

                                        if (hasCurrentPlayerJumped) { // If the other person jumped.
                                            _playersWasLastJumpedIntoWithoutPuckTime.AddOrUpdate(lastPlayerHitSteamId, (currentPlayerSteamId, now));
                                            PenaltyModule.GivePenalty(PenaltyType.Interference, playerBody.Player, lastPlayerHitSteamId);
                                        }
                                    }
                                }
                            }
                        }

                        if (hasOtherPlayerBeenHit) {
                            if (hasLastPlayerDived)
                                PenaltyModule.GivePenalty(PenaltyType.Tripping, lastPlayerHit, currentPlayerSteamId);
                            else {
                                if (currentPlayerWasCharged) { // If the player is too fast and was sprinting just recently.
                                    PenaltyModule.GivePenalty(PenaltyType.Charging, lastPlayerHit, currentPlayerSteamId);
                                }
                                else if (!_playersOnPuckTipIncludedTime.TryGetValue(currentPlayerSteamId, out var _lastTouchTimeOtherPlayerHit) || (now - _lastTouchTimeOtherPlayerHit.LastTouchTime).TotalMilliseconds > ServerConfig.Penalty.InterferenceMillisecondsThreshold) {
                                    if (!_playersOnPuckTipIncludedTime.TryGetValue(lastPlayerHitSteamId, out var _lastTouchTimePlayerHit) || (now - _lastTouchTimePlayerHit.LastTouchTime).TotalMilliseconds > ServerConfig.Penalty.InterferenceMillisecondsThreshold - 600) {
                                        // Register player hit.
                                        _playersWasLastHitWithoutPuckTime.AddOrUpdate(currentPlayerSteamId, (lastPlayerHitSteamId, now));

                                        if (hasLastPlayerJumped) { // If the other person jumped.
                                            _playersWasLastJumpedIntoWithoutPuckTime.AddOrUpdate(currentPlayerSteamId, (lastPlayerHitSteamId, now));
                                            PenaltyModule.GivePenalty(PenaltyType.Interference, lastPlayerHit, currentPlayerSteamId);
                                        }
                                    }
                                }
                            }
                        }

                        return;
                    }

                    bool goalieIsInHisCrease = IsGoalieInHisCrease(goalie);

                    PlayerTeam goalieOtherTeam = TeamFunc.GetOtherTeam(goalie.Team);

                    string goalieSteamId = goalie.SteamId;
                    string hitterSteamId = hitter.SteamId;

                    bool hasGoalieDived;
                    if (_dives.TryGetValue(goalieSteamId, out DateTime dateTime) && dateTime > now)
                        hasGoalieDived = true;
                    else
                        hasGoalieDived = false;

                    bool hasHitterDived;
                    if (_dives.TryGetValue(hitterSteamId, out DateTime hitterDiveDateTime) && hitterDiveDateTime > now)
                        hasHitterDived = true;
                    else
                        hasHitterDived = false;

                    Logging.LogDebug($"Goalie was in his crease ? : {goalieIsInHisCrease}", ServerConfig); // TODO
                    if (goalieIsInHisCrease) {
                        Logging.LogDebug($"Collision force for goalie collision : {force} (Threshold is {ServerConfig.GInt.CollisionForceThreshold})", ServerConfig); // TODO

                        if (force > ServerConfig.GInt.CollisionForceThreshold)
                            Logging.LogDebug($"Collision threshold for gint was exceeded.", ServerConfig); // TODO
                    }

                    if ((goalie.PlayerBody.HasFallen || goalie.PlayerBody.HasSlipped) && !hasGoalieDived) {
                        if (goalie.Team == hitter.Team)
                            return;

                        if (hasHitterDived)
                            PenaltyModule.GivePenalty(PenaltyType.Tripping, hitter, goalieSteamId);
                        else {
                            if (hitter.PlayerBody.transform.position.y > ServerConfig.Penalty.JumpHeightMinimum + ArenaOffsetY) { // If the other person jumped.
                                _playersWasLastJumpedIntoWithoutPuckTime.AddOrUpdate(goalieSteamId, (hitterSteamId, now));
                                PenaltyModule.GivePenalty(PenaltyType.GoalieInterference, hitter, goalieSteamId);
                            }
                        }
                    }
                    else if (force > ServerConfig.GInt.CollisionForceThreshold && goalieIsInHisCrease) {
                        // TODO : Find player who initiated collision with collision tracker.
                        IEnumerable<PlayerCollision> playerCollisions = new List<PlayerCollision>(_playerCollisions).OrderByDescending(x => x.DateTime);
                        PlayerCollision originalCollision = null;
                        DateTime originalCollisionTime = now;
                        string originalCollisionSteamId = goalieSteamId;
                        foreach (PlayerCollision playerCollision in playerCollisions) {
                            if ((originalCollisionTime - playerCollision.DateTime).TotalMilliseconds > ServerConfig.GInt.CollisionTimeThreshold)
                                break;

                            if (playerCollision.Player1SteamId == originalCollisionSteamId)
                                originalCollisionSteamId = playerCollision.Player2SteamId;
                            else if (playerCollision.Player2SteamId == originalCollisionSteamId)
                                originalCollisionSteamId = playerCollision.Player1SteamId;
                            else
                                continue;

                            if (playerCollision.Force < ServerConfig.GInt.CollisionForceThreshold / 2)
                                break;

                            originalCollision = playerCollision;
                            originalCollisionTime = originalCollision.DateTime;
                        }

                        if (originalCollision == null && goalie.Team == hitter.Team)
                            return;

                        if (originalCollision.Player1Team == goalie.Team && originalCollision.Player2Team == goalie.Team) {
                            Logging.LogDebug($"Original gint collision came from the goalie's team ! No GINT.", ServerConfig); // TODO
                            return;
                        }

                        _ = _goalieIntTimer.TryGetValue(goalieOtherTeam, out Stopwatch watch);

                        // If no goalie interference window is active, this push is the first one of a new window.
                        bool isFirstPush = watch == null || !watch.IsRunning || watch.ElapsedMilliseconds >= ServerConfig.GInt.PushNoGoalMilliseconds;

                        if (watch == null) {
                            watch = new Stopwatch();
                            _goalieIntTimer[goalieOtherTeam] = watch;
                        }

                        watch.Restart();

                        _ = _goalieIntFirstPushTimer.TryGetValue(goalieOtherTeam, out Stopwatch firstPushWatch);

                        if (firstPushWatch == null) {
                            firstPushWatch = new Stopwatch();
                            _goalieIntFirstPushTimer[goalieOtherTeam] = firstPushWatch;
                            isFirstPush = true;
                        }

                        if (isFirstPush)
                            firstPushWatch.Restart();
                    }
                    else if (hasHitterDived) {
                        if (goalie.Team == hitter.Team)
                            return;

                        _playersWasLastDivedIntoTime.AddOrUpdate(goalieSteamId, (hitterSteamId, now));
                    }
                }
                catch (Exception ex) {
                    Logging.LogError($"Error in {nameof(PlayerBody_OnCollisionEnter_Patch)} Postfix().\n{ex}", ServerConfig);
                }
            }
        }
        #endregion

        #region Stick_OnCollision
        [HarmonyPatch(typeof(Stick), "Awake")]
        public static class Stick_Awake_Patch {
            public static void Postfix(Stick __instance) {
                // Attach your listener to the GameObject if it isn't already there
                if (__instance.gameObject.GetComponent<CustomStickCollisionListener>() == null)
                    __instance.gameObject.AddComponent<CustomStickCollisionListener>();
            }
        }

        public class CustomStickCollisionListener : MonoBehaviour {
            private void OnCollisionEnter(Collision collision) {
                // If this is not the server or game is not started, do not use the patch.
                if (!ServerFunc.IsDedicatedServer() || Paused || Managers.Game.Phase != GamePhase.Play || !Logic)
                    return;

                try {
                    Stick stick = SystemFunc.GetStick(gameObject);

                    if (!stick || !stick.Player || !stick.Player.IsCharacterSpawned)
                        return;

                    if (collision.gameObject.layer == LayerMask.NameToLayer("Player")) {
                        PlayerBody victim = SystemFunc.GetPlayerBody(collision.gameObject);

                        if (Codebase.PlayerFunc.IsGoalie(victim.Player))
                            return;

                        HandleStickBodyResult(StickOnBodyDetector.OnEnter(stick, collision));
                        return;
                    }

                    if (collision.gameObject.layer != LayerMask.NameToLayer("Stick"))
                        return;

                    StickOnStickDetector.RegisterContact(stick, collision);

                    // Unity can report a collision without any contact point : there is no way to know what part of the stick was hit.
                    if (collision.contactCount == 0)
                        return;

                    ContactPoint contact = collision.GetContact(0);
                    Collider thisCollider = contact.thisCollider;
                    Collider otherCollider = contact.otherCollider;

                    if (!thisCollider.CompareTag("Stick Blade"))
                        return;

                    if (otherCollider.CompareTag("Stick Blade"))
                        return;

                    if (ServerConfig.Penalty.Slashing) {
                        SlashResult slash = StickOnStickDetector.Evaluate(stick, collision);
                        // A slash is not penalized here : it is confirmed by StickOnStickDetector.ResolvePending (stuck stick check).
                        Logging.LogDebug($"Slash - IsSlash:{slash.IsSlash}{(slash.IsSlash ? " (pending confirmation)" : "")} Reason:{slash.Reason} IsAxe:{slash.IsAxe}", ServerConfig);
                    }
                }
                catch (Exception ex) {
                    Logging.LogError($"Error in {nameof(CustomStickCollisionListener)}.{nameof(OnCollisionEnter)}.\n{ex}", ServerConfig);
                }
            }

            private void OnCollisionStay(Collision collision) {
                try {
                    if (!ServerFunc.IsDedicatedServer() || Paused || Managers.Game.Phase != GamePhase.Play || !Logic)
                        return;

                    int layer = collision.gameObject.layer;
                    bool isStickContact = layer == LayerMask.NameToLayer("Stick");
                    if (!isStickContact && layer != LayerMask.NameToLayer("Player"))
                        return;

                    Stick stick = SystemFunc.GetStick(gameObject);
                    if (!stick || !stick.Player || !stick.Player.IsCharacterSpawned)
                        return;

                    // Stick on stick : keep the contact session alive so a stuck/hooked stick is not seen as a swing.
                    if (isStickContact) {
                        StickOnStickDetector.RegisterContact(stick, collision);
                        return;
                    }

                    PlayerBody victim = SystemFunc.GetPlayerBody(collision.gameObject);

                    if (Codebase.PlayerFunc.IsGoalie(victim.Player))
                        return;

                    HandleStickBodyResult(StickOnBodyDetector.OnStay(stick, collision));
                }
                catch (Exception ex) {
                    Logging.LogError($"Error in {nameof(CustomStickCollisionListener)}.{nameof(OnCollisionStay)}.\n{ex}", ServerConfig);
                }
            }
        }
        #endregion

        /// <summary>
        /// Class that patches the HandleGameStateChanged event from BaseGameMode.
        /// </summary>
        [HarmonyPatch(typeof(BaseGameMode<BaseGameModeConfig>), "HandleGameStateChanged")]
        public class BaseGameMode_HandleGameStateChanged_Patch {
            [HarmonyPrefix]
            public static bool Prefix(GameState oldGameState, GameState newGameState) {
                try {
                    // If this is not the server, do not use the patch.
                    if (!ServerFunc.IsDedicatedServer() || !Logic || oldGameState.Phase == newGameState.Phase)
                        return true;

                    if (Paused) {
                        UnpauseGame(newGameState.Phase);
                        ChangedPhase = false;
                    }
                    else
                        Paused = false;

                    _doFaceoff = false;

                    if (newGameState.Phase == GamePhase.BlueScore || newGameState.Phase == GamePhase.RedScore)
                        _periodTickRemaining = oldGameState.Tick;

                    if (newGameState.Phase == GamePhase.Intermission || newGameState.Phase == GamePhase.BlueScore || newGameState.Phase == GamePhase.RedScore || newGameState.Phase == GamePhase.Replay) {
                        PenaltyModule.PausePenalties();

                        NextFaceoffSpot = FaceoffSpot.Center;
                        _lastStoppageReason = Rule.None;

                        foreach (PlayerTeam key in new List<PlayerTeam>(_lastIcing.Keys))
                            _lastIcing[key] = int.MaxValue;

                        foreach (PlayerTeam key in new List<PlayerTeam>(_icingStaminaDrainPenaltyAmount.Keys))
                            _icingStaminaDrainPenaltyAmount[key] = 0;

                        NetworkCommunication.SendDataToAll(RefSignals.STOP_SIGNAL, RefSignals.ALL, Constants.FROM_SERVER_TO_CLIENT, ServerConfig);

                        if (newGameState.Phase == GamePhase.BlueScore) {
                            if (PenaltyModule.PenalizedPlayersCountRedTeam > PenaltyModule.PenalizedPlayersCountBlueTeam)
                                PenaltyModule.RemoveOnePenalty(PlayerTeam.Red, true);
                        }
                        else if (newGameState.Phase == GamePhase.RedScore) {
                            if (PenaltyModule.PenalizedPlayersCountBlueTeam > PenaltyModule.PenalizedPlayersCountRedTeam)
                                PenaltyModule.RemoveOnePenalty(PlayerTeam.Blue, true);
                        }
                    }
                    else if (newGameState.Phase == GamePhase.FaceOff || newGameState.Phase == GamePhase.Warmup || newGameState.Phase == GamePhase.GameOver || newGameState.Phase == GamePhase.PreGame) {
                        if (newGameState.Phase == GamePhase.GameOver || newGameState.Phase == GamePhase.Warmup)
                            ResetGame();
                        else if (newGameState.Phase == GamePhase.PreGame)
                            ResetGame(true);
                        else
                            PenaltyModule.PausePenalties();

                        // Reset players zone.
                        _playersZone.Clear();

                        // Reset possession times.
                        foreach (Stopwatch watch in _playersLastTimePuckPossession.Values)
                            watch.Stop();
                        _playersLastTimePuckPossession.Clear();

                        // Reset puck collision stay or exit times.
                        foreach (Stopwatch watch in _lastTimeOnCollisionStayOrExitWasCalled.Values)
                            watch.Stop();
                        _lastTimeOnCollisionStayOrExitWasCalled.Clear();

                        // Reset tipped times.
                        foreach (Stopwatch watch in _playersCurrentPuckTouch.Values)
                            watch.Stop();
                        _playersCurrentPuckTouch.Clear();

                        // Reset puck rule states.
                        foreach (Rule key in new List<Rule>(_puckLastStateBeforeCall.Keys))
                            _puckLastStateBeforeCall[key] = (Vector3.zero, ZoneFunc.DEFAULT_ZONE);

                        // Reset dives.
                        _dives.Clear();

                        ResetOffsides();
                        ResetHighSticks();
                        ResetIcings(true);
                        _dictPlayersPositionsForIcing.Clear();
                        ResetInt();

                        StickOnStickDetector.Reset();
                        StickOnBodyDetector.Reset();

                        // Reset collisions tracker.
                        _playerCollisions.Clear();

                        _puckZone = ZoneFunc.GetZone(NextFaceoffSpot);
                        _puckZoneLastTouched = _puckZone;

                        _lastPlayerOnPuckTeam = TeamFunc.DEFAULT_TEAM;
                        _lastPlayerOnPuckTeamTipIncluded = TeamFunc.DEFAULT_TEAM;
                        foreach (PlayerTeam key in new List<PlayerTeam>(_lastPlayerOnPuckSteamId.Keys))
                            _lastPlayerOnPuckSteamId[key] = "";

                        foreach (PlayerTeam key in new List<PlayerTeam>(_lastPlayerOnPuckTipIncludedSteamId.Keys))
                            _lastPlayerOnPuckTipIncludedSteamId[key] = "";

                        _playersOnPuckTipIncludedTime.Clear();
                        _playersOnPuckTime.Clear();

                        _puckDeflectedTimeSinceLastTouch = DateTime.MinValue;

                        NetworkCommunication.SendDataToAll(RefSignals.STOP_SIGNAL, RefSignals.ALL, Constants.FROM_SERVER_TO_CLIENT, ServerConfig);

                        PenaltyModule.StartPenalties();
                    }

                    if (!ChangedPhase)
                        return true;

                    if (newGameState.Phase == GamePhase.Play) {
                        ChangedPhase = false;

                        if (_periodTickRemaining != -1)
                            Managers.Game.Server_SetGameState(GamePhase.Play, _periodTickRemaining); // TODO : Remove GamePhase.Play from func ?

                        IcingStaminaDrain();
                    }
                }
                catch (Exception ex) {
                    Logging.LogError($"Error in {nameof(BaseGameMode_HandleGameStateChanged_Patch)} Prefix().\n{ex}", ServerConfig);
                }

                return true;
            }

            [HarmonyPostfix]
            public static void Postfix(GameState oldGameState, GameState newGameState) {
                try {
                    // If this is not the server, do not use the patch.
                    if (!ServerFunc.IsDedicatedServer() || !Logic || oldGameState.Phase == newGameState.Phase)
                        return;

                    if (newGameState.Phase == GamePhase.FaceOff) {
                        _playersLastSlipDateTime.Clear();
                        _playersLastSprintTime.Clear();
                        _playersWasLastDivedIntoTime.Clear();
                        _playersWasLastHitWithoutPuckTime.Clear();
                        _playersWasLastRanIntoWithoutPuckTime.Clear();
                        _playersWasLastJumpedIntoWithoutPuckTime.Clear();
                        _playersWasLastChargedTime.Clear();

                        if (_periodTickRemaining == -1)
                            _periodTickRemaining = _playDuration;

                        Faceoffs.Add(
                            new FaceoffState(_periodTickRemaining, NextFaceoffSpot, newGameState.BlueScore, newGameState.RedScore, newGameState.Period, newGameState.IsOvertime)
                        );

                        if (!ServerConfig.Faceoff.UseCustomFaceoff) {
                            PenaltyModule.TeleportPlayers();
                            return;
                        }

                        Vector3 dot = Faceoff.GetFaceoffDot(NextFaceoffSpot, _arenaScaleX, _arenaScaleZ, ArenaOffsetX, ArenaOffsetY + ServerConfig.YOffsetForTeleport, ArenaOffsetZ);

                        var claimedPositionsBlue = GetClaimedPositions(PlayerTeam.Blue);
                        var fakedClaimedPositionsBlue = GetFakedClaimedPositions(PlayerTeam.Blue, claimedPositionsBlue);

                        var claimedPositionsRed = GetClaimedPositions(PlayerTeam.Red);
                        var fakedClaimedPositionsRed = GetFakedClaimedPositions(PlayerTeam.Red, claimedPositionsRed);

                        List<Player> players = Codebase.PlayerFunc.GetSpawnedPlayers();
                        foreach (Player player in players) {
                            if (!Codebase.PlayerFunc.IsPlayerPlaying(player) || player.Team == PlayerTeam.Spectator || player.Team == PlayerTeam.None || PenaltyModule.PositionIsPenalized[player.Team][player.PlayerPosition.Name])
                                continue;

                            List<(string Position, bool IsPenalized)> claimedPositions;
                            List<(string Position, bool IsPenalized)> fakedClaimedPositions;
                            if (player.Team == PlayerTeam.Blue) {
                                claimedPositions = claimedPositionsBlue;
                                fakedClaimedPositions = fakedClaimedPositionsBlue;
                            }
                            else {
                                claimedPositions = claimedPositionsRed;
                                fakedClaimedPositions = fakedClaimedPositionsRed;
                            }

                            string newFaceoffPosition = PenaltyModule.GetPlayerPositionForFaceoff(player.PlayerPosition.Name, player.Team, NextFaceoffSpot, claimedPositions, fakedClaimedPositions);
                            PlayerFunc.TeleportOnFaceoff(
                                player, dot, NextFaceoffSpot, _arenaScaleX, _arenaScaleZ,
                                newFaceoffPosition,
                                POSITION_ROTATION_ON_FACEOFF[player.Team][newFaceoffPosition]
                            );
                        }

                        PenaltyModule.TeleportPlayers();
                        return;
                    }
                    else if (newGameState.Phase == GamePhase.Play || newGameState.Phase == GamePhase.BlueScore || newGameState.Phase == GamePhase.RedScore || newGameState.Phase == GamePhase.Intermission) {
                        if (newGameState.Phase == GamePhase.Play) {
                            LastPlayPhaseStartDateTime = DateTime.UtcNow;
                        }

                        _playersLastSlipDateTime.Clear();
                        _playersLastSprintTime.Clear();
                        _playersWasLastDivedIntoTime.Clear();
                        _playersWasLastHitWithoutPuckTime.Clear();
                        _playersWasLastRanIntoWithoutPuckTime.Clear();
                        _playersWasLastJumpedIntoWithoutPuckTime.Clear();
                        _playersWasLastChargedTime.Clear();
                        PenaltyModule.TeleportPlayers();
                    }
                }
                catch (Exception ex) {
                    Logging.LogError($"Error in {nameof(BaseGameMode_HandleGameStateChanged_Patch)} Postfix().\n{ex}", ServerConfig);
                }
            }
        }

        /// <summary>
        /// Class that patches the SpawnPuck event from PuckManager.
        /// </summary>
        [HarmonyPatch(typeof(PuckManager), "SpawnPuck")]
        public class PuckManager_SpawnPuck_Patch {
            [HarmonyPrefix]
            public static bool Prefix(ref Vector3 position, Quaternion rotation, bool isReplay) {
                try {
                    // If this is not the server or this is a replay or game is not started, do not use the patch.
                    if (!ServerFunc.IsDedicatedServer() || isReplay || !ServerConfig.Faceoff.UseCustomFaceoff || !Logic || (Managers.Game.Phase != GamePhase.Play && Managers.Game.Phase != GamePhase.FaceOff))
                        return true;

                    Vector3 dot = Faceoff.GetFaceoffDot(NextFaceoffSpot, _arenaScaleX, _arenaScaleZ, ArenaOffsetX, ArenaOffsetY + ServerConfig.YOffsetForTeleport, ArenaOffsetZ);

                    if (ServerConfig.Faceoff.UseDefaultPuckDropHeight)
                        position = new Vector3(dot.x, position.y + ArenaOffsetY, dot.z);
                    else
                        position = new Vector3(dot.x, ServerConfig.Faceoff.PuckDropHeight + ArenaOffsetY, dot.z);
                }
                catch (Exception ex) {
                    Logging.LogError($"Error in {nameof(PuckManager_SpawnPuck_Patch)} Prefix().\n{ex}", ServerConfig);
                }

                return true;
            }
        }

        /// <summary>
        /// Class that patches the Server_Claim event from PlayerPosition.
        /// </summary>
        [HarmonyPatch(typeof(PlayerPosition), nameof(PlayerPosition.Server_Claim))]
        public class PlayerPosition_Server_Claim_Patch {
            [HarmonyPrefix]
            public static bool Prefix(Player player) {
                try {
                    // If this is not the server, do not use the patch.
                    if (!ServerFunc.IsDedicatedServer())
                        return true;

                    if (PenaltyModule.PenalizedPlayers.TryGetValue(player.SteamId, out LockList<Penalty> penalties) && penalties.Count != 0)
                        return false;
                }
                catch (Exception ex) {
                    Logging.LogError($"Error in {nameof(PlayerPosition_Server_Claim_Patch)} Prefix().\n{ex}", ServerConfig);
                }

                return true;
            }
        }

        /// <summary>
        /// Class that patches the Server_Unclaim event from PlayerPosition.
        /// </summary>
        [HarmonyPatch(typeof(PlayerPosition), nameof(PlayerPosition.Server_Unclaim))]
        public class PlayerPosition_Server_Unclaim_Patch {
            [HarmonyPrefix]
            public static bool Prefix(PlayerPosition __instance) {
                try {
                    // If this is not the server, do not use the patch.
                    if (!ServerFunc.IsDedicatedServer())
                        return true;

                    if (!__instance.ClaimedByPlayer)
                        return true;

                    if (PenaltyModule.PenalizedPlayers.TryGetValue(__instance.ClaimedByPlayer.SteamId, out LockList<Penalty> penalties) && penalties.Count != 0)
                        return false;
                }
                catch (Exception ex) {
                    Logging.LogError($"Error in {nameof(PlayerPosition_Server_Unclaim_Patch)} Prefix().\n{ex}", ServerConfig);
                }

                return true;
            }
        }

        /// <summary>
        /// Class that patches the Server_SetGameState event from Player.
        /// </summary>
        [HarmonyPatch(typeof(Player), nameof(Player.Server_SetGameState))]
        public class Player_Server_SetGameState_Patch {
            [HarmonyPrefix]
            public static bool Prefix(Player __instance, PlayerPhase? phase, PlayerTeam? team, PlayerRole? role, float? delay) {
                try {
                    // If this is not the server, do not use the patch.
                    if (!ServerFunc.IsDedicatedServer() || team == null)
                        return true;

                    string playerSteamId = __instance.SteamId;

                    if (_playersHasBlockedFromChangingTeams.TryGetValue(playerSteamId, out bool hasBeenBlocked) && hasBeenBlocked) {
                        _playersHasBlockedFromChangingTeams[playerSteamId] = false;
                        return false;
                    }

                    if (PenaltyModule.PenalizedPlayers.TryGetValue(playerSteamId, out LockList<Penalty> penalties) && penalties.Count != 0) {
                        _playersHasBlockedFromChangingTeams.AddOrUpdate(playerSteamId, true);
                        return false;
                    }
                }
                catch (Exception ex) {
                    Logging.LogError($"Error in {nameof(Player_Server_SetGameState_Patch)} Prefix().\n{ex}", ServerConfig);
                }

                return true;
            }
        }

        /// <summary>
        /// Class that patches the HandlePreGameTimedOut event from StandardGameMode.
        /// </summary>
        [HarmonyPatch(typeof(StandardGameMode<StandardGameModeConfig>), "HandlePreGameTimedOut")]
        public class StandardGameMode_HandlePreGameTimedOut_Patch {
            [HarmonyPrefix]
            public static bool Prefix(StandardGameMode<StandardGameModeConfig> __instance) {
                try {
                    // If this is not the server, do not use the patch.
                    if (!ServerFunc.IsDedicatedServer())
                        return true;

                    ResetGame(false);

                    FaceoffDuration = __instance.Config.phaseDurationMap[GamePhase.FaceOff];
                    _playDuration = __instance.Config.phaseDurationMap[GamePhase.Play];
                }
                catch (Exception ex) {
                    Logging.LogError($"Error in {nameof(StandardGameMode_HandlePreGameTimedOut_Patch)} Prefix().\n{ex}", ServerConfig);
                }

                return true;
            }
        }

        /// <summary>
        /// Class that patches the Client_SendChatMessage event from ChatManager.
        /// </summary>
        [HarmonyPatch(typeof(ChatManager), "Client_SendChatMessage")]
        public class ChatManager_Client_SendChatMessage_Patch {
            [HarmonyPrefix]
            public static bool Prefix(string content, bool isQuickChat, bool isTeamChat) {
                try {
                    // If this is the server, do not use the patch.
                    if (ServerFunc.IsDedicatedServer())
                        return true;

                    if (content.StartsWith(@"/")) {
                        content = content.ToLowerInvariant();

                        if (content.StartsWith(@"/refscale")) {
                            content = content.Replace(@"/refscale", "").Trim();

                            if (string.IsNullOrEmpty(content))
                                SystemFunc.AddClientChatMessage($"Ref scale is currently at {ClientConfig.TwoDRefsScale.ToString(CultureInfo.InvariantCulture)}");
                            else {
                                if (float.TryParse(content, NumberStyles.Float | NumberStyles.AllowThousands, CultureInfo.InvariantCulture, out float scale)) {
                                    if (scale > 2f)
                                        scale = 2f;
                                    else if (scale < 0)
                                        scale = 0;

                                    ClientConfig.TwoDRefsScale = scale;
                                    ClientConfig.Save();
                                    _refSignalsBlueTeam?.Change2DRefsScale(ClientConfig.TwoDRefsScale);
                                    _refSignalsRedTeam?.Change2DRefsScale(ClientConfig.TwoDRefsScale);
                                    SystemFunc.AddClientChatMessage($"Adjusted 2D refs scale to {scale.ToString(CultureInfo.InvariantCulture)}");
                                }
                            }

                            return false;
                        }
                        else if (content.StartsWith(@"/refvol")) {
                            content = content.Replace(@"/refvol", "").Trim();

                            if (string.IsNullOrEmpty(content))
                                SystemFunc.AddClientChatMessage($"Ref volume is currently at {ClientConfig.RefereeSoundsVolume.ToString(CultureInfo.InvariantCulture)}");
                            else {
                                if (float.TryParse(content, NumberStyles.Float | NumberStyles.AllowThousands, CultureInfo.InvariantCulture, out float refVol)) {
                                    if (refVol > 2f)
                                        refVol = 2f;
                                    else if (refVol < 0)
                                        refVol = 0;

                                    ClientConfig.RefereeSoundsVolume = refVol;
                                    ClientConfig.Save();
                                    SystemFunc.AddClientChatMessage($"Adjusted ref volume to {refVol.ToString(CultureInfo.InvariantCulture)}");
                                }
                            }

                            return false;
                        }
                        else if (content.StartsWith(@"/refsound")) {
                            content = content.Replace(@"/refsounds", "").Replace(@"/refsound", "").Trim();

                            if (string.IsNullOrEmpty(content))
                                SystemFunc.AddClientChatMessage($"Ref sounds is currently {(ClientConfig.RefereeSounds ? "enabled" : "disabled")}.");
                            else {
                                bool refSounds;
                                if (content == "true" || content == "1")
                                    refSounds = true;
                                else if (content == "false" || content == "0")
                                    refSounds = false;
                                else
                                    return true;

                                ClientConfig.RefereeSounds = refSounds;
                                ClientConfig.Save();
                                SystemFunc.AddClientChatMessage($"{(refSounds ? "Enabled" : "Disabled")} ref sounds.");
                            }

                            return false;
                        }
                        else if (content.StartsWith(@"/reflabelfontsize")) {
                            content = content.Replace(@"/reflabelfontsize", "").Trim();

                            if (string.IsNullOrEmpty(content))
                                SystemFunc.AddClientChatMessage($"Ref signal label font size is currently at {ClientConfig.RefSignalLabelFontSize.ToString(CultureInfo.InvariantCulture)}");
                            else {
                                if (int.TryParse(content, out int fontSize)) {
                                    if (fontSize > 300)
                                        fontSize = 300;
                                    else if (fontSize < 0)
                                        fontSize = 0;

                                    ClientConfig.RefSignalLabelFontSize = fontSize;
                                    ClientConfig.Save();

                                    _refSignalsBlueTeam?.ApplyLabelSettings();
                                    _refSignalsRedTeam?.ApplyLabelSettings();

                                    SystemFunc.AddClientChatMessage($"Adjusted ref signal label font size to {fontSize.ToString(CultureInfo.InvariantCulture)}");
                                }
                            }

                            return false;
                        }
                        else if (content.StartsWith(@"/reflabel")) {
                            content = content.Replace(@"/reflabels", "").Replace(@"/reflabel", "").Trim();

                            if (string.IsNullOrEmpty(content))
                                SystemFunc.AddClientChatMessage($"Ref signal label is currently {(ClientConfig.RefSignalLabel ? "enabled" : "disabled")}.");
                            else {
                                bool refSignalLabel;
                                if (content == "true" || content == "1")
                                    refSignalLabel = true;
                                else if (content == "false" || content == "0")
                                    refSignalLabel = false;
                                else
                                    return true;

                                ClientConfig.RefSignalLabel = refSignalLabel;
                                ClientConfig.Save();

                                _refSignalsBlueTeam?.ApplyLabelSettings();
                                _refSignalsRedTeam?.ApplyLabelSettings();

                                SystemFunc.AddClientChatMessage($"{(refSignalLabel ? "Enabled" : "Disabled")} ref signal label.");
                            }

                            return false;
                        }
                        else if (content.StartsWith(@"/refuikey")) {
                            content = content.Replace(@"/refuikey", "").Trim();

                            if (string.IsNullOrEmpty(content))
                                SystemFunc.AddClientChatMessage($"Ref UI key is currently {RefUIController.ToggleKeyName}. (/refuikey {REF_UI_DEFAULT_KEY} to reset)");
                            else if (RefUIController.TryParseKey(content, out UnityEngine.InputSystem.Key refUIKey)) {
                                ClientConfig.RefUIKey = refUIKey.ToString();
                                ClientConfig.Save();

                                RefUIController.OnToggleKeyChanged();

                                SystemFunc.AddClientChatMessage($"Ref UI key is now {RefUIController.ToggleKeyName}.");
                            }
                            else
                                SystemFunc.AddClientChatMessage($"\"{content}\" is not a key that can be used for the ref UI. Examples : F8, K, 5, Numpad0, Backquote. (Escape, Enter, Tab and Alt can't be used)");

                            return false;
                        }
                        else if (content.StartsWith(@"/refui")) {
                            content = content.Replace(@"/refui", "").Trim();

                            if (string.IsNullOrEmpty(content))
                                SystemFunc.AddClientChatMessage($"Ref UI is currently {(ClientConfig.RefUI ? "enabled" : "disabled")}. ({RefUIController.ToggleKeyName} to open while spectating)");
                            else {
                                bool refUI;
                                if (content == "true" || content == "1")
                                    refUI = true;
                                else if (content == "false" || content == "0")
                                    refUI = false;
                                else
                                    return true;

                                ClientConfig.RefUI = refUI;
                                ClientConfig.Save();

                                if (!refUI)
                                    RefUIController.Hide();

                                SystemFunc.AddClientChatMessage($"{(refUI ? "Enabled" : "Disabled")} ref UI.");
                            }

                            return false;
                        }
                        else if (content.StartsWith(@"/penlabelfontsize")) {
                            content = content.Replace(@"/penlabelfontsize", "").Trim();

                            if (string.IsNullOrEmpty(content))
                                SystemFunc.AddClientChatMessage($"Penalty timers label UI font size is currently at {ClientConfig.PenaltyLabelUIFontSize.ToString(CultureInfo.InvariantCulture)}");
                            else {
                                if (int.TryParse(content, out int fontSize)) {
                                    if (fontSize > 300)
                                        fontSize = 300;
                                    else if (fontSize < 0)
                                        fontSize = 0;

                                    ClientConfig.PenaltyLabelUIFontSize = fontSize;
                                    ClientConfig.Save();

                                    PenLabelUI.ChangeLabelsFontSize(fontSize);

                                    SystemFunc.AddClientChatMessage($"Adjusted penalty timers label UI font size to {fontSize.ToString(CultureInfo.InvariantCulture)}");
                                }
                            }

                            return false;
                        }
                        /*else if (content.StartsWith(@"/board")) {
                            content = content.Replace(@"/board", "").Trim();
                            _boardWindowsDefaultHeight = float.Parse(content, CultureInfo.InvariantCulture);
                            _barriersLowered = false;
                            LowerBarriers(_boardWindowsDefaultHeight, _arenaScaleY, ArenaOffsetY);
                            return false;
                        }*/
                        else if (content.StartsWith(@"/offblue")) {
                            NetworkCommunication.SendData(RefSignals.OFFSIDE_LINESMAN, ((int)PlayerTeam.Blue).ToString(), NetworkManager.ServerClientId, Constants.FROM_CLIENT_TO_SERVER, ClientConfig);
                            return false;
                        }
                        else if (content.StartsWith(@"/offred")) {
                            NetworkCommunication.SendData(RefSignals.OFFSIDE_LINESMAN, ((int)PlayerTeam.Red).ToString(), NetworkManager.ServerClientId, Constants.FROM_CLIENT_TO_SERVER, ClientConfig);
                            return false;
                        }
                        else if (content.StartsWith(@"/intoffblue")) {
                            NetworkCommunication.SendData(Codebase.Constants.REF_INTENTIONALOFFSIDE_DATANAME, ((int)PlayerTeam.Blue).ToString(), NetworkManager.ServerClientId, Constants.FROM_CLIENT_TO_SERVER, ClientConfig);
                            return false;
                        }
                        else if (content.StartsWith(@"/intoffred")) {
                            NetworkCommunication.SendData(Codebase.Constants.REF_INTENTIONALOFFSIDE_DATANAME, ((int)PlayerTeam.Red).ToString(), NetworkManager.ServerClientId, Constants.FROM_CLIENT_TO_SERVER, ClientConfig);
                            return false;
                        }
                        else if (content.StartsWith(@"/icblue")) {
                            NetworkCommunication.SendData(RefSignals.ICING_LINESMAN, ((int)PlayerTeam.Blue).ToString(), NetworkManager.ServerClientId, Constants.FROM_CLIENT_TO_SERVER, ClientConfig);
                            return false;
                        }
                        else if (content.StartsWith(@"/icred")) {
                            NetworkCommunication.SendData(RefSignals.ICING_LINESMAN, ((int)PlayerTeam.Red).ToString(), NetworkManager.ServerClientId, Constants.FROM_CLIENT_TO_SERVER, ClientConfig);
                            return false;
                        }
                        else if (content.StartsWith(@"/hsblue")) {
                            NetworkCommunication.SendData(RefSignals.HIGHSTICK_LINESMAN, ((int)PlayerTeam.Blue).ToString(), NetworkManager.ServerClientId, Constants.FROM_CLIENT_TO_SERVER, ClientConfig);
                            return false;
                        }
                        else if (content.StartsWith(@"/hsred")) {
                            NetworkCommunication.SendData(RefSignals.HIGHSTICK_LINESMAN, ((int)PlayerTeam.Red).ToString(), NetworkManager.ServerClientId, Constants.FROM_CLIENT_TO_SERVER, ClientConfig);
                            return false;
                        }
                        else if (content.StartsWith(@"/gintblue")) {
                            NetworkCommunication.SendData("gs" + RefSignals.INTERFERENCE_REF, ((int)PlayerTeam.Blue).ToString(), NetworkManager.ServerClientId, Constants.FROM_CLIENT_TO_SERVER, ClientConfig);
                            return false;
                        }
                        else if (content.StartsWith(@"/gintred")) {
                            NetworkCommunication.SendData("gs" + RefSignals.INTERFERENCE_REF, ((int)PlayerTeam.Red).ToString(), NetworkManager.ServerClientId, Constants.FROM_CLIENT_TO_SERVER, ClientConfig);
                            return false;
                        }
                        else if (content.StartsWith(@"/rule")) {
                            content = content.Replace(@"/rule", "").Replace("true", "1").Replace("false", "0").Trim();
                            if (string.IsNullOrEmpty(content))
                                return true;
                            NetworkCommunication.SendData("rule", content, NetworkManager.ServerClientId, Constants.FROM_CLIENT_TO_SERVER, ClientConfig);
                            return false;
                        }
                        else if (content.StartsWith(@"/refmode")) {
                            content = content.Replace(@"/refmode", "").Replace("true", "1").Replace("false", "0").Trim();
                            if (string.IsNullOrEmpty(content))
                                return true;
                            NetworkCommunication.SendData(Codebase.Constants.REFMODE_DATANAME, content, NetworkManager.ServerClientId, Constants.FROM_CLIENT_TO_SERVER, ClientConfig);
                            return false;
                        }
                        else if (content.StartsWith(@"/togglehighstick")) {
                            content = content.Replace(@"/togglehighstick", "").ToLower().Replace("blue", "b").Replace("red", "r").Trim();
                            if (string.IsNullOrEmpty(content))
                                return true;
                            NetworkCommunication.SendData(TOGGLE_HIGHSTICK_DATANAME, content, NetworkManager.ServerClientId, Constants.FROM_CLIENT_TO_SERVER, ClientConfig);
                            return false;
                        }
                        else if (content.StartsWith(@"/toggleoffside")) {
                            content = content.Replace(@"/toggleoffside", "").ToLower().Replace("blue", "b").Replace("red", "r").Trim();
                            if (string.IsNullOrEmpty(content))
                                return true;
                            NetworkCommunication.SendData(TOGGLE_OFFSIDE_DATANAME, content, NetworkManager.ServerClientId, Constants.FROM_CLIENT_TO_SERVER, ClientConfig);
                            return false;
                        }
                        else if (content.StartsWith(@"/toggleicing")) {
                            content = content.Replace(@"/toggleicing", "").ToLower().Replace("blue", "b").Replace("red", "r").Trim();
                            if (string.IsNullOrEmpty(content))
                                return true;
                            NetworkCommunication.SendData(TOGGLE_ICING_DATANAME, content, NetworkManager.ServerClientId, Constants.FROM_CLIENT_TO_SERVER, ClientConfig);
                            return false;
                        }
                        else if (content.StartsWith(@"/toggledeferredicing")) {
                            NetworkCommunication.SendData(TOGGLE_DEFERRED_ICING_DATANAME, "1", NetworkManager.ServerClientId, Constants.FROM_CLIENT_TO_SERVER, ClientConfig);
                            return false;
                        }
                        else if (content.StartsWith(@"/togglegint")) {
                            content = content.Replace(@"/togglegint", "").ToLower().Replace("blue", "b").Replace("red", "r").Trim();
                            if (string.IsNullOrEmpty(content))
                                return true;
                            NetworkCommunication.SendData(TOGGLE_GINTERFERENCE_DATANAME, content, NetworkManager.ServerClientId, Constants.FROM_CLIENT_TO_SERVER, ClientConfig);
                            return false;
                        }
                        else if (content.StartsWith(@"/addrefsteamid")) {
                            content = content.Replace(@"/addrefsteamid", "").Trim();
                            if (string.IsNullOrEmpty(content))
                                return true;
                            NetworkCommunication.SendData("addrefsteamid", content, NetworkManager.ServerClientId, Constants.FROM_CLIENT_TO_SERVER, ClientConfig);
                            return false;
                        }
                        else if (content.StartsWith(@"/removerefsteamid")) {
                            content = content.Replace(@"/removerefsteamid", "").Trim();
                            if (string.IsNullOrEmpty(content))
                                return true;
                            NetworkCommunication.SendData("removerefsteamid", content, NetworkManager.ServerClientId, Constants.FROM_CLIENT_TO_SERVER, ClientConfig);
                            return false;
                        }
                        else if (content.StartsWith(@"/addpermrefsteamid")) {
                            content = content.Replace(@"/addpermrefsteamid", "").Trim();
                            if (string.IsNullOrEmpty(content))
                                return true;
                            NetworkCommunication.SendData("addpermrefsteamid", content, NetworkManager.ServerClientId, Constants.FROM_CLIENT_TO_SERVER, ClientConfig);
                            return false;
                        }
                        else if (content.StartsWith(@"/pen")) {
                            content = content.Replace(@"/pen", "").Trim();
                            if (string.IsNullOrEmpty(content))
                                return true;
                            NetworkCommunication.SendData(Codebase.Constants.GIVE_PENALTY_DATANAME, content, NetworkManager.ServerClientId, Constants.FROM_CLIENT_TO_SERVER, ClientConfig);
                            return false;
                        }
                        else if (content.StartsWith(@"/removeallpen")) {
                            NetworkCommunication.SendData(Codebase.Constants.REMOVED_ALL_PENALTIES_REFMODE_DATANAME, "1", NetworkManager.ServerClientId, Constants.FROM_CLIENT_TO_SERVER, ClientConfig);
                            return false;
                        }
                        else if (content.StartsWith(@"/removepen")) {
                            content = content.Replace(@"/removepen", "").Trim().ToLower();
                            if (string.IsNullOrEmpty(content))
                                return true;

                            if (content == "b" || content == "blue")
                                content = "b";
                            else if (content == "r" || content == "red")
                                content = "r";
                            else
                                return true;

                            NetworkCommunication.SendData(Codebase.Constants.REMOVE_PENALTY_DATANAME, content, NetworkManager.ServerClientId, Constants.FROM_CLIENT_TO_SERVER, ClientConfig);
                            return false;
                        }
                        else if (content.StartsWith(@"/refpause")) {
                            NetworkCommunication.SendData(Codebase.Constants.REF_PAUSE_DATANAME, "1", NetworkManager.ServerClientId, Constants.FROM_CLIENT_TO_SERVER, ClientConfig);
                            return false;
                        }
                        else if (content.StartsWith(@"/refunpause")) {
                            NetworkCommunication.SendData(Codebase.Constants.REF_UNPAUSE_DATANAME, "1", NetworkManager.ServerClientId, Constants.FROM_CLIENT_TO_SERVER, ClientConfig);
                            return false;
                        }
                        else if (content.StartsWith(@"/refnextfaceoffspot")) {
                            content = content.Replace(@"/refnextfaceoffspot", "").Trim().ToLower();
                            if (string.IsNullOrEmpty(content))
                                return true;

                            NetworkCommunication.SendData(Codebase.Constants.REF_NEXTFACEOFFSPOT_DATANAME, content, NetworkManager.ServerClientId, Constants.FROM_CLIENT_TO_SERVER, ClientConfig);
                            return false;
                        }
                        else if (content.StartsWith(@"/refreverttolastfaceoff")) {
                            content = content.Replace(@"/refreverttolastfaceoff", "").Trim().ToLower();
                            if (string.IsNullOrEmpty(content))
                                content = "1";

                            NetworkCommunication.SendData(Codebase.Constants.REF_REVERTTOLASTFACEOFF_DATANAME, content, NetworkManager.ServerClientId, Constants.FROM_CLIENT_TO_SERVER, ClientConfig);
                            return false;
                        }
                        else if (content.StartsWith(@"/refcallpending")) {
                            content = content.Replace(@"/refcallpending", "").Trim().ToLower();
                            if (string.IsNullOrEmpty(content))
                                return true;

                            content = content.Trim();
                            if (content.Split(' ').Length != 3)
                                return true;

                            NetworkCommunication.SendData(Codebase.Constants.REF_CALLPENDING_DATANAME, content, NetworkManager.ServerClientId, Constants.FROM_CLIENT_TO_SERVER, ClientConfig);
                            return false;
                        }
                        else if (content.StartsWith(@"/voteref")) {
                            NetworkCommunication.SendData(Codebase.Constants.REF_VOTE_DATANAME, "1", NetworkManager.ServerClientId, Constants.FROM_CLIENT_TO_SERVER, ClientConfig);
                            return false;
                        }
                        else if (content.StartsWith(@"/voteremoveref")) {
                            content = content.Replace(@"/voteremoveref", "").Trim().ToLower();
                            if (string.IsNullOrEmpty(content))
                                content = "-100";

                            NetworkCommunication.SendData(Codebase.Constants.REF_VOTEREMOVE_DATANAME, content, NetworkManager.ServerClientId, Constants.FROM_CLIENT_TO_SERVER, ClientConfig);
                            return false;
                        }
                        else if (content.StartsWith(@"/refdisallowgoal")) {
                            content = content.Replace(@"/refdisallowgoal", "").Trim().ToLower();
                            if (string.IsNullOrEmpty(content))
                                return true;

                            if (content == "b" || content == "blue")
                                content = "b";
                            else if (content == "r" || content == "red")
                                content = "r";
                            else
                                return true;

                            NetworkCommunication.SendData(Codebase.Constants.REF_DISALLOWGOAL_DATANAME, content, NetworkManager.ServerClientId, Constants.FROM_CLIENT_TO_SERVER, ClientConfig);
                            return false;
                        }
                        else if (content.StartsWith(@"/reffaceoffviolation")) {
                            content = content.Replace(@"/reffaceoffviolation", "").Trim().ToLower();
                            if (string.IsNullOrEmpty(content))
                                return true;

                            if (content == "b" || content == "blue")
                                content = "b";
                            else if (content == "r" || content == "red")
                                content = "r";
                            else
                                return true;

                            NetworkCommunication.SendData(Codebase.Constants.REF_FACEOFFVIOLATION_DATANAME, content, NetworkManager.ServerClientId, Constants.FROM_CLIENT_TO_SERVER, ClientConfig);
                            return false;
                        }
                    }
                }
                catch (Exception ex) {
                    Logging.LogError($"Error in {nameof(ChatManager_Client_SendChatMessage_Patch)} Prefix().\n{ex}", ServerConfig);
                }

                return true;
            }

            [HarmonyPostfix]
            public static void Postfix(string content, bool isQuickChat, bool isTeamChat) {
                try {
                    // If this is the server, do not use the patch.
                    if (ServerFunc.IsDedicatedServer())
                        return;

                    if (content.StartsWith(@"/")) {
                        content = content.ToLowerInvariant();

                        if (content == @"/help")
                            SystemFunc.AddClientChatMessage("Ruleset commands:\n<b>/penlabelfontsize</b> - Change font size of the penalty timers. (0-300)\n<b>/refsounds</b> - Enable or disable the sounds of refs (true-false)\n<b>/refvol</b> - Change the volume of refs (0.0-2.0)\n<b>/refscale</b> - Change the scale of the 2D refs images (0.0-2.0)\n<b>/reflabel</b> - Enable or disable the label under the 2D refs (true-false)\n<b>/reflabelfontsize</b> - Change font size of the label under the 2D refs. (0-300)\n<b>/refui</b> - Enable or disable the ref UI (true-false)\n<b>/refuikey</b> - Change the key that opens the ref UI (F8, K, 5, Numpad0, etc.)\n<b>/voteref</b> - Vote to become ref\n<b>/voteremoveref</b> - Vote to remove a ref (Number, Name, SteamId or nothing if you are ref and want to remove yourself)\n<b>REF UI</b> - " + RefUIController.ToggleKeyName + " to open while spectating, Alt to switch the mouse between the UI and the game\n");
                    }
                }
                catch (Exception ex) {
                    Logging.LogError($"Error in {nameof(ChatManager_Client_SendChatMessage_Patch)} Postfix().\n{ex}", ServerConfig);
                }
            }
        }

        /// <summary>
        /// Class that patches the Update event from PhysicsManager to fix pucks and players looping out of bounds.
        /// </summary>
        [HarmonyPatch(typeof(PhysicsManager), "Update")]
        public class PhysicsManager_Update_PuckLoop_Patch {
            [HarmonyPostfix]
            public static void Postfix() {
                try {
                    // If this is not the server or game is not started, do not use the patch.
                    if (!ServerFunc.IsDedicatedServer() || Managers.Game == null || !ServerConfig.FixOutOfBoundsLooping)
                        return;

                    List<Puck> pucks = new List<Puck>(PuckRegistry.GetPucks());

                    foreach (Puck puck in pucks) {
                        if (puck == null || !puck || !puck.IsSpawned)
                            continue;

                        if (puck.Rigidbody.transform.position.y < -Y_NETWORK_BOUND) {
                            puck.Rigidbody.transform.position = new Vector3(ArenaOffsetX, ServerConfig.Faceoff.PuckDropHeight + ArenaOffsetY, ArenaOffsetZ);

                            puck.Rigidbody.linearVelocity = Vector3.zero;
                            puck.Rigidbody.angularVelocity = Vector3.zero;
                        }
                    }

                    List<Player> players = Codebase.PlayerFunc.GetSpawnedPlayers();

                    foreach (Player player in players) {
                        if (!Codebase.PlayerFunc.IsPlayerPlaying(player))
                            continue;

                        if (player.PlayerBody.transform.position.y < -Y_NETWORK_BOUND)
                            player.PlayerBody.Server_Teleport(new Vector3(ArenaOffsetX, ArenaOffsetY + ServerConfig.YOffsetForTeleport, ArenaOffsetZ), player.PlayerBody.transform.rotation);
                    }
                }
                catch (Exception ex) {
                    Logging.LogError($"Error in {nameof(PhysicsManager_Update_PuckLoop_Patch)} Postfix().\n{ex}", ServerConfig);
                }
            }
        }

        /// <summary>
        /// Class that patches the Update event from PhysicsManager.
        /// </summary>
        [HarmonyPatch(typeof(PhysicsManager), "Update")]
        public class PhysicsManager_Update_Patch {
            [HarmonyPostfix]
            public static void Postfix() {
                // If this is not the server or game is not started, do not use the patch.
                if (!ServerFunc.IsDedicatedServer() || Managers.Game == null)
                    return;

                try {
                    if (SystemChatMessages.Count != 0) {
                        List<string> systemChatMessages = new List<string>(SystemChatMessages);
                        SystemChatMessages.Clear();

                        foreach (string message in systemChatMessages)
                            Managers.Chat.Server_BroadcastChatMessage(message);
                    }

                    if (DataToSendToAll.Count != 0) {
                        List<List<string>> dataToSendToAll = new List<List<string>>(DataToSendToAll);
                        DataToSendToAll.Clear();

                        foreach (List<string> data in dataToSendToAll)
                            NetworkCommunication.SendDataToAll(data[0], data[1], data[2], ServerConfig);
                    }

                    if (PlayersToTeleport.Count != 0) {
                        List<PlayerWithCoordinate> playersToTeleport = new List<PlayerWithCoordinate>(PlayersToTeleport);
                        PlayersToTeleport.Clear();

                        foreach (PlayerWithCoordinate playerToTeleport in playersToTeleport) {
                            if (Codebase.PlayerFunc.IsPlayerPlaying(playerToTeleport.Player))
                                playerToTeleport.Player.PlayerBody?.Server_Teleport(playerToTeleport.Position, playerToTeleport.Rotation);
                        }
                    }

                    if (PenaltyTimersElapsed.Count != 0) {
                        List<Penalty> penaltyTimersElapsed = PenaltyTimersElapsed.Drain();

                        foreach (Penalty penaltyToRemove in penaltyTimersElapsed)
                            Penalty.PenaltyTimer_Action(penaltyToRemove);
                    }
                }
                catch (Exception ex) {
                    Logging.LogError($"Error in {nameof(PhysicsManager_Update_Patch)} Postfix() 0.\n{ex}", ServerConfig);
                }

                if (!Logic)
                    return;

                StickOnStickDetector.RecordAll();

                try {
                    foreach (SlashResult slash in StickOnStickDetector.ResolvePending()) {
                        if (ServerConfig.Penalty.Slashing && !Paused && Managers.Game.Phase == GamePhase.Play)
                            PenaltyModule.GivePenalty(PenaltyType.Slashing, slash.Attacker, slash.Victim.SteamId);
                    }
                }
                catch (Exception ex) {
                    Logging.LogError($"Error in {nameof(PhysicsManager_Update_Patch)} Postfix() slash confirmation.\n{ex}", ServerConfig);
                }

                Puck puck = null;
                IReadOnlyList<Player> players = null;
                Codebase.Zone oldZone = ZoneFunc.DEFAULT_ZONE;
                Dictionary<PlayerTeam, bool?> icingHasToBeWarned = new Dictionary<PlayerTeam, bool?> {
                    {PlayerTeam.Blue, null},
                    {PlayerTeam.Red, null},
                };

                try {
                    // If game was paused by the mod, don't do anything if faceoff hasn't being set yet.
                    if (Paused && !_doFaceoff)
                        return;

                    // Unpause game and set faceoff.
                    if (_doFaceoff)
                        PostDoFaceoff();

                    if (Managers.Game.Phase != GamePhase.Play)
                        return;

                    // Check if high stick has been called by an event that cannot call it off by itself.
                    foreach (PlayerTeam callHighStickTeam in new List<PlayerTeam>(_callHighStickNextFrame.Keys)) {
                        if (!_callHighStickNextFrame[callHighStickTeam])
                            continue;

                        CallHighStick(callHighStickTeam);
                        break;
                    }

                    players = PlayerRegistry.GetPlayers();
                    puck = PuckRegistry.GetPuck();

                    if (players.Count == 0 || puck == null || !puck || Paused)
                        return;
                }
                catch (Exception ex) {
                    Logging.LogError($"Error in {nameof(PhysicsManager_Update_Patch)} Postfix() 1.\n{ex}", ServerConfig);
                }

                try {
                    oldZone = _puckZone;
                    _puckZone = ZoneFunc.GetZone(puck.Rigidbody.transform.position, oldZone, PuckRadius);
                    _puckLastStateBeforeCall[Rule.None] = (puck.Rigidbody.transform.position, _puckZone);
                }
                catch (Exception ex) {
                    Logging.LogError($"Error in {nameof(PhysicsManager_Update_Patch)} Postfix() 2.\n{ex}", ServerConfig);
                }

                // Delay of game penalty logic or offside.
                try {
                    if (ServerConfig.LowerBarriers && PenaltyModule.PuckIsOutsideOfBounds(puck)) {
                        if (!ServerConfig.Penalty.DelayOfGame)
                            CallDelayOfGameStoppage(_lastPlayerOnPuckTeam);
                        else {
                            string lastPlayerOnPuckSteamId = _lastPlayerOnPuckSteamId[_lastPlayerOnPuckTeam];
                            bool playerTouched = _playersOnPuckTime.TryGetValue(lastPlayerOnPuckSteamId, out var lastTouchTime);
                            if (!playerTouched)
                                lastTouchTime = (_lastPlayerOnPuckTeam, DateTime.MinValue);

                            PlayerTeam lastPlayerOnPuckOtherTeam = TeamFunc.GetOtherTeam(_lastPlayerOnPuckTeam);
                            string lastPlayerOnPuckOtherTeamSteamId = _lastPlayerOnPuckSteamId[lastPlayerOnPuckOtherTeam];
                            bool playerTouchedOtherTeam = _playersOnPuckTime.TryGetValue(lastPlayerOnPuckOtherTeamSteamId, out var lastTouchOtherTeamTime);
                            if (!playerTouchedOtherTeam)
                                lastTouchOtherTeamTime = (lastPlayerOnPuckOtherTeam, DateTime.MinValue);

                            bool playerWasLastInPossession = GetPuckCarrierSteamId(false) == lastPlayerOnPuckSteamId;

                            Logging.LogDebug("playerTouched : " + playerTouched, ServerConfig, true); // TODO
                            Logging.LogDebug("playerTouchedOtherTeam : " + playerTouchedOtherTeam, ServerConfig, true); // TODO

                            Logging.LogDebug("playerWasLastInPossession : " + playerWasLastInPossession, ServerConfig, true); // TODO

                            Logging.LogDebug("_puckDeflectedTimeSinceLastTouch : " + _puckDeflectedTimeSinceLastTouch.ToString("HH:mm:ss.fffffff"), ServerConfig, true); // TODO

                            if (playerTouched)
                                Logging.LogDebug("lastTouchTime.LastTouchTime : " + lastTouchTime.LastTouchTime.ToString("HH:mm:ss.fffffff"), ServerConfig, true); // TODO
                            if (playerTouchedOtherTeam)
                                Logging.LogDebug("lastTouchOtherTeamTime.LastTouchTime : " + lastTouchOtherTeamTime.LastTouchTime.ToString("HH:mm:ss.fffffff"), ServerConfig, true); // TODO

                            Logging.LogDebug($"_puckDeflectedTimeSinceLastTouch > lastTouchTime.LastTouchTime : " + (_puckDeflectedTimeSinceLastTouch > lastTouchTime.LastTouchTime), ServerConfig, true); // TODO

                            bool otherTeamTouchedTooClose = false;
                            if (playerTouchedOtherTeam && (lastTouchTime.LastTouchTime - lastTouchOtherTeamTime.LastTouchTime).TotalMilliseconds < ServerConfig.Penalty.DelayOfGameMillisecondsThreshold)
                                otherTeamTouchedTooClose = true;

                            Logging.LogDebug($"(lastTouchTime.LastTouchTime - lastTouchOtherTeamTime.LastTouchTime).TotalMilliseconds : {(lastTouchTime.LastTouchTime - lastTouchOtherTeamTime.LastTouchTime).TotalMilliseconds}", ServerConfig, true); // TODO
                            Logging.LogDebug($"ServerConfig.Penalty.DelayOfGameMillisecondsThreshold : {ServerConfig.Penalty.DelayOfGameMillisecondsThreshold}", ServerConfig, true); // TODO
                            Logging.LogDebug("otherTeamTouchedTooClose : " + otherTeamTouchedTooClose, ServerConfig, true); // TODO
                            Logging.LogDebug("ServerConfig.Penalty.DelayOfGameFaceoffProtectionMilliseconds > (DateTime.UtcNow - Faceoffs.Last().DateTime).TotalMilliseconds - ((FaceoffDuration + 1) * 1000) : " + (ServerConfig.Penalty.DelayOfGameFaceoffProtectionMilliseconds > GetMillisecondsSinceLastFaceoff() - ((FaceoffDuration + 1) * 1000)), ServerConfig, true); // TODO
                            Logging.LogDebug("ServerConfig.Penalty.DelayOfGameFaceoffProtectionMilliseconds : " + ServerConfig.Penalty.DelayOfGameFaceoffProtectionMilliseconds, ServerConfig, true); // TODO
                            Logging.LogDebug("(DateTime.UtcNow - Faceoffs.Last().DateTime).TotalMilliseconds : " + GetMillisecondsSinceLastFaceoff(), ServerConfig, true); // TODO
                            //Logging.LogDebug("(FaceoffDuration + 1) * 1000 : " + ((FaceoffDuration + 1) * 1000), ServerConfig, true);

                            playerTouched = (playerTouched || playerWasLastInPossession);
                            if (!playerTouched ||
                                otherTeamTouchedTooClose ||
                                (playerTouched && _puckDeflectedTimeSinceLastTouch > lastTouchTime.LastTouchTime) ||
                                (_lastPlayerOnPuckTeam == PlayerTeam.Blue && _puckLastStateBeforeCall[Rule.DelayOfGame].Zone != Codebase.Zone.BlueTeam_BehindGoalLine && _puckLastStateBeforeCall[Rule.DelayOfGame].Zone != Codebase.Zone.BlueTeam_Zone) || (_lastPlayerOnPuckTeam == PlayerTeam.Red && _puckLastStateBeforeCall[Rule.DelayOfGame].Zone != Codebase.Zone.RedTeam_BehindGoalLine && _puckLastStateBeforeCall[Rule.DelayOfGame].Zone != Codebase.Zone.RedTeam_Zone)) {
                                CallDelayOfGameStoppage(_lastPlayerOnPuckTeam);
                            }
                            else if (ServerConfig.Penalty.DelayOfGameFaceoffProtectionMilliseconds > GetMillisecondsSinceLastFaceoff() - ((FaceoffDuration + 1) * 1000)) {
                                CallDelayOfGameStoppage(_lastPlayerOnPuckTeam, true);
                            }
                            else {
                                Player penalizedDelayOfGamePlayer = PlayerRegistry.GetPlayerBySteamId(lastPlayerOnPuckSteamId);
                                if (Codebase.PlayerFunc.IsPlayerPlaying(penalizedDelayOfGamePlayer))
                                    PenaltyModule.GivePenalty(PenaltyType.DelayOfGame, penalizedDelayOfGamePlayer);
                                CallPenalty(_lastPlayerOnPuckTeam);
                            }
                        }
                    }
                }
                catch (Exception ex) {
                    Logging.LogError($"Error in {nameof(PhysicsManager_Update_Patch)} Postfix() 3.\n{ex}", ServerConfig);
                }

                Dictionary<PlayerTeam, OffsideObject> isTeamOffside = new Dictionary<PlayerTeam, OffsideObject> {
                    { PlayerTeam.Blue, new OffsideObject(PlayerTeam.Blue) },
                    { PlayerTeam.Red, new OffsideObject(PlayerTeam.Red) },
                };

                try {
                    string playerWithPossessionSteamId = GetPuckCarrierSteamId();
                    PlayerTeam playerTeamWithPossession = PlayerTeam.None;

                    if (!string.IsNullOrEmpty(playerWithPossessionSteamId)) {
                        if (!_playersLastTimePuckPossession.TryGetValue(playerWithPossessionSteamId, out Stopwatch watch)) {
                            watch = new Stopwatch();
                            _playersLastTimePuckPossession.Add(playerWithPossessionSteamId, watch);
                        }

                        watch.Restart();

                        Player playerWithPossession = PlayerRegistry.GetPlayerBySteamId(playerWithPossessionSteamId);

                        if (Codebase.PlayerFunc.IsPlayerPlaying(playerWithPossession))
                            playerTeamWithPossession = playerWithPossession.Team;
                    }

                    _dictPlayersPositionsForIcing.Clear();
                    foreach (Player player in players) {
                        // A player without a body cannot be on the ice. Skip him instead of letting him throw and stop the logic for every other player.
                        if (!Codebase.PlayerFunc.IsPlayerPlaying(player) || !player.PlayerBody)
                            continue;

                        string playerSteamId = player.SteamId;

                        DateTime now = DateTime.UtcNow;
                        if ((player.PlayerBody.HasFallen || player.PlayerBody.HasSlipped || player.PlayerBody.IsSlipping || player.PlayerBody.IsSideways || player.PlayerBody.HasSlipped) && (!_dives.TryGetValue(playerSteamId, out DateTime playerDiveDateTime) || playerDiveDateTime < now)) {
                            if (player.PlayerBody.IsSlipping || player.PlayerBody.HasSlipped)
                                _playersLastSlipDateTime.AddOrUpdate(playerSteamId, now);

                            // Late tripping.
                            if (_playersWasLastDivedIntoTime.TryGetValue(playerSteamId, out var playerWasLastDivedInto) && playerWasLastDivedInto.DateTime + TimeSpan.FromMilliseconds(ServerConfig.Penalty.LateInterferenceTimeThreshold) > now) {
                                Player penalizedPlayer = PlayerRegistry.GetPlayerBySteamId(playerWasLastDivedInto.ByPlayerSteamId);
                                if (Codebase.PlayerFunc.IsPlayerPlaying(penalizedPlayer))
                                    PenaltyModule.GivePenalty(PenaltyType.Tripping, penalizedPlayer, playerSteamId);
                            }

                            // Late charging, or interference if no charging.
                            if (_playersWasLastChargedTime.TryGetValue(playerSteamId, out var playerWasLastCharged) && playerWasLastCharged.DateTime + TimeSpan.FromMilliseconds(ServerConfig.Penalty.LateInterferenceTimeThreshold) > now) {
                                Player penalizedPlayer = PlayerRegistry.GetPlayerBySteamId(playerWasLastCharged.ByPlayerSteamId);
                                if (Codebase.PlayerFunc.IsPlayerPlaying(penalizedPlayer)) {
                                    PenaltyModule.GivePenalty(PenaltyType.Charging, penalizedPlayer, playerSteamId);
                                }
                            }
                            else if (_playersWasLastJumpedIntoWithoutPuckTime.TryGetValue(playerSteamId, out var playerWasLastJumpedIntoWithoutPuck) && playerWasLastJumpedIntoWithoutPuck.DateTime + TimeSpan.FromMilliseconds(ServerConfig.Penalty.LateInterferenceTimeThreshold) > now) {
                                Player penalizedPlayer = PlayerRegistry.GetPlayerBySteamId(playerWasLastJumpedIntoWithoutPuck.ByPlayerSteamId);
                                if (Codebase.PlayerFunc.IsPlayerPlaying(penalizedPlayer)) {
                                    if (Codebase.PlayerFunc.IsGoalie(player))
                                        PenaltyModule.GivePenalty(PenaltyType.GoalieInterference, penalizedPlayer, playerSteamId);
                                    else if (!PlayerCollidedWithAnotherPlayer(playerSteamId, playerWasLastJumpedIntoWithoutPuck.ByPlayerSteamId, playerWasLastJumpedIntoWithoutPuck.DateTime - TimeSpan.FromMilliseconds(ServerConfig.Penalty.LateInterferenceTimeThreshold), now)) // The fall has to come from this hit, not from a contact with someone else.
                                        PenaltyModule.GivePenalty(PenaltyType.Interference, penalizedPlayer, playerSteamId);
                                }
                            }

                            // Late roughing.
                            if (_playersWasLastRanIntoWithoutPuckTime.TryGetValue(playerSteamId, out var playerWasLastRanIntoWithoutPuckTime) && playerWasLastRanIntoWithoutPuckTime.DateTime + TimeSpan.FromMilliseconds(ServerConfig.Penalty.LateInterferenceTimeThreshold) > now) {
                                _playersWasLastHitWithoutPuckTime.AddOrUpdate(playerSteamId, (playerWasLastRanIntoWithoutPuckTime.ByPlayerSteamId, now));
                            }
                        }

                        if (!_isOffside.TryGetValue(playerSteamId, out _))
                            _isOffside.Add(playerSteamId, new OffsideObject(player.Team, false));

                        Codebase.Zone oldPlayerZone;
                        if (!_playersZone.TryGetValue(playerSteamId, out var result)) {
                            if (player.Team == PlayerTeam.Red)
                                oldPlayerZone = Codebase.Zone.RedTeam_Center;
                            else
                                oldPlayerZone = Codebase.Zone.BlueTeam_Center;

                            _playersZone.Add(playerSteamId, (player.Team, oldPlayerZone));
                        }
                        else
                            oldPlayerZone = result.Zone;

                        _playersZone[playerSteamId] = (player.Team, ZoneFunc.GetZone(player.PlayerBody.transform.position, oldPlayerZone, Codebase.Constants.PLAYER_RADIUS));
                        Codebase.Zone playerZoneForOffside = ZoneFunc.GetZone(player.PlayerBody.transform.position, oldPlayerZone, Codebase.Constants.PLAYER_RADIUS, true);

                        PlayerTeam otherTeam = TeamFunc.GetOtherTeam(player.Team);
                        List<Codebase.Zone> otherTeamZones = ZoneFunc.GetTeamZones(otherTeam);

                        OffsideObject playerTeamOffside = isTeamOffside[player.Team];
                        if (playerZoneForOffside == otherTeamZones[0] || playerZoneForOffside == otherTeamZones[1]) {
                            if (playerTeamOffside.IsOffside) // Is offside.
                                _isOffside[playerSteamId] = new OffsideObject(player.Team, true, playerTeamOffside.Time);
                            else if (playerWithPossessionSteamId == playerSteamId) // Is not offside.
                                _isOffside[playerSteamId] = new OffsideObject(player.Team, false);
                            else if (_puckZone != otherTeamZones[0] && _puckZone != otherTeamZones[1]) // Is offside.
                                _isOffside[playerSteamId] = new OffsideObject(player.Team, true, playerTeamOffside.Time);
                            else
                                _isOffside[playerSteamId] = new OffsideObject(player.Team, false); // Is not offside.
                        }
                        else // Is not offside.
                            _isOffside[playerSteamId] = new OffsideObject(player.Team, false);

                        // Icing logic. The positions of the skaters are part of the icing detection, so they are kept for touch and deferred icing.
                        if (!Codebase.PlayerFunc.IsGoalie(player))
                            _dictPlayersPositionsForIcing.Add(GetPlayerPositionForIcing(player));
                    }

                    // Remove offside if the other team entered their zone with the puck.
                    if (playerTeamWithPossession == PlayerTeam.Blue || playerTeamWithPossession == PlayerTeam.Red) {
                        if (playerTeamWithPossession == _lastPlayerOnPuckTeamTipIncluded && playerTeamWithPossession == _lastPlayerOnPuckTeam) {
                            List<Codebase.Zone> lastPlayerOnPuckTeamZones = ZoneFunc.GetTeamZones(playerTeamWithPossession, true);
                            if (oldZone == lastPlayerOnPuckTeamZones[2] && _puckZone == lastPlayerOnPuckTeamZones[0]) {
                                PlayerTeam lastPlayerOnPuckOtherTeam = TeamFunc.GetOtherTeam(playerTeamWithPossession);
                                foreach (string key in new List<string>(_isOffside.Keys)) {
                                    if (_isOffside[key].Team == lastPlayerOnPuckOtherTeam)
                                        _isOffside[key] = new OffsideObject(lastPlayerOnPuckOtherTeam, false);
                                }
                            }
                        }
                    }
                }
                catch (Exception ex) {
                    Logging.LogError($"Error in {nameof(PhysicsManager_Update_Patch)} Postfix() 4.\n{ex}", ServerConfig);
                }

                try {
                    // Icing logic. An icing is waved off first if the defending team is avoiding the puck, so it is never called or made active on that frame.
                    WaveOffAvoidedIcing(PlayerTeam.Blue, puck);
                    WaveOffAvoidedIcing(PlayerTeam.Red, puck);

                    ServerManager_Update_IcingLogic(PlayerTeam.Blue, puck, icingHasToBeWarned);
                    ServerManager_Update_IcingLogic(PlayerTeam.Red, puck, icingHasToBeWarned);

                    // Deferred icing logic. It runs after the icings have been updated, so an icing is decided on the same frame it becomes active
                    // if the race for the puck is already over. That way, a touch on the next frame cannot decide it before the deferred icing logic does.
                    DecideDeferredIcing(puck, icingHasToBeWarned);
                }
                catch (Exception ex) {
                    Logging.LogError($"Error in {nameof(PhysicsManager_Update_Patch)} Postfix() 5.\n{ex}", ServerConfig);
                }

                try {
                    // Warn icings.
                    foreach (var kvp in icingHasToBeWarned) {
                        if (kvp.Value != null)
                            WarnIcing((bool)kvp.Value, kvp.Key);
                    }

                    // Warn or call off offsides.
                    foreach (var kvp in isTeamOffside) {
                        if (!kvp.Value.IsOffside && IsOffside(kvp.Key))
                            WarnOffside(true, kvp.Key);
                        else if (kvp.Value.IsOffside && !IsOffside(kvp.Key))
                            WarnOffside(false, kvp.Key);
                    }
                }
                catch (Exception ex) {
                    Logging.LogError($"Error in {nameof(PhysicsManager_Update_Patch)} Postfix() 6.\n{ex}", ServerConfig);
                }

                try {
                    _isPuckBehindHashmarks[PlayerTeam.Blue] = ZoneFunc.IsBehindHashmarks(PlayerTeam.Blue, puck.Rigidbody.transform.position, PuckRadius);
                    _isPuckBehindHashmarks[PlayerTeam.Red] = ZoneFunc.IsBehindHashmarks(PlayerTeam.Red, puck.Rigidbody.transform.position, PuckRadius);
                }
                catch (Exception ex) {
                    Logging.LogError($"Error in {nameof(PhysicsManager_Update_Patch)} Postfix() 7.\n{ex}", ServerConfig);
                }

                try {
                    foreach (string playerSteamId in new List<string>(_noHighStickFrames.Keys))
                        _noHighStickFrames[playerSteamId] += 1;
                }
                catch (Exception ex) {
                    Logging.LogError($"Error in {nameof(PhysicsManager_Update_Patch)} Postfix() 8.\n{ex}", ServerConfig);
                }
            }
        }

        /// <summary>
        /// Class that patches the Server_ReportPuckEntered event from Goal.
        /// </summary>
        [HarmonyPatch(typeof(Goal), nameof(Goal.Server_ReportPuckEntered))]
        public class Goal_Server_ReportPuckEntered_Patch {
            [HarmonyPrefix]
            public static bool Prefix(Puck puck) {
                try {
                    // If this is not the server or game is not started, do not use the patch.
                    if (!ServerFunc.IsDedicatedServer() || Managers.Game == null || Managers.Game.Phase != GamePhase.Play || !Logic)
                        return true;

                    if (Paused)
                        return false;

                    NetworkCommunication.SendDataToAll(RefSignals.STOP_SIGNAL, RefSignals.ALL, Constants.FROM_SERVER_TO_CLIENT, ServerConfig);

                    NextFaceoffSpot = FaceoffSpot.Center;
                }
                catch (Exception ex) {
                    Logging.LogError($"Error in {nameof(Goal_Server_ReportPuckEntered_Patch)} Prefix().\n{ex}", ServerConfig);
                }

                return true;
            }
        }

        /// <summary>
        /// Class that patches the HandlePuckEnterGoal event from StandardGameMode.
        /// The game records the goal in its statistics before calling ScoreGoal, so the goals that are not allowed by the rules are stopped here.
        /// </summary>
        [HarmonyPatch(typeof(StandardGameMode<StandardGameModeConfig>), "HandlePuckEnterGoal")]
        public class StandardGameMode_HandlePuckEnterGoal_Patch {
            [HarmonyPrefix]
            [HarmonyPriority(Priority.First)]
            public static bool Prefix(object __instance, PlayerTeam team, Puck puck) {
                try {
                    // If this is not the server or logic is paused or the game would not count the goal, do not use the patch.
                    if (!ServerFunc.IsDedicatedServer() || !Logic || Managers.Game == null || Managers.Game.Phase != GamePhase.Play)
                        return true;

                    PlayerTeam? scoringTeam = PlayerUtils.GetOpposingTeam(team);
                    if (!scoringTeam.HasValue)
                        return true;

                    PlayerTeam byTeam = scoringTeam.Value;

                    // No goal if goalie interference.
                    if (IsGoalieInt(byTeam)) {
                        CallGoalieInt(byTeam);
                        return false;
                    }

                    // If own goal, the goal is always good.
                    if (!HasGoalCredits(__instance, puck, byTeam))
                        return true;

                    // No goal if offside or high stick or penalty.
                    if (PenaltyModule.PenaltyToBeCalled[byTeam]) {
                        CallPenalty(byTeam);
                        return false;
                    }

                    if (IsHighStick(byTeam, true)) {
                        CallHighStick(byTeam);
                        return false;
                    }

                    if (IsOffside(byTeam)) {
                        CallOffside(byTeam, null, false);
                        return false;
                    }
                }
                catch (Exception ex) {
                    Logging.LogError($"Error in {nameof(StandardGameMode_HandlePuckEnterGoal_Patch)} Prefix().\n{ex}", ServerConfig);
                }

                return true;
            }
        }

        /// <summary>
        /// Class that patches the RecordGoal event from MatchStatistics.
        /// Used to give the points of the goal to the same players as the ScoreGoal patch.
        /// </summary>
        [HarmonyPatch(typeof(MatchStatistics), nameof(MatchStatistics.RecordGoal))]
        public class MatchStatistics_RecordGoal_Patch {
            [HarmonyPrefix]
            [HarmonyPriority(Priority.First)]
            public static void Prefix(PlayerTeam byTeam, ref PlayerSnapshot? scorer, ref PlayerSnapshot? primaryAssister, ref PlayerSnapshot? secondaryAssister) {
                try {
                    // If this is not the server or logic is paused, do not use the patch.
                    if (!ServerFunc.IsDedicatedServer() || !Logic)
                        return;

                    GameModeFunc.ApplyGoalAttribution(_lastPlayerOnPuckTipIncludedSteamId[byTeam], ref scorer, ref primaryAssister, ref secondaryAssister);
                }
                catch (Exception ex) {
                    Logging.LogError($"Error in {nameof(MatchStatistics_RecordGoal_Patch)} Prefix().\n{ex}", ServerConfig);
                }
            }
        }

        /// <summary>
        /// Class that patches the ScoreGoal event from BaseGameMode.
        /// </summary>
        [HarmonyPatch(typeof(BaseGameMode<BaseGameModeConfig>), "ScoreGoal")]
        public class BaseGameMode_ScoreGoal_Patch {
            [HarmonyPrefix]
            [HarmonyPriority(Priority.First)]
            public static bool Prefix(PlayerTeam byTeam, ref Player goalPlayer, ref Player assistPlayer, ref Player secondAssistPlayer, Puck puck) {
                try {
                    // If this is not the server or logic is paused, do not use the patch.
                    if (!ServerFunc.IsDedicatedServer() || !Logic)
                        return true;

                    // The goals that are not allowed by the rules are stopped in StandardGameMode_HandlePuckEnterGoal_Patch.
                    bool isOwnGoal = !goalPlayer;
                    if (isOwnGoal) {
                        Player ownGoalPlayer = PlayerRegistry.GetPlayerBySteamId(_lastPlayerOnPuckTipIncludedSteamId[TeamFunc.GetOtherTeam(byTeam)]);
                        if (ownGoalPlayer)
                            SystemChatMessages.Add($"OWN GOAL BY #{ownGoalPlayer.Number} {ownGoalPlayer.Username}");
                    }

                    // The last player on the puck gets the goal. If own goal, add goal attribution to last player on puck on the scoring team.
                    GameModeFunc.ApplyGoalAttribution(_lastPlayerOnPuckTipIncludedSteamId[byTeam], ref goalPlayer, ref assistPlayer, ref secondAssistPlayer);

                    if (goalPlayer)
                        SendSOGDuringGoal(goalPlayer);

                    RecordGoalStatus(byTeam, puck, Managers.Game.Tick, Managers.Game.Period, Managers.Game.BlueScore, Managers.Game.RedScore,
                        Managers.Game.IsOvertime);
                }
                catch (Exception ex) {
                    Logging.LogError($"Error in {nameof(BaseGameMode_ScoreGoal_Patch)} Prefix().\n{ex}", ServerConfig);
                }

                return true;
            }
        }

        /// <summary>
        /// Class that patches the Server_SpawnCharacter event from Player.
        /// </summary>
        [HarmonyPatch(typeof(Player), nameof(Player.Server_SpawnCharacter))]
        public class Player_Server_SpawnCharacter_Patch {
            [HarmonyPostfix]
            public static void Postfix(Player __instance, Vector3 position, Quaternion rotation, PlayerRole role) {
                try {
                    // If this is not the server, do not use the patch.
                    if (!ServerFunc.IsDedicatedServer() || !Logic)
                        return;

                    // If this game is not started or faceoff is on the default dot (center), do not use the patch.
                    if (Managers.Game.Phase != GamePhase.FaceOff || !ServerConfig.Faceoff.UseCustomFaceoff)
                        return;

                    if (!__instance)
                        return;

                    // Reteleport player on faceoff to the correct faceoff.
                    string playerSteamId = __instance.SteamId;
                    if (!PenaltyModule.PenalizedPlayers.TryGetValue(playerSteamId, out LockList<Penalty> penalties) || penalties.Count == 0) {
                        var claimedPositions = GetClaimedPositions(__instance.Team);
                        string newFaceoffPosition = PenaltyModule.GetPlayerPositionForFaceoff(__instance.PlayerPosition.Name, __instance.Team, NextFaceoffSpot,
                            claimedPositions, GetFakedClaimedPositions(__instance.Team, claimedPositions));
                        PlayerFunc.TeleportOnFaceoff(
                            __instance, Faceoff.GetFaceoffDot(NextFaceoffSpot, _arenaScaleX, _arenaScaleZ, ArenaOffsetX, ArenaOffsetY + ServerConfig.YOffsetForTeleport, ArenaOffsetZ), NextFaceoffSpot,
                            _arenaScaleX, _arenaScaleZ,
                            newFaceoffPosition,
                            POSITION_ROTATION_ON_FACEOFF[__instance.Team][newFaceoffPosition]);
                    }
                    else
                        PenaltyModule.TeleportPlayer(__instance);
                }
                catch (Exception ex) {
                    Logging.LogError($"Error in {nameof(Player_Server_SpawnCharacter_Patch)} Postfix().\n{ex}", ServerConfig);
                }
            }
        }

        /*/// <summary>
        /// Class that patches the OnPositionSelectActionPerformed event from UIManagerInputs.
        /// </summary>
        [HarmonyPatch(typeof(UIManagerInputs), "OnPositionSelectActionPerformed")]
        public class UIManagerInputs_OnPositionSelectActionPerformed_Patch {
            [HarmonyPrefix]
            public static bool Prefix(UIManagerInputs __instance) {
                try {
                    // If this is not the client, do not use the patch.
                    if (ServerFunc.IsDedicatedServer())
                        return true;

                    string playerSteamId = __instance.SteamId;
                    if (PenaltyModule.PenalizedPlayers.TryGetValue(playerSteamId, out LockList<Penalty> penalties) && penalties.Count != 0)
                        return false;
                }
                catch (Exception ex) {
                    Logging.LogError($"Error in {nameof(UIManagerInputs_OnPositionSelectActionPerformed_Patch)} Prefix().\n{ex}", ServerConfig);
                }

                return true;
            }
        }*/

        /// <summary>
        /// Class that patches the Update event from PhysicsManager.
        /// </summary>
        [HarmonyPatch(typeof(PhysicsManager), "Update")]
        public class PhysicsManager_Update_ClientPatch { // TODO : Check for better function for this.
            [HarmonyPostfix]
            public static void Postfix() {
                try {
                    // If this is the server, do not use the patch.
                    if (ServerFunc.IsDedicatedServer())
                        return;

                    RefUIController.Update();

                    if (NetworkManager.Singleton == null || !NetworkManager.Singleton.IsConnectedClient || NetworkManager.Singleton.CustomMessagingManager == null)
                        return;

                    if (!_hasRegisteredWithNamedMessageHandler || !_serverHasResponded) {
                        NetworkManager.Singleton.CustomMessagingManager.RegisterNamedMessageHandler(Constants.FROM_SERVER_TO_CLIENT, ReceiveData);
                        _hasRegisteredWithNamedMessageHandler = true;

                        DateTime now = DateTime.UtcNow;
                        if (_lastDateTimeAskStartupData + TimeSpan.FromSeconds(5) < now && _askServerForStartupDataCount++ < 12) {
                            _lastDateTimeAskStartupData = now;
                            NetworkCommunication.SendData(Constants.ASK_SERVER_FOR_STARTUP_DATA, "1", NetworkManager.ServerClientId, Constants.FROM_CLIENT_TO_SERVER, ClientConfig);
                        }

                        return;
                    }
                    else if (_askForModOutOfDateWarning) {
                        _askForModOutOfDateWarning = false;
                        NetworkCommunication.SendData(Constants.MOD_NAME + "_kick", "1", NetworkManager.ServerClientId, Constants.FROM_CLIENT_TO_SERVER, ClientConfig);
                    }
                    else if (_addServerModVersionOutOfDateMessage) {
                        _addServerModVersionOutOfDateMessage = false;
                        SystemFunc.AddClientChatMessage($"Server's {Constants.WORKSHOP_MOD_NAME} mod is out of date. Some functionalities might not work properly.");
                    }

                    PenLabelUI.ApplyPendingLabelUpdates();
                }
                catch (Exception ex) {
                    Logging.LogError($"Error in {nameof(PhysicsManager_Update_ClientPatch)} Postfix().\n{ex}", ClientConfig ?? new ClientConfig());
                }
            }
        }

        /// <summary>
        /// Class that patches the Server_SetGameState event from GameManager.
        /// </summary>
        [HarmonyPatch(typeof(GameManager), nameof(GameManager.Server_SetGameState))]
        public class GameManager_Server_SetGameState_Patch {
            [HarmonyPostfix]
            public static void Postfix(GamePhase? phase, int? tick, int? period, int? blueScore, int? redScore, bool? isOvertime) {
                try {
                    // If this is not the server, do not use the patch.
                    if (!ServerFunc.IsDedicatedServer())
                        return;

                    if (phase == null)
                        return;

                    if (ServerConfig.LogPhaseChangeAndStoppage && tick != null) {
                        int tickToUse;
                        if (_periodTickRemaining == -1)
                            tickToUse = (int)tick;
                        else
                            tickToUse = _periodTickRemaining;

                        Logging.Log($"Time remaining : {tickToUse}, stoppage {(phase == GamePhase.Play ? "off" : "on")}, reason {phase}, B {Managers.Game.BlueScore} - R {Managers.Game.RedScore}, P{Managers.Game.Period}", ServerConfig);
                    }

                    if (phase != GamePhase.PreGame)
                        return;

                    if (NextFaceoffSpot != FaceoffSpot.Center && Logic) {
                        foreach (Player player in PlayerRegistry.GetPlayers()) {
                            if (player.PlayerPosition && player.PlayerBody) {
                                player.PlayerBody.Server_Teleport(player.PlayerPosition.transform.position, player.PlayerPosition.transform.rotation);
                                PlayersToTeleport.Add(new PlayerWithCoordinate { Player = player, Position = player.PlayerPosition.transform.position, Rotation = player.PlayerPosition.transform.rotation, });
                            }
                        }

                        NextFaceoffSpot = FaceoffSpot.Center;
                    }

                    _lastStoppageReason = Rule.None;

                    foreach (PlayerTeam key in new List<PlayerTeam>(_lastIcing.Keys))
                        _lastIcing[key] = int.MaxValue;

                    foreach (PlayerTeam key in new List<PlayerTeam>(_icingStaminaDrainPenaltyAmount.Keys))
                        _icingStaminaDrainPenaltyAmount[key] = 0;

                    _sentOutOfDateMessage.Clear();
                }
                catch (Exception ex) {
                    Logging.LogError($"Error in {nameof(GameManager_Server_SetGameState_Patch)} Postfix().\n{ex}", ServerConfig);
                }
            }
        }

        /// <summary>
        /// Class that patches the AddChatMessage event from ChatManager.
        /// </summary>
        [HarmonyPatch(typeof(ChatManager), nameof(ChatManager.AddChatMessage))]
        public class ChatManager_AddChatMessage_Patch {
            [HarmonyPrefix]
            public static bool Prefix(ChatMessage chatMessage) {
                try {
                    // If this is the server or server doesn't use the mod, do not use the patch.
                    if (ServerFunc.IsDedicatedServer() || !_serverHasResponded)
                        return true;

                    string message = chatMessage.Content.ToString();

                    // The server announces a new referee with the default key of the ref UI : show the key of this player instead.
                    if (message.EndsWith(REF_UI_KEY_MESSAGE_SUFFIX) && message.Contains(" is now a referee ")) {
                        string refUIKeyName = RefUIController.ToggleKeyName;
                        if (refUIKeyName != REF_UI_DEFAULT_KEY)
                            chatMessage.Content = new Unity.Collections.FixedString512Bytes(message.Substring(0, message.Length - REF_UI_KEY_MESSAGE_SUFFIX.Length) + $"({refUIKeyName} for UI)");

                        return true;
                    }

                    if ((message.StartsWith("HIGH STICK") || message.StartsWith("OFFSIDE") || message.StartsWith("ICING")) && (message.Contains("CALLED OFF") || !message.Contains("CALLED")))
                        return false;
                }
                catch (Exception ex) {
                    Logging.LogError($"Error in {nameof(ChatManager_AddChatMessage_Patch)} Prefix().\n{ex}", ClientConfig);
                }

                return true;
            }
        }

        /// <summary>
        /// Class that patches the OnClickTeamBlue method from UITeamSelect.
        /// </summary>
        [HarmonyPatch(typeof(UITeamSelect), "OnClickTeamBlue")]
        public class UITeamSelect_OnClickTeamBlue_Patch {
            [HarmonyPrefix]
            public static bool Prefix() {
                try {
                    // If this is the server, do not use the patch.
                    if (ServerFunc.IsDedicatedServer())
                        return true;

                    if (IsLocalPlayerPenalized())
                        return false;
                }
                catch (Exception ex) {
                    Logging.LogError($"Error in {nameof(UITeamSelect_OnClickTeamBlue_Patch)} Prefix().\n{ex}", ServerConfig);
                }

                return true;
            }
        }

        /// <summary>
        /// Class that patches the OnClickTeamRed method from UITeamSelect.
        /// </summary>
        [HarmonyPatch(typeof(UITeamSelect), "OnClickTeamRed")]
        public class UITeamSelect_OnClickTeamRed_Patch {
            [HarmonyPrefix]
            public static bool Prefix() {
                try {
                    // If this is the server, do not use the patch.
                    if (ServerFunc.IsDedicatedServer())
                        return true;

                    if (IsLocalPlayerPenalized())
                        return false;
                }
                catch (Exception ex) {
                    Logging.LogError($"Error in {nameof(UITeamSelect_OnClickTeamRed_Patch)} Prefix().\n{ex}", ServerConfig);
                }

                return true;
            }
        }

        /// <summary>
        /// Class that patches the OnClickTeamSpectator method from UITeamSelect.
        /// </summary>
        [HarmonyPatch(typeof(UITeamSelect), "OnClickTeamSpectator")]
        public class UITeamSelect_OnClickTeamSpectator_Patch {
            [HarmonyPrefix]
            public static bool Prefix() {
                try {
                    // If this is the server, do not use the patch.
                    if (ServerFunc.IsDedicatedServer())
                        return true;

                    if (IsLocalPlayerPenalized())
                        return false;
                }
                catch (Exception ex) {
                    Logging.LogError($"Error in {nameof(UITeamSelect_OnClickTeamSpectator_Patch)} Prefix().\n{ex}", ServerConfig);
                }

                return true;
            }
        }

        /// <summary>
        /// Class that patches the Play method from UISoundPlayer.
        /// Used to mute the notification sound of the chat when a referee signal has just been shown or hidden.
        /// </summary>
        [HarmonyPatch(typeof(UISoundPlayer), "Play")]
        public class UISoundPlayer_Play_Patch {
            [HarmonyPrefix]
            public static bool Prefix(UISound sound) {
                try {
                    // If this is the server or not the notification sound, do not use the patch.
                    if (sound != UISound.Notification || ServerFunc.IsDedicatedServer() || _refSignalsBlueTeam == null || _refSignalsRedTeam == null)
                        return true;

                    if (_refSignalsBlueTeam.WasJustShownOrHidden == 1) {
                        _refSignalsBlueTeam.WasJustShownOrHidden = 0;
                        _refSignalsRedTeam.WasJustShownOrHidden = 0;
                        return false;
                    }

                    if (_refSignalsRedTeam.WasJustShownOrHidden == 1) {
                        _refSignalsBlueTeam.WasJustShownOrHidden = 0;
                        _refSignalsRedTeam.WasJustShownOrHidden = 0;
                        return false;
                    }
                }
                catch (Exception ex) {
                    Logging.LogError($"Error in {nameof(UISoundPlayer_Play_Patch)} Prefix().\n{ex}", ServerConfig);
                }

                return true;
            }
        }

        /// <summary>
        /// Class that patches the Server_StopTicking event from GameManager.
        /// </summary>
        [HarmonyPatch(typeof(GameManager), nameof(GameManager.Server_StopTicking))]
        public class GameManager_Server_StopTicking_Patch {
            [HarmonyPostfix]
            public static void Postfix() {
                try {
                    // If this is not the server, do not use the patch.
                    if (!ServerFunc.IsDedicatedServer())
                        return;

                    PauseGame(false);
                }
                catch (Exception ex) {
                    Logging.LogError($"Error in {nameof(GameManager_Server_StopTicking_Patch)} Postfix().\n{ex}", ClientConfig);
                }
            }
        }

        /// <summary>
        /// Class that patches the Server_StartTicking event from GameManager.
        /// </summary>
        [HarmonyPatch(typeof(GameManager), nameof(GameManager.Server_StartTicking))]
        public class GameManager_Server_StartTicking_Patch {
            [HarmonyPostfix]
            public static void Postfix(GameManager __instance) {
                try {
                    // If this is not the server, do not use the patch.
                    if (!ServerFunc.IsDedicatedServer())
                        return;

                    UnpauseGame(__instance.Phase, false);
                }
                catch (Exception ex) {
                    Logging.LogError($"Error in {nameof(GameManager_Server_StartTicking_Patch)} Postfix().\n{ex}", ClientConfig);
                }
            }
        }

        /// <summary>
        /// Class that patches the Server_ApplyFeedbackForces method from Stick.
        /// </summary>
        [HarmonyPatch(typeof(Stick), "Server_ApplyFeedbackForces")]
        public class Stick_Server_ApplyFeedbackForces_Patch {
            [HarmonyPrefix]
            public static bool Prefix(Stick __instance) {
                try {
                    // If this is the server, do not use the patch.
                    if (!ServerFunc.IsDedicatedServer())
                        return true;

                    if (_frozenSticks.Contains(__instance))
                        return false;
                }
                catch (Exception ex) {
                    Logging.LogError($"Error in {nameof(Stick_Server_ApplyFeedbackForces_Patch)} Prefix().\n{ex}", ServerConfig);
                }

                return true;
            }
        }

        /// <summary>
        /// Class that patches the Server_ClearRollVelocity method from Stick.
        /// </summary>
        [HarmonyPatch(typeof(Stick), "Server_ClearRollVelocity")]
        public class Stick_Server_ClearRollVelocity_Patch {
            [HarmonyPrefix]
            public static bool Prefix(Stick __instance) {
                try {
                    // If this is the server, do not use the patch.
                    if (!ServerFunc.IsDedicatedServer())
                        return true;

                    if (_frozenSticks.Contains(__instance))
                        return false;
                }
                catch (Exception ex) {
                    Logging.LogError($"Error in {nameof(Stick_Server_ClearRollVelocity_Patch)} Prefix().\n{ex}", ServerConfig);
                }

                return true;
            }
        }

        /// <summary>
        /// Class that patches the Server_ApplyForces method from Stick.
        /// </summary>
        [HarmonyPatch(typeof(Stick), "Server_ApplyForces")]
        public class Stick_Server_ApplyForces_Patch {
            [HarmonyPrefix]
            public static bool Prefix(Stick __instance) {
                try {
                    // If this is the server, do not use the patch.
                    if (!ServerFunc.IsDedicatedServer())
                        return true;

                    if (_frozenSticks.Contains(__instance))
                        return false;
                }
                catch (Exception ex) {
                    Logging.LogError($"Error in {nameof(Stick_Server_ApplyForces_Patch)} Prefix().\n{ex}", ServerConfig);
                }

                return true;
            }
        }

        /// <summary>
        /// Class that patches the Server_ResetRoll method from Stick.
        /// </summary>
        [HarmonyPatch(typeof(Stick), "Server_ResetRoll")]
        public class Stick_Server_ResetRoll_Patch {
            [HarmonyPrefix]
            public static bool Prefix(Stick __instance) {
                try {
                    // If this is the server, do not use the patch.
                    if (!ServerFunc.IsDedicatedServer())
                        return true;

                    if (_frozenSticks.Contains(__instance))
                        return false;
                }
                catch (Exception ex) {
                    Logging.LogError($"Error in {nameof(Stick_Server_ResetRoll_Patch)} Prefix().\n{ex}", ServerConfig);
                }

                return true;
            }
        }
        #endregion

        #region Methods/Functions
        private static void UnpatchStickFreezeFunctions() {
            _harmony.Unpatch(typeof(Stick).GetMethod("Server_ResetRoll", BindingFlags.NonPublic | BindingFlags.Instance), typeof(Stick_Server_ResetRoll_Patch).GetMethod("Prefix"));
            _harmony.Unpatch(typeof(Stick).GetMethod("Server_ApplyForces", BindingFlags.NonPublic | BindingFlags.Instance), typeof(Stick_Server_ApplyForces_Patch).GetMethod("Prefix"));
            _harmony.Unpatch(typeof(Stick).GetMethod("Server_ClearRollVelocity", BindingFlags.NonPublic | BindingFlags.Instance), typeof(Stick_Server_ClearRollVelocity_Patch).GetMethod("Prefix"));
            _harmony.Unpatch(typeof(Stick).GetMethod("Server_ApplyFeedbackForces", BindingFlags.NonPublic | BindingFlags.Instance), typeof(Stick_Server_ApplyFeedbackForces_Patch).GetMethod("Prefix"));
        }

        private static void PatchStickFreezeFunctions() {
            _harmony.Patch(typeof(Stick).GetMethod("Server_ResetRoll", BindingFlags.NonPublic | BindingFlags.Instance), new HarmonyMethod(typeof(Stick_Server_ResetRoll_Patch).GetMethod("Prefix")));
            _harmony.Patch(typeof(Stick).GetMethod("Server_ApplyForces", BindingFlags.NonPublic | BindingFlags.Instance), new HarmonyMethod(typeof(Stick_Server_ApplyForces_Patch).GetMethod("Prefix")));
            _harmony.Patch(typeof(Stick).GetMethod("Server_ClearRollVelocity", BindingFlags.NonPublic | BindingFlags.Instance), new HarmonyMethod(typeof(Stick_Server_ClearRollVelocity_Patch).GetMethod("Prefix")));
            _harmony.Patch(typeof(Stick).GetMethod("Server_ApplyFeedbackForces", BindingFlags.NonPublic | BindingFlags.Instance), new HarmonyMethod(typeof(Stick_Server_ApplyFeedbackForces_Patch).GetMethod("Prefix")));
        }

        private static void HandleStickBodyResult(StickBodyResult sbr) {
            if (sbr.IsHooking)
                PenaltyModule.GivePenalty(PenaltyType.Hooking, sbr.Attacker, sbr.Victim.SteamId);
            else if (sbr.IsHighStick)
                PenaltyModule.GivePenalty(PenaltyType.HighStick, sbr.Attacker, sbr.Victim.SteamId);
        }

        /// <summary>
        /// Function that returns true if the local player has a penalty (pending or being served). Client-side only.
        /// </summary>
        /// <returns>Bool, true if the local player is penalized.</returns>
        private static bool IsLocalPlayerPenalized() {
            Player localPlayer = PlayerRegistry.LocalPlayer;
            if (!localPlayer)
                return false;

            return _clientPenalizedPlayersSteamId.Contains(localPlayer.SteamId);
        }

        /// <summary>
        /// Function that returns the number of milliseconds since the last faceoff started.
        /// </summary>
        /// <returns>Double, milliseconds since the last faceoff or double.MaxValue if there has been no faceoff yet.</returns>
        internal static double GetMillisecondsSinceLastFaceoff() {
            FaceoffState lastFaceoff = Faceoffs.LastOrDefault();
            if (lastFaceoff == null)
                return double.MaxValue;

            return (DateTime.UtcNow - lastFaceoff.DateTime).TotalMilliseconds;
        }

        private static void ResetGame(bool resetRefSteamIds = false) {
            NextFaceoffSpot = FaceoffSpot.Center;
            _lastStoppageReason = Rule.None;
            _periodTickRemaining = -1;
            Faceoffs.Clear();

            foreach (PlayerTeam key in new List<PlayerTeam>(_goals.Keys))
                _goals[key] = new LockList<FaceoffState>();

            foreach (PlayerTeam key in new List<PlayerTeam>(_lastIcing.Keys))
                _lastIcing[key] = int.MaxValue;

            foreach (PlayerTeam key in new List<PlayerTeam>(_icingStaminaDrainPenaltyAmount.Keys))
                _icingStaminaDrainPenaltyAmount[key] = 0;

            if (resetRefSteamIds) {
                RefVote.RemoveAllRefs(false);

                foreach (string permaRefSteamId in _permaRefsSteamId)
                    RefVote.AddRef(permaRefSteamId, false);
            }

            PenaltyModule.ResetPenalties();
            _playersHasBlockedFromChangingTeams.Clear();
            _playersLastSlipDateTime.Clear();
            _playersLastSprintTime.Clear();
            _playersWasLastDivedIntoTime.Clear();
            _playersWasLastHitWithoutPuckTime.Clear();
            _playersWasLastRanIntoWithoutPuckTime.Clear();
            _playersWasLastJumpedIntoWithoutPuckTime.Clear();
        }

        private static bool IsAdmin(ulong clientId) {
            Player player = PlayerRegistry.GetPlayerByClientId(clientId);
            if (player == null || !player)
                return false;

            return IsAdmin(player.SteamId);
        }

        private static bool IsAdmin(string steamId) {
            if (string.IsNullOrEmpty(steamId))
                return false;

            AdminManager adminManager = Managers.Get<AdminManager>();
            if (adminManager == null)
                return false;

            // The game considers client Id 0 (the host) as an admin, so never use it for a player that was not found.
            Player player = PlayerRegistry.GetPlayerBySteamId(steamId);
            return adminManager.IsServerAdmin(player ? player.OwnerClientId : ulong.MaxValue, steamId);
        }

        private static void SendChat(Rule rule, PlayerTeam team, bool called, bool off = false, Player referee = null, string prepend = "") {
            string ruleStr = rule.GetDescription("ToString");
            if (string.IsNullOrEmpty(ruleStr))
                return;

            string teamPart;
            if (team == PlayerTeam.None)
                teamPart = "";
            else
                teamPart = $" {team.ToString().ToUpperInvariant()} TEAM";

            SystemChatMessages.Add($"{prepend}{ruleStr}{teamPart}" + (called ? (" CALLED" + (off ? " OFF" : "")) : "") + (referee != null ? $" BY #{referee.Number} {referee.Username}" : ""));
        }

        private static void WarnCall(bool active, PlayerTeam team, Rule rule) {
            string signal;
            if (rule == Rule.Icing)
                signal = RefSignals.ICING_LINESMAN;
            else if (rule == Rule.Offside)
                signal = RefSignals.OFFSIDE_LINESMAN;
            else if (rule == Rule.HighStick)
                signal = RefSignals.HIGHSTICK_LINESMAN;
            else
                return;

            SendRefSignal(RefSignals.GetSignalConstant(active, team), signal);
            SendChat(rule, team, !active, !active);
        }

        private static void WarnOffside(bool active, PlayerTeam team, bool force = false) {
            if (!force && !IsOffsideEnabled(team))
                return;

            WarnCall(active, team, Rule.Offside);
        }

        private static void WarnIcing(bool active, PlayerTeam team, bool force = false) {
            if (!force && !IsIcingEnabled(team))
                return;

            WarnCall(active, team, Rule.Icing);
        }

        private static void WarnHighStick(bool active, PlayerTeam team, bool force = false) {
            if (!force && !IsHighStickEnabled(team))
                return;

            WarnCall(active, team, Rule.HighStick);
        }

        private static void ResetIcing(PlayerTeam team, bool removeIsActive = false) {
            _isIcingPossible[team] = new IcingObject();
            if (removeIsActive)
                _isIcingActive[team] = false;
            _isIcingActiveTimers[team].Change(Timeout.Infinite, Timeout.Infinite);
        }

        private static void ResetIcings(bool removeIsActive = false) {
            foreach (PlayerTeam key in new List<PlayerTeam>(_isIcingPossible.Keys))
                ResetIcing(key, removeIsActive);
        }

        /// <summary>
        /// Method that applies the icing logic when a stick touches the puck.
        /// Runs for every type of touch (tip, possession or normal touch) : a defending skater calls an active icing, a defending goalie waives it,
        /// the icing team cancels it, then the icings are reset.
        /// With deferred icing, the race for the puck decides an active icing before the touch does, with the same logic as the physics update.
        /// The touch only decides the icing if the race cannot be decided (no skater behind the hashmarks).
        /// </summary>
        /// <param name="player">Player, owner of the stick that touched the puck.</param>
        /// <param name="puck">Puck, puck that was touched.</param>
        private static void IcingLogicOnStickTouch(Player player, Puck puck) {
            if (DecideDeferredIcing(puck))
                return;

            PlayerTeam otherTeam = TeamFunc.GetOtherTeam(player.Team);
            if (IsIcing(otherTeam)) {
                if (!Codebase.PlayerFunc.IsGoalie(player)) {
                    // With deferred icing, a touch should rarely be what calls an icing, so the state is always logged to be able to tell why from the logs.
                    if (ServerConfig.Icing.Deferred)
                        Logging.Log($"Icing {otherTeam} team called by a touch while deferred icing is on. {GetIcingStateForLogs(otherTeam, puck)}", ServerConfig, true);
                    else
                        Logging.Log($"Icing {otherTeam} team called by a touch (deferred icing off).", ServerConfig);

                    CallIcing(otherTeam);
                    ResetIcings();
                }
                else {
                    WarnIcing(false, otherTeam);
                    ResetIcings(true);
                }
            }
            else if (IsIcing(player.Team)) {
                WarnIcing(false, player.Team);
                ResetIcings(true);
            }
            else
                ResetIcings();
        }

        /// <summary>
        /// Function that returns the position of a skater on the ice for the icing logic.
        /// </summary>
        /// <param name="player">Player, skater to get the position of.</param>
        /// <returns>PlayerIcing, position of the skater for the icing logic.</returns>
        private static PlayerIcing GetPlayerPositionForIcing(Player player) {
            Vector3 position = player.PlayerBody.transform.position;

            return new PlayerIcing {
                Team = player.Team,
                X = position.x,
                Z = position.z,
                IsBehindBlueTeamHashmarks = ZoneFunc.IsBehindHashmarks(PlayerTeam.Blue, position, Codebase.Constants.PLAYER_RADIUS),
                IsBehindRedTeamHashmarks = ZoneFunc.IsBehindHashmarks(PlayerTeam.Red, position, Codebase.Constants.PLAYER_RADIUS),
            };
        }

        /// <summary>
        /// Function that decides an active icing with the deferred icing logic (race for the puck), if deferred icing is on and the race can be decided.
        /// This is the only place where the race is decided. The physics update and the touches on the puck all use it, so they cannot decide the same icing differently.
        /// The race is decided when a skater, from any team, is behind the hashmarks of the team defending against the icing.
        /// The team of the skater closest to the puck, in the half of the ice where the puck is, wins the race :
        /// if it is the icing team, the icing is called off. If not, the icing is called.
        /// The distance is measured to the predicted position of the puck (see GetPredictedPuckPositionForIcing), not to its current position.
        /// </summary>
        /// <param name="puck">Puck, puck that was iced.</param>
        /// <param name="icingHasToBeWarned">Dictionary of PlayerTeam and nullable bool, icing warnings waiting to be sent at the end of the physics update. Null if not called from the physics update.</param>
        /// <returns>Bool, true if the icing has been decided (called or called off).</returns>
        private static bool DecideDeferredIcing(Puck puck, Dictionary<PlayerTeam, bool?> icingHasToBeWarned = null) {
            bool isPhysicsUpdate = icingHasToBeWarned != null;

            if (!ServerConfig.Icing.Deferred || !puck || !puck.Rigidbody)
                return DeferredIcingIsUndecided(isPhysicsUpdate, ServerConfig.Icing.Deferred ? "no puck" : "deferred icing off");

            bool isBlueTeamIcing = IsIcing(PlayerTeam.Blue);
            bool isRedTeamIcing = IsIcing(PlayerTeam.Red);
            if (!isBlueTeamIcing && !isRedTeamIcing)
                return DeferredIcingIsUndecided(isPhysicsUpdate, "no active icing");

            // Use the current positions of the skaters, so the result does not depend on when this is called during a frame.
            List<PlayerIcing> playersPositions = new List<PlayerIcing>();
            foreach (Player player in PlayerRegistry.GetPlayers()) {
                if (Codebase.PlayerFunc.IsPlayerPlaying(player) && player.PlayerBody && !Codebase.PlayerFunc.IsGoalie(player))
                    playersPositions.Add(GetPlayerPositionForIcing(player));
            }

            // The race is not decided as long as no skater is behind the hashmarks of the team defending against the icing.
            if (!playersPositions.Any(x => (isBlueTeamIcing && x.IsBehindRedTeamHashmarks) || (isRedTeamIcing && x.IsBehindBlueTeamHashmarks)))
                return DeferredIcingIsUndecided(isPhysicsUpdate, "no skater behind the hashmarks");

            float puckZCoordinate = puck.Rigidbody.transform.position.z;

            // Only the skaters in the half of the ice where the puck is are part of the race.
            if (puckZCoordinate > ZoneFunc.GetMiddleZCoordinateOfIceElement(IceElement.CenterLine))
                playersPositions = playersPositions.Where(x => x.Z > ZoneFunc.ICE_Z_POSITIONS[IceElement.CenterLine].End).ToList();
            else
                playersPositions = playersPositions.Where(x => x.Z < ZoneFunc.ICE_Z_POSITIONS[IceElement.CenterLine].Start).ToList();

            // The skaters are going towards where the puck will be, so their distance is measured to the predicted position of the puck.
            Vector3 predictedPuckPosition = GetPredictedPuckPositionForIcing(puck);

            float blueTeamPlayerDistanceToPuck = float.MaxValue;
            float redTeamPlayerDistanceToPuck = float.MaxValue;

            foreach (PlayerIcing player in playersPositions) {
                float playerDistanceToPuck = SystemFunc.GetDistance(predictedPuckPosition.x, predictedPuckPosition.z, player.X, player.Z);
                if (player.Team == PlayerTeam.Blue) {
                    if (playerDistanceToPuck < blueTeamPlayerDistanceToPuck)
                        blueTeamPlayerDistanceToPuck = playerDistanceToPuck;
                }
                else if (playerDistanceToPuck < redTeamPlayerDistanceToPuck)
                    redTeamPlayerDistanceToPuck = playerDistanceToPuck;
            }

            PlayerTeam closestPlayerToPuckTeam = PlayerTeam.None;
            if (blueTeamPlayerDistanceToPuck < redTeamPlayerDistanceToPuck)
                closestPlayerToPuckTeam = PlayerTeam.Blue;
            else if (redTeamPlayerDistanceToPuck < blueTeamPlayerDistanceToPuck)
                closestPlayerToPuckTeam = PlayerTeam.Red;

            if (closestPlayerToPuckTeam != PlayerTeam.None && IsIcing(closestPlayerToPuckTeam)) {
                // The icing team wins the race, the icing is called off.
                LogDeferredIcingDecision(closestPlayerToPuckTeam, "called off", isPhysicsUpdate, puck);
                WarnNewIcing(closestPlayerToPuckTeam, icingHasToBeWarned);
                WarnIcing(false, closestPlayerToPuckTeam);
                ResetIcings(true);
            }
            else {
                // The defending team wins the race or no one does, the icing is called.
                PlayerTeam icingTeam;
                if (closestPlayerToPuckTeam != PlayerTeam.None)
                    icingTeam = TeamFunc.GetOtherTeam(closestPlayerToPuckTeam);
                else if (isBlueTeamIcing)
                    icingTeam = PlayerTeam.Blue;
                else
                    icingTeam = PlayerTeam.Red;

                LogDeferredIcingDecision(icingTeam, "called", isPhysicsUpdate, puck);
                WarnNewIcing(icingTeam, icingHasToBeWarned);
                CallIcing(icingTeam);
            }

            return true;
        }

        /// <summary>
        /// Function that returns the position of the puck used to measure the distance of the skaters to the puck for the deferred icing race.
        /// The skaters are going towards where the puck will be and not where it is, so the position is moved in the direction the puck is going,
        /// by the distance it travels in the prediction time at its current speed (see IcingConfig). The height of the puck is not predicted.
        /// The puck cannot go through the boards, so the position is kept inside the limits of the rink.
        /// </summary>
        /// <param name="puck">Puck, puck that was iced.</param>
        /// <returns>Vector3, predicted position of the puck. Current position of the puck if the prediction is turned off.</returns>
        private static Vector3 GetPredictedPuckPositionForIcing(Puck puck) {
            Vector3 puckPosition = puck.Rigidbody.transform.position;

            // Like the other icing times, the prediction time follows the scale of the arena, since the skaters are closer to the puck in a smaller arena.
            float predictionTime = (ServerConfig.Icing.DeferredPuckPredictionTime * _arenaScaleZ) / 1000f;
            if (predictionTime <= 0)
                return puckPosition;

            Vector3 puckVelocity = puck.Rigidbody.linearVelocity;
            Vector3 predictedPuckPosition = new Vector3(puckPosition.x + (puckVelocity.x * predictionTime), puckPosition.y, puckPosition.z + (puckVelocity.z * predictionTime));

            return PenaltyModule.ClampInsideOfBounds(predictedPuckPosition);
        }

        /// <summary>
        /// Method that waves off the icing of a team if a skater of the defending team is avoiding the puck on purpose.
        /// The puck is avoided when the same defending skater stays close enough to touch it, without touching it, for long enough (see IcingConfig).
        /// Only the time where the puck is slow and low enough to be touched counts.
        /// It applies as soon as an icing is possible (puck on its way down the ice) and while it is active, so the icing never becomes active or gets called.
        /// Any touch on the puck resets the icings, so the time only adds up while the puck is not being touched.
        /// It runs in the physics update before the touch and deferred icing logic, so both types of icing are waved off the same way.
        /// </summary>
        /// <param name="team">PlayerTeam, team of the icing.</param>
        /// <param name="puck">Puck, puck that was iced.</param>
        private static void WaveOffAvoidedIcing(PlayerTeam team, Puck puck) {
            IcingObject icingObj = _isIcingPossible[team];

            if (!ServerConfig.Icing.AvoidedPuckWaveOff || icingObj.Watch == null || !IsIcingEnabled(team) || !puck || !puck.Rigidbody)
                return;

            // An icing that is not active and has run out of time cannot become active anymore, so there is nothing to wave off.
            if (!_isIcingActive[team] && icingObj.Watch.ElapsedMilliseconds >= (ServerConfig.Icing.MaxPossibleTime[icingObj.PuckZone] * _arenaScaleZ) * icingObj.Delta)
                return;

            Dictionary<string, Stopwatch> puckInReachWatches = icingObj.PuckInReachWatches;

            // If this did not run for a while (game paused, etc.), the time that passed must not count as time spent avoiding the puck.
            if (icingObj.LastPuckInReachCheckWatch.ElapsedMilliseconds > ServerConfig.Icing.AvoidedPuckMaxCheckGap)
                puckInReachWatches.Clear();
            icingObj.LastPuckInReachCheckWatch.Restart();

            Vector3 puckPosition = puck.Rigidbody.transform.position;
            PlayerTeam defendingTeam = TeamFunc.GetOtherTeam(team);
            List<string> playersInReachSteamId = new List<string>();
            string avoidingPlayerSteamId = null;
            long avoidingTime = 0;

            // A puck that is too high or too fast cannot be touched easily, so no one is avoiding it.
            if (puckPosition.y < ServerConfig.Icing.AvoidedPuckMaxHeight + ArenaOffsetY && puck.Speed <= ServerConfig.Icing.AvoidedPuckMaxSpeed) {
                foreach (Player player in PlayerRegistry.GetPlayers()) {
                    if (!Codebase.PlayerFunc.IsPlayerPlaying(player) || !player.PlayerBody || player.Team != defendingTeam || Codebase.PlayerFunc.IsGoalie(player))
                        continue;

                    Vector3 playerPosition = player.PlayerBody.transform.position;
                    if (SystemFunc.GetDistance(puckPosition.x, puckPosition.z, playerPosition.x, playerPosition.z) > ServerConfig.Icing.AvoidedPuckMaxDistance)
                        continue;

                    string playerSteamId = player.SteamId.ToString();
                    playersInReachSteamId.Add(playerSteamId);

                    if (!puckInReachWatches.TryGetValue(playerSteamId, out Stopwatch puckInReachWatch)) {
                        puckInReachWatch = new Stopwatch();
                        puckInReachWatch.Start();
                        puckInReachWatches.Add(playerSteamId, puckInReachWatch);
                    }

                    if (puckInReachWatch.ElapsedMilliseconds >= ServerConfig.Icing.AvoidedPuckMaxTime && puckInReachWatch.ElapsedMilliseconds >= avoidingTime) {
                        avoidingPlayerSteamId = playerSteamId;
                        avoidingTime = puckInReachWatch.ElapsedMilliseconds;
                    }
                }
            }

            // The time has to be spent near the puck in one go, so a skater that is not close enough anymore starts over.
            foreach (string playerSteamId in new List<string>(puckInReachWatches.Keys)) {
                if (!playersInReachSteamId.Contains(playerSteamId))
                    puckInReachWatches.Remove(playerSteamId);
            }

            if (avoidingPlayerSteamId == null)
                return;

            bool wasActive = _isIcingActive[team];
            Logging.Log($"Icing {team} team waved off ({(wasActive ? "active" : "not active yet")}), player {avoidingPlayerSteamId} avoided the puck for {avoidingTime} ms.", ServerConfig);

            if (wasActive)
                WarnIcing(false, team);
            ResetIcing(team, true);
        }

        /// <summary>
        /// Function that notes why the deferred icing logic did not decide an icing, when it ran in the physics update. Used for the logs.
        /// </summary>
        /// <param name="isPhysicsUpdate">Bool, true if the deferred icing logic ran in the physics update.</param>
        /// <param name="reason">String, reason why the icing was not decided.</param>
        /// <returns>Bool, always false (the icing has not been decided).</returns>
        private static bool DeferredIcingIsUndecided(bool isPhysicsUpdate, string reason) {
            if (isPhysicsUpdate) {
                _deferredIcingUndecidedCount++;
                _deferredIcingUndecidedReason = reason;
            }

            return false;
        }

        /// <summary>
        /// Method that logs an icing decided by the deferred icing logic.
        /// The physics update should decide it before any touch does, so the state is always logged if a touch is what triggered the decision.
        /// </summary>
        /// <param name="team">PlayerTeam, team of the icing.</param>
        /// <param name="decision">String, decision that was taken.</param>
        /// <param name="isPhysicsUpdate">Bool, true if the deferred icing logic ran in the physics update.</param>
        /// <param name="puck">Puck, puck that was iced.</param>
        private static void LogDeferredIcingDecision(PlayerTeam team, string decision, bool isPhysicsUpdate, Puck puck) {
            if (isPhysicsUpdate)
                Logging.Log($"Icing {team} team {decision} by the deferred icing logic (physics update).", ServerConfig);
            else
                Logging.Log($"Icing {team} team {decision} by the deferred icing logic on a touch. {GetIcingStateForLogs(team, puck)}", ServerConfig, true);
        }

        /// <summary>
        /// Function that describes the state of an active icing for the logs, to be able to tell why a touch decided it before the physics update did.
        /// </summary>
        /// <param name="team">PlayerTeam, team of the icing.</param>
        /// <param name="puck">Puck, puck that was iced.</param>
        /// <returns>String, state of the icing.</returns>
        private static string GetIcingStateForLogs(PlayerTeam team, Puck puck) {
            try {
                List<string> players = new List<string>();
                foreach (Player player in PlayerRegistry.GetPlayers()) {
                    if (!player || !player.PlayerBody)
                        continue;

                    players.Add($"{player.Team} {player.Role} z {player.PlayerBody.transform.position.z.ToString("0.0", CultureInfo.InvariantCulture)}{(Codebase.PlayerFunc.IsPlayerPlaying(player) ? "" : " (not playing)")}");
                }

                string puckState = "none";
                if (puck && puck.Rigidbody) {
                    Vector3 predictedPuckPosition = GetPredictedPuckPositionForIcing(puck);
                    puckState = $"z {puck.Rigidbody.transform.position.z.ToString("0.00", CultureInfo.InvariantCulture)}, zone {_puckZone}, " +
                        $"predicted x {predictedPuckPosition.x.ToString("0.00", CultureInfo.InvariantCulture)} z {predictedPuckPosition.z.ToString("0.00", CultureInfo.InvariantCulture)}";
                }

                DateTime activeSince = _icingActiveSince[team];
                string activeTime = "an unknown time";
                if (activeSince != DateTime.MinValue)
                    activeTime = $"{(long)(DateTime.UtcNow - activeSince).TotalMilliseconds} ms";

                return $"Icing active for {activeTime}. " +
                    $"Since then, the deferred icing logic ran {_deferredIcingUndecidedCount} times in the physics update without deciding (last reason : {_deferredIcingUndecidedReason}). " +
                    $"Puck : {puckState}. Hashmarks : Blue z {ZoneFunc.ICE_Z_POSITIONS[IceElement.BlueTeam_HashMarks].Start.ToString("0.0", CultureInfo.InvariantCulture)}, Red z {ZoneFunc.ICE_Z_POSITIONS[IceElement.RedTeam_HashMarks].End.ToString("0.0", CultureInfo.InvariantCulture)}. " +
                    $"Players : {string.Join(", ", players)}.";
            }
            catch (Exception ex) {
                return $"The state of the icing could not be read. {ex.Message}";
            }
        }

        /// <summary>
        /// Method that sends the warning of an icing that became active during the current physics update, if it has not been sent yet.
        /// Used when the icing is called or called off on the same frame, so the warning is still sent before the call.
        /// </summary>
        /// <param name="team">PlayerTeam, team of the icing.</param>
        /// <param name="icingHasToBeWarned">Dictionary of PlayerTeam and nullable bool, icing warnings waiting to be sent at the end of the physics update. Null if not called from the physics update.</param>
        private static void WarnNewIcing(PlayerTeam team, Dictionary<PlayerTeam, bool?> icingHasToBeWarned) {
            if (icingHasToBeWarned == null)
                return;

            if (icingHasToBeWarned[team] == true)
                WarnIcing(true, team);

            icingHasToBeWarned[team] = null;
        }

        private static void ResetIcingCallback(object stateInfo) {
            PlayerTeam team = (PlayerTeam)stateInfo;
            _isIcingPossible[team] = new IcingObject();
        }

        private static void ResetHighStickCallback(object stateInfo) {
            PlayerTeam team = (PlayerTeam)stateInfo;
            if (!_isHighStickActive[team].IsActive)
                return;

            if (_isHighStickActive[team].AboveShoulders)
                _callHighStickNextFrame[team] = true;

            _isHighStickActive[team] = new HighStickObject();
            _isHighStickActiveTimers[team].Change(Timeout.Infinite, Timeout.Infinite);
        }

        private static void ResetInt() {
            foreach (PlayerTeam key in new List<PlayerTeam>(_goalieIntTimer.Keys))
                _goalieIntTimer[key] = null;

            foreach (PlayerTeam key in new List<PlayerTeam>(_goalieIntFirstPushTimer.Keys))
                _goalieIntFirstPushTimer[key] = null;

            _lastForceOnPlayer = 0;
            _lastForceOnPlayerPlayerSteamId = "";
        }

        /// <summary>
        /// Method that removes the offside state of a player and calls off the offside warning of his team if he was the only one offside.
        /// </summary>
        /// <param name="playerSteamId">String, Steam Id of the player.</param>
        private static void RemovePlayerOffside(string playerSteamId) {
            if (string.IsNullOrEmpty(playerSteamId) || !_isOffside.TryGetValue(playerSteamId, out OffsideObject offsideValue))
                return;

            _isOffside.Remove(playerSteamId);

            // Remove offside warning.
            if (offsideValue != null && offsideValue.IsOffside && !IsOffside(offsideValue.Team))
                WarnOffside(false, offsideValue.Team);
        }

        private static void ResetOffsides() {
            _isOffside.Clear();
        }

        private static void ResetHighSticks() {
            foreach (PlayerTeam key in new List<PlayerTeam>(_isHighStickActiveTimers.Keys))
                _isHighStickActiveTimers[key].Change(Timeout.Infinite, Timeout.Infinite);

            foreach (PlayerTeam key in new List<PlayerTeam>(_isHighStickActive.Keys))
                _isHighStickActive[key] = new HighStickObject();

            foreach (PlayerTeam key in new List<PlayerTeam>(_callHighStickNextFrame.Keys))
                _callHighStickNextFrame[key] = false;

            _noHighStickFrames.Clear();
        }

        internal static void DoFaceoff(string dataName = "", string dataStr = "", int millisecondsPauseMin = 3200, int millisecondsPauseMax = 5600, bool clearViolations = true,
            bool setRemainingPeriodTick = true, bool startOfPowerplay = false, bool playMusic = true, string signalLabel = "") {
            if (Paused)
                return;

            if (clearViolations)
                _puckValidator?.ClearViolations();

            ResetIcings(true);
            ResetHighSticks();

            NetworkCommunication.SendDataToAll(SoundsSystem.PLAY_SOUND, SoundsSystem.FormatSoundStrForCommunication(SoundsSystem.WHISTLE),
                Codebase.Constants.SOUNDS_FROM_SERVER_TO_CLIENT, ServerConfig);

            if (!string.IsNullOrEmpty(dataName) && !string.IsNullOrEmpty(dataStr)) {
                NetworkCommunication.SendDataToAll(RefSignals.STOP_SIGNAL, RefSignals.ALL, Constants.FROM_SERVER_TO_CLIENT, ServerConfig);
                if (!string.IsNullOrEmpty(signalLabel)) {
                    NetworkCommunication.SendDataToAll(RefSignals.GetSignalLabelConstant(dataName == RefSignals.SHOW_SIGNAL_BLUE ? PlayerTeam.Blue : PlayerTeam.Red),
                        RefSignals.FormatSignalLabel(dataStr, signalLabel), Constants.FROM_SERVER_TO_CLIENT, ServerConfig);
                }
                SendRefSignal(dataName, dataStr);
            }

            try {
                if (playMusic) {
                    string musicToPlay;
                    if (startOfPowerplay)
                        musicToPlay = SoundsSystem.POWERPLAY_MUSIC;
                    else
                        musicToPlay = SoundsSystem.FACEOFF_MUSIC;

                    ModEvents.TriggerEvent(Codebase.Constants.SOUNDS_MOD_NAME, new Dictionary<string, object> { { SoundsSystem.PLAY_SOUND, musicToPlay } });
                    if (!NetworkCommunication.GetDataNamesToIgnore().Contains(SoundsSystem.PLAY_SOUND))
                        Logging.Log($"Sent data \"{SoundsSystem.PLAY_SOUND}\" ({musicToPlay}) to {Codebase.Constants.SOUNDS_MOD_NAME}.", ServerConfig);
                }
            }
            catch (Exception ex) {
                Logging.LogError(ex.ToString(), ServerConfig);
            }

            if (setRemainingPeriodTick)
                _periodTickRemaining = Managers.Game.Tick;

            if (ServerConfig.LogPhaseChangeAndStoppage)
                Logging.Log($"Time remaining : {_periodTickRemaining}, stoppage on, reason ruleset_faceoff, B {Managers.Game.BlueScore} - R {Managers.Game.RedScore}, P{Managers.Game.Period}", ServerConfig);

            PauseGame();

            if (millisecondsPauseMin != int.MaxValue && millisecondsPauseMax != int.MaxValue) {
                _ = Task.Run(async () => {
                    await Task.Delay(new System.Random().Next(millisecondsPauseMin, millisecondsPauseMax + 1));
                    _doFaceoff = true;
                });
            }
        }

        /// <summary>
        /// Method that creates the faceoff puck validator, used for automatic and referee called faceoff violations.
        /// </summary>
        private static void CreatePuckValidator() {
            GameObject puckValidatorObj = new GameObject("FaceOffPuckValidator");
            _puckValidator = puckValidatorObj.AddComponent<FaceOffPuckValidator>();
            UnityEngine.Object.DontDestroyOnLoad(puckValidatorObj);
        }

        private static void PostDoFaceoff() {
            _doFaceoff = false;

            UnpauseGame(Managers.Game.Phase);
            if (Managers.Game.Phase != GamePhase.Play)
                return;

            ChangedPhase = true;
            Managers.Game.Server_SetGameState(GamePhase.FaceOff, FaceoffDuration);

            if (ServerConfig.Faceoff.ResetPlayersOnFaceoff) {
                foreach (Player player in Codebase.PlayerFunc.GetSpawnedPlayers()) {
                    player.PlayerBody.Server_SetStamina(1f);
                    player.PlayerBody.Server_StandUp();
                    player.PlayerBody.Server_SetSpeed(0);
                }
            }
        }

        internal static DateTime GetOffsideLongestTime(PlayerTeam team) {
            if (!IsOffsideEnabled(team))
                return DateTime.MaxValue;

            var query = _isOffside.Where(x => x.Value.Team == team && x.Value.IsOffside);

            if (!query.Any())
                return DateTime.MaxValue;

            return query.Min(x => x.Value.Time);
        }

        internal static bool IsOffside(PlayerTeam team) {
            if (!IsOffsideEnabled(team))
                return false;

            return _isOffside.Where(x => x.Value.Team == team).Any(x => x.Value.IsOffside);
        }

        private static bool IsOffsideEnabled(PlayerTeam team) {
            if (team == PlayerTeam.Blue)
                return ServerConfig.Offside.BlueTeam;
            else
                return ServerConfig.Offside.RedTeam;
        }

        private static bool IsHighStick(PlayerTeam team, bool forGoal = false) {
            if (!IsHighStickEnabled(team))
                return false;

            if (!_isHighStickActive[team].IsActive)
                return false;

            if (!forGoal && !_isHighStickActive[team].AboveShoulders)
                return false;

            return true;
        }

        private static bool IsHighStickEnabled(PlayerTeam team) {
            if (team == PlayerTeam.Blue)
                return ServerConfig.HighStick.BlueTeam;
            else
                return ServerConfig.HighStick.RedTeam;
        }

        private static bool IsHandPassEnabled(PlayerTeam team) {
            if (team == PlayerTeam.Blue)
                return ServerConfig.HighStick.HandPassBlueTeam;
            else
                return ServerConfig.HighStick.HandPassRedTeam;
        }

        private static bool IsIcing(PlayerTeam team) {
            if (!IsIcingEnabled(team))
                return false;

            return _isIcingActive[team];
        }

        private static bool IsIcingEnabled(PlayerTeam team) {
            if (team == PlayerTeam.Blue) {
                if (PenaltyModule.PenalizedPlayersInBoxCountBlueTeam > PenaltyModule.PenalizedPlayersInBoxCountRedTeam)
                    return false;
                return ServerConfig.Icing.BlueTeam;
            }
            else {
                if (PenaltyModule.PenalizedPlayersInBoxCountRedTeam > PenaltyModule.PenalizedPlayersInBoxCountBlueTeam)
                    return false;
                return ServerConfig.Icing.RedTeam;
            }
        }

        private static bool IsIcingPossible(Puck puck, PlayerTeam team, bool checkPossibleTime = true) {
            IcingObject icingObj = _isIcingPossible[team];

            if (!IsIcingEnabled(team)
                || icingObj.Watch == null
                || !puck
                || !puck.Rigidbody)
                return false;

            PlayerTeam otherTeam = TeamFunc.GetOtherTeam(team);

            if ((ServerConfig.Icing.SkaterBehindHashmarksCancelsIcing && icingObj.AnySkaterBehindHashmarks) ||
                (ServerConfig.Icing.GoalieOutOfCreaseCancelsIcing && !IsGoalieInHisCrease(otherTeam))) {
                ResetIcing(team);
                return false;
            }

            if (!checkPossibleTime)
                return true;
            else {
                // The time limit comes from the zone where the puck left the stick, kept in the icing itself.
                // It must not follow the zone of the last touch : a touch behind the goal line would raise the limit and bring back an icing that had already run out of time.
                float maxPossibleTime = (ServerConfig.Icing.MaxPossibleTime[icingObj.PuckZone] * _arenaScaleZ) * icingObj.Delta;

                if (!icingObj.DeltaHasBeenChecked && ++icingObj.FrameCheck > ((float)Managers.Server.ServerConfig.tickRate)) {
                    icingObj.DeltaHasBeenChecked = true;

                    List<Codebase.Zone> otherTeamZones = ZoneFunc.GetTeamZones(otherTeam, true);
                    List<string> otherTeamPlayersSteamId = _playersZone.Where(x => x.Value.Team == otherTeam && x.Value.Zone == otherTeamZones[0]).Select(x => x.Key).ToList();

                    if (otherTeamPlayersSteamId.Count != 0 && puck.Rigidbody.transform.position.y < ServerConfig.Icing.DeferredMaxHeight + ArenaOffsetY && puck.Speed < puck.MaxSpeed / 1.6f) {
                        foreach (string playerSteamId in otherTeamPlayersSteamId) {
                            Player player = PlayerRegistry.GetPlayerBySteamId(playerSteamId);
                            if (player == null || !player || !player.IsCharacterSpawned)
                                continue;

                            float maxPossibleTimeLimit = ((float)((SystemFunc.GetDistance(puck.Rigidbody.transform.position.x, puck.Rigidbody.transform.position.z, player.PlayerBody.transform.position.x, player.PlayerBody.transform.position.z) * (ServerConfig.Icing.DeferredMaxPossibleTimeMultiplicator * _arenaScaleZ)) + (ServerConfig.Icing.DeferredMaxPossibleTimeAddition * _arenaScaleZ))) - (Math.Abs(player.PlayerBody.transform.position.z) * (ServerConfig.Icing.DeferredMaxPossibleTimeDistanceDelta * _arenaScaleZ));

                            // A player with more stamina can get to the puck faster, so his limit is lower. Half stamina leaves the limit as is.
                            maxPossibleTimeLimit *= 1f + ((0.5f - Mathf.Clamp01(player.PlayerBody.Stamina)) * 2f * ServerConfig.Icing.DeferredMaxPossibleTimeStaminaDelta);

                            if (maxPossibleTime >= maxPossibleTimeLimit) {
                                _isIcingPossible[team] = new IcingObject();
                                return false;
                            }
                        }
                    }
                }

                if (icingObj.Watch.ElapsedMilliseconds < maxPossibleTime)
                    return true;
            }

            return false;
        }

        private static bool IsGoalieInt(PlayerTeam team) {
            if (!IsGoalieIntEnabled(team))
                return false;

            Stopwatch watch = _goalieIntTimer[team];
            if (watch == null)
                return false;

            if (watch.ElapsedMilliseconds >= ServerConfig.GInt.PushNoGoalMilliseconds)
                return false;

            // If the goal is scored right after the first push on the goalie, the push couldn't have affected the play, so the goal counts.
            Stopwatch firstPushWatch = _goalieIntFirstPushTimer[team];
            if (firstPushWatch != null && firstPushWatch.ElapsedMilliseconds < ServerConfig.GInt.PushGoalGraceMilliseconds)
                return false;

            return true;
        }

        private static bool IsGoalieIntEnabled(PlayerTeam team) {
            if (team == PlayerTeam.Blue)
                return ServerConfig.GInt.BlueTeam;
            else
                return ServerConfig.GInt.RedTeam;
        }

        private static bool IsGoalieInHisCrease(PlayerTeam team) {
            Player goalie = PlayerRegistry.GetPlayersByTeam(team).Where(x => Codebase.PlayerFunc.IsPlayerPlaying(x) && Codebase.PlayerFunc.IsGoalie(x)).FirstOrDefault();
            if (goalie == null || !goalie)
                return true;

            return IsGoalieInHisCrease(goalie);
        }

        private static bool IsGoalieInHisCrease(Player goalie) {
            double startX, endX, startZ, endZ;
            if (goalie.Team == PlayerTeam.Blue) {
                (startX, endX) = ZoneFunc.ICE_X_POSITIONS[IceElement.BlueTeam_BluePaint];
                (startZ, endZ) = ZoneFunc.ICE_Z_POSITIONS[IceElement.BlueTeam_BluePaint];
            }
            else {
                (startX, endX) = ZoneFunc.ICE_X_POSITIONS[IceElement.RedTeam_BluePaint];
                (startZ, endZ) = ZoneFunc.ICE_Z_POSITIONS[IceElement.RedTeam_BluePaint];
            }

            bool goalieIsInHisCrease = true;
            float adjustedGoalieRadius = ServerConfig.GInt.GoalieRadius;
            if (goalie.PlayerBody.Rigidbody.transform.position.x + adjustedGoalieRadius < startX ||
                goalie.PlayerBody.Rigidbody.transform.position.x - adjustedGoalieRadius > endX ||
                goalie.PlayerBody.Rigidbody.transform.position.z + adjustedGoalieRadius < startZ ||
                goalie.PlayerBody.Rigidbody.transform.position.z - adjustedGoalieRadius > endZ) {
                goalieIsInHisCrease = false;
            }

            return goalieIsInHisCrease;
        }

        /// <summary>
        /// Function that returns true if the game has a player of the scoring team to give the goal to.
        /// </summary>
        /// <param name="gameMode">Object, game mode that received the goal.</param>
        /// <param name="puck">Puck, puck that entered the goal.</param>
        /// <param name="byTeam">PlayerTeam, team that scored.</param>
        /// <returns>Bool, true if the goal is credited to a player of the scoring team (false for an own goal).</returns>
        private static bool HasGoalCredits(object gameMode, Puck puck, PlayerTeam byTeam) {
            PuckStatistics puckStatistics = GameModeFunc.GetPuckStatistics(gameMode);
            if (puckStatistics != null && puck)
                return puckStatistics.GetGoalCredits(puck, byTeam).Count != 0;

            return GameModeFunc.FindPlayerBySteamId(_lastPlayerOnPuckTipIncludedSteamId[byTeam]) != null;
        }

        /// <summary>
        /// Method that removes the goal and assists credits of a team for a puck.
        /// </summary>
        /// <param name="team">PlayerTeam, team that loses its credits.</param>
        /// <param name="puck">Puck, puck to remove the credits from. Null to use the puck of the game.</param>
        private static void ResetGoalAndAssistAttribution(PlayerTeam team, Puck puck = null) {
            try {
                if (puck == null) {
                    puck = PuckRegistry.GetPuck();
                    if (!puck)
                        return;
                }

                if (!GameModeFunc.RemoveGoalCredits(puck, team) && !_goalCreditsErrorLogged) {
                    _goalCreditsErrorLogged = true;
                    Logging.LogError($"The goal credits of the game mode were not found in {nameof(ResetGoalAndAssistAttribution)}.", ServerConfig);
                }
            }
            catch (Exception ex) {
                Logging.LogError($"Error in {nameof(ResetGoalAndAssistAttribution)}.\n{ex}", ServerConfig);
            }
        }

        private static void IcingStaminaDrain() {
            if (_lastStoppageReason != Rule.Icing || (!ServerConfig.Icing.StaminaDrain && !ServerConfig.Icing.StaminaDrainGoalie))
                return;

            PlayerTeam icingTeam;
            if (_lastIcing[PlayerTeam.Red] - _lastIcing[PlayerTeam.Blue] < 0) // Red team has the last icing.
                icingTeam = PlayerTeam.Red;
            else
                icingTeam = PlayerTeam.Blue;

            float staminaDrainDivisionAmount = ServerConfig.Icing.StaminaDrainDivisionAmount;
            if (ServerConfig.Icing.StaminaDrainDivisionAmount - ServerConfig.Icing.StaminaDrainDivisionAmountPenaltyDelta > 1f) {
                for (int i = 0; i < _icingStaminaDrainPenaltyAmount[icingTeam]; i++)
                    staminaDrainDivisionAmount *= ServerConfig.Icing.StaminaDrainDivisionAmount - ServerConfig.Icing.StaminaDrainDivisionAmountPenaltyDelta;
            }

            foreach (Player player in PlayerRegistry.GetPlayersByTeam(icingTeam)) {
                if (!Codebase.PlayerFunc.IsPlayerPlaying(player))
                    continue;

                if (Codebase.PlayerFunc.IsGoalie(player)) {
                    if (!ServerConfig.Icing.StaminaDrainGoalie)
                        continue;

                    float staminaDrainDivisionAmountGoalie = ServerConfig.Icing.StaminaDrainDivisionAmountGoalie;
                    if (ServerConfig.Icing.StaminaDrainDivisionAmountGoalie - ServerConfig.Icing.StaminaDrainDivisionAmountPenaltyDeltaGoalie > 1f) {
                        for (int i = 0; i < _icingStaminaDrainPenaltyAmount[icingTeam]; i++)
                            staminaDrainDivisionAmountGoalie *= ServerConfig.Icing.StaminaDrainDivisionAmountGoalie - ServerConfig.Icing.StaminaDrainDivisionAmountPenaltyDeltaGoalie;
                    }

                    player.PlayerBody.Server_SetStamina(1f / staminaDrainDivisionAmountGoalie);

                    if (!ServerConfig.Icing.StaminaDrain)
                        break;
                }
                else if (ServerConfig.Icing.StaminaDrain)
                    player.PlayerBody.Server_SetStamina(1f / staminaDrainDivisionAmount);
            }
        }
        #endregion

        #region Events
        public static void Event_OnRulesetTrigger(Dictionary<string, object> message) {
            string key = "";
            string value = "";
            try {
                foreach (KeyValuePair<string, object> messageKvp in message) {
                    if (string.IsNullOrEmpty(messageKvp.Key))
                        continue;

                    key = messageKvp.Key;
                    value = messageKvp.Value.ToString();

                    if (!NetworkCommunication.GetDataNamesToIgnore().Contains(key))
                        Logging.Log($"Received data {key}. Content : {value}", ServerConfig);

                    switch (key) {
                        case Codebase.Constants.PAUSE:
                            _paused = bool.Parse(value);
                            if (_paused)
                                PenaltyModule.PausePenalties();
                            else {
                                if (Managers.Game.Phase == GamePhase.Play)
                                    PenaltyModule.UnpausePenalties();
                            }
                            break;

                        case Codebase.Constants.REMOVE_ALL_PENALTIES_DATANAME:
                            if (value != "1")
                                return;

                            PenaltyModule.RemoveAllPenalties();
                            break;

                        case Codebase.Constants.LOGIC:
                            Logic = bool.Parse(value);
                            break;

                        case "dive":
                            if (Paused || Managers.Game.Phase != GamePhase.Play)
                                break;

                            // The duration is read by name and can be a string or a number, depending on how the mod that sent the event built it.
                            if (!message.TryGetValue("duration", out object durationObj) || durationObj == null || !int.TryParse(Convert.ToString(durationObj, CultureInfo.InvariantCulture), NumberStyles.Integer, CultureInfo.InvariantCulture, out int divingValue)) {
                                Logging.LogError($"Dive event received without a valid duration for {value}.", ServerConfig);
                                break;
                            }

                            DateTime now = DateTime.UtcNow;

                            DateTime getUpTime;
                            if (divingValue == int.MinValue)
                                getUpTime = now + TimeSpan.FromMilliseconds(2000d);
                            else if (divingValue == int.MaxValue)
                                getUpTime = now + TimeSpan.FromMilliseconds(60000d);
                            else
                                getUpTime = now + TimeSpan.FromMilliseconds(divingValue);

                            _dives.AddOrUpdate(value, getUpTime);

                            if (!Logic)
                                break;

                            if (divingValue != int.MinValue && _playersLastSlipDateTime.TryGetValue(value, out DateTime playerLastSlipTime) && (now - playerLastSlipTime).TotalMilliseconds < ServerConfig.Penalty.EmbellishmentMillisecondsThreshold && (now - playerLastSlipTime).TotalMilliseconds > 50 && new System.Random().Next(0, ServerConfig.Penalty.EmbellishmentChancePercInverse) == 0) {
                                Player penalizedPlayer = PlayerRegistry.GetPlayerBySteamId(value);
                                if (penalizedPlayer != null && penalizedPlayer && penalizedPlayer.IsCharacterSpawned && !Codebase.PlayerFunc.IsGoalie(penalizedPlayer)) {
                                    PenaltyModule.GivePenalty(PenaltyType.Embellishment, penalizedPlayer);

                                    if (_playersWasLastHitWithoutPuckTime.TryGetValue(value, out (string SteamId, DateTime DateTime) playerWasHitBy) && (now - playerWasHitBy.DateTime).TotalMilliseconds < ServerConfig.Penalty.RoughingMillisecondsThreshold && new System.Random().Next(0, ServerConfig.Penalty.RoughingChancePercInverse) == 0) {
                                        if (!PenaltyModule.PenalizedPlayers.TryGetValue(playerWasHitBy.SteamId, out LockList<Penalty> penaltyList) || penaltyList.Count == 0) {
                                            Player roughingPenalizedPlayer = PlayerRegistry.GetPlayerBySteamId(playerWasHitBy.SteamId);
                                            if (Codebase.PlayerFunc.IsPlayerPlaying(roughingPenalizedPlayer) && !Codebase.PlayerFunc.IsGoalie(roughingPenalizedPlayer))
                                                PenaltyModule.GivePenalty(PenaltyType.Roughing, roughingPenalizedPlayer, value);
                                        }
                                    }

                                    if (_playersWasLastChargedTime.TryGetValue(value, out (string SteamId, DateTime DateTime) playerWasChargedBy) && (now - playerWasChargedBy.DateTime).TotalMilliseconds < ServerConfig.Penalty.RoughingMillisecondsThreshold && new System.Random().Next(0, ServerConfig.Penalty.RoughingChancePercInverse) == 0) {
                                        if (!PenaltyModule.PenalizedPlayers.TryGetValue(playerWasChargedBy.SteamId, out LockList<Penalty> penaltyList) || penaltyList.Count == 0) {
                                            Player roughingPenalizedPlayer = PlayerRegistry.GetPlayerBySteamId(playerWasChargedBy.SteamId);
                                            if (Codebase.PlayerFunc.IsPlayerPlaying(roughingPenalizedPlayer) && !Codebase.PlayerFunc.IsGoalie(roughingPenalizedPlayer))
                                                PenaltyModule.GivePenalty(PenaltyType.Roughing, roughingPenalizedPlayer, value);
                                        }
                                    }
                                }
                            }

                            break;

                        case Codebase.Constants.GIVE_PENALTY_DATANAME: // SERVER-SIDE : Give a penalty requested by another mod.
                            if (!message.TryGetValue(Codebase.Constants.PENALTY_TYPE_DATANAME, out object penaltyTypeObj) || penaltyTypeObj == null)
                                break;

                            if (!Enum.TryParse(penaltyTypeObj.ToString(), true, out PenaltyType eventPenaltyType) || !Enum.IsDefined(typeof(PenaltyType), eventPenaltyType)) {
                                Logging.LogError($"Unknown penalty type \"{penaltyTypeObj}\" received in {nameof(Event_OnRulesetTrigger)}.", ServerConfig);
                                break;
                            }

                            string eventReceivingPlayerSteamId = "";
                            if (message.TryGetValue(Codebase.Constants.PENALTY_RECEIVING_PLAYER_DATANAME, out object receivingPlayerObj) && receivingPlayerObj != null)
                                eventReceivingPlayerSteamId = receivingPlayerObj.ToString();

                            Player eventPenalizedPlayer = PlayerRegistry.GetPlayerBySteamId(value);
                            if (eventPenalizedPlayer == null || !eventPenalizedPlayer)
                                break;

                            bool penaltyGiven = PenaltyModule.GivePenalty(eventPenaltyType, eventPenalizedPlayer, eventReceivingPlayerSteamId);
                            Logging.Log($"Penalty {eventPenaltyType} for {value} requested by another mod. Given : {penaltyGiven}.", ServerConfig);
                            break;

                        case Codebase.Constants.INSTANT_FACEOFF:
                            NextFaceoffSpot = (FaceoffSpot)ushort.Parse(value);
                            DoFaceoff("", "", 0, 0, false);
                            break;
                    }
                }
            }
            catch (Exception ex) {
                Logging.LogError($"Error in {nameof(Event_OnRulesetTrigger)}.\nKey : \"{key}\", Value : \"{value}\".\n{ex}", ServerConfig);
            }
        }

        /// <summary>
        /// Method called when a scene has being loaded by Unity.
        /// Used to load assets.
        /// </summary>
        /// <param name="message">Dictionary of string and object, content of the event.</param>
        public static void Event_OnSceneLoaded(SceneLoaded message) {
            try {
                // If this is the server, do not use the patch.
                if (ServerFunc.IsDedicatedServer())
                    return;

                RefUIController.OnSceneLoaded(message.Scene);

                if (!SystemFunc.IsLevelScene(message.Scene))
                    return;

                LoadAssets();
            }
            catch (Exception ex) {
                Logging.LogError($"Error in {nameof(Event_OnSceneLoaded)}.\n{ex}", ClientConfig);
            }
        }

        /// <summary>
        /// Method called when the client has stopped on the client-side.
        /// Used to reset the config so that it doesn't carry over between servers.
        /// </summary>
        /// <param name="message">Dictionary of string and object, content of the event.</param>
        public static void Event_OnClientStopped(ClientStopped message) {
            if (NetworkManager.Singleton == null || ServerFunc.IsDedicatedServer())
                return;

            try {
                ServerConfig = new Configs.ServerConfig();
                ServerConfigBackup = null;

                _serverHasResponded = false;
                _askServerForStartupDataCount = 0;
                _clientPenalizedPlayersSteamId.Clear();

                if (_refSignalsBlueTeam == null && _refSignalsRedTeam == null)
                    return;

                if (_refSignalsBlueTeam != null) {
                    _refSignalsBlueTeam.StopAllSignals();
                    _refSignalsBlueTeam.DestroyGameObjects();
                    _refSignalsBlueTeam = null;
                }

                if (_refSignalsRedTeam != null) {
                    _refSignalsRedTeam.StopAllSignals();
                    _refSignalsRedTeam.DestroyGameObjects();
                    _refSignalsRedTeam = null;
                }

                PenLabelUI.Dispose();
            }
            catch (Exception ex) {
                Logging.LogError($"Error in {nameof(Event_OnClientStopped)}.\n{ex}", ClientConfig);
            }
        }

        /// <summary>
        /// Method called when a player sprinting status has changed on the server-side.
        /// </summary>
        /// <param name="message">Dictionary of string and object, content of the event.</param>
        public static void Event_Everyone_OnPlayerBodyIsSprintingChanged(PlayerBodyIsSprintingChanged message) {
            if (NetworkManager.Singleton == null || !ServerFunc.IsDedicatedServer())
                return;

            try {
                bool oldIsSprinting = message.OldIsSprinting;
                bool newIsSprinting = message.NewIsSprinting;

                if (oldIsSprinting == newIsSprinting)
                    return;

                PlayerBody playerBody = message.PlayerBody;
                if (playerBody == null || !playerBody || !Codebase.PlayerFunc.IsPlayerPlaying(playerBody.Player))
                    return;

                string playerSteamId = playerBody.Player.SteamId;
                if (string.IsNullOrEmpty(playerSteamId))
                    return;

                DateTime now = DateTime.UtcNow;

                if (!_playersLastSprintTime.TryGetValue(playerSteamId, out var lastSprint) || (!oldIsSprinting && newIsSprinting && (now - lastSprint.LastSprintTime).TotalMilliseconds > ServerConfig.Penalty.ChargingLastSprintTimeThreshold)) {
                    _playersLastSprintTime.AddOrUpdate(playerSteamId, new PlayerSprint {
                        LastSprintTime = now,
                        TotalSprintTime = 0,
                        IsSprinting = newIsSprinting,
                    });
                }
                else {
                    _playersLastSprintTime.AddOrUpdate(playerSteamId, new PlayerSprint {
                        LastSprintTime = now,
                        TotalSprintTime = lastSprint.TotalSprintTime,
                        IsSprinting = newIsSprinting,
                    });
                }

            }
            catch (Exception ex) {
                Logging.LogError($"Error in {nameof(Event_Everyone_OnPlayerBodyIsSprintingChanged)}.\n{ex}", ClientConfig);
            }
        }

        public static void Event_Server_OnPlayerRequestTeam(PlayerTeamChangeRequested message) {
            try {
                Player player = message.Player;
                if (player && message.Team != PlayerTeam.Spectator)
                    RefVote.RemoveRef(player.SteamId);
            }
            catch (Exception ex) {
                Logging.LogError($"Error in {nameof(Event_Server_OnPlayerRequestTeam)}.\n{ex}", ServerConfig);
            }
        }

        /// <summary>
        /// Method called when a player changes position.
        /// Used to remove the offside state of the player, since he is not on the ice at the same place anymore.
        /// </summary>
        /// <param name="message">PlayerPositionChanged, content of the event.</param>
        public static void Event_Server_OnPlayerPositionChanged(PlayerPositionChanged message) {
            try {
                if (message.Player)
                    RemovePlayerOffside(message.Player.SteamId);
            }
            catch (Exception ex) {
                Logging.LogError($"Error in {nameof(Event_Server_OnPlayerPositionChanged)}.\n{ex}", ServerConfig);
            }
        }

        /// <summary>
        /// Method called when a player changes their state.
        /// Used to set a link between steamIds and clientIds.
        /// </summary>
        /// <param name="message">Dictionary of string and object, content of the event.</param>
        public static void Event_Everyone_OnPlayerGameStateChanged(PlayerGameStateChanged message) { // TODO : Optimize by using another function that gets called less often.
            // A player that changes team, role or phase (position select, spectate, etc.) during play is not on the ice for his old team anymore,
            // so his offside state is removed. It is computed again when the player is back on the ice.
            try {
                if (message.Player && (message.OldGameState.Team != message.NewGameState.Team || message.OldGameState.Role != message.NewGameState.Role ||
                    message.OldGameState.Phase != message.NewGameState.Phase))
                    RemovePlayerOffside(message.Player.SteamId);
            }
            catch (Exception ex) {
                Logging.LogError($"Error in {nameof(Event_Everyone_OnPlayerGameStateChanged)} offside.\n{ex}", ServerConfig);
            }

            // Use the event to link client Ids to Steam Ids.
            Dictionary<ulong, (string SteamId, string Username)> playersInfo_ToChange = new Dictionary<ulong, (string, string)>();
            foreach (var kvp in PlayerFunc.Players_ClientId_SteamId) {
                if (!string.IsNullOrEmpty(kvp.Value))
                    continue;

                Player player = PlayerRegistry.GetPlayerByClientId(kvp.Key);
                if (!player)
                    continue;

                playersInfo_ToChange.Add(kvp.Key, (player.SteamId, player.Username));
            }

            foreach (var kvp in playersInfo_ToChange) {
                if (string.IsNullOrEmpty(kvp.Value.SteamId))
                    continue;

                PlayerFunc.Players_ClientId_SteamId[kvp.Key] = kvp.Value.SteamId;
                Logging.Log($"Added clientId {kvp.Key} linked to Steam Id {kvp.Value} ({kvp.Value.Username}).", ServerConfig);
            }
        }

        /// <summary>
        /// Method called when a client has connected (joined a server) on the server-side.
        /// Used to set server-sided stuff after the game has loaded.
        /// </summary>
        /// <param name="message">Dictionary of string and object, content of the event.</param>
        public static void Event_Everyone_OnClientConnected(ClientConnectedToServer message) {
            if (!ServerFunc.IsDedicatedServer())
                return;

            try {
                LowerBarriers(_boardWindowsDefaultHeight, _arenaScaleY, ArenaOffsetY);

                if (POSITION_ROTATION_ON_FACEOFF == null) {
                    List<PlayerPosition> playerBluePositions = new List<PlayerPosition>();
                    List<PlayerPosition> playerRedPositions = new List<PlayerPosition>();
                    foreach (PlayerPosition ppos in PlayerRegistry.GetPlayerPositions()) {
                        if (!ppos)
                            continue;

                        if (ppos.Team == PlayerTeam.Blue)
                            playerBluePositions.Add(ppos);
                        else if (ppos.Team == PlayerTeam.Red)
                            playerRedPositions.Add(ppos);
                    }

                    Dictionary<string, Quaternion> blueRotationsOnFaceoff = new Dictionary<string, Quaternion>();
                    foreach (PlayerPosition position in playerBluePositions)
                        blueRotationsOnFaceoff[position.Name] = (new Quaternion(position.transform.rotation.x, position.transform.rotation.y, position.transform.rotation.z, position.transform.rotation.w));

                    Dictionary<string, Quaternion> redRotationsOnFaceoff = new Dictionary<string, Quaternion>();
                    foreach (PlayerPosition position in playerRedPositions)
                        redRotationsOnFaceoff[position.Name] = (new Quaternion(position.transform.rotation.x, position.transform.rotation.y, position.transform.rotation.z, position.transform.rotation.w));

                    // The positions are spawned with the level, wait for them to be there before saving their rotations.
                    if (blueRotationsOnFaceoff.Count != 0 || redRotationsOnFaceoff.Count != 0) {
                        POSITION_ROTATION_ON_FACEOFF = new Dictionary<PlayerTeam, Dictionary<string, Quaternion>> {
                            { PlayerTeam.Blue, blueRotationsOnFaceoff },
                            { PlayerTeam.Red, redRotationsOnFaceoff },
                        };
                    }
                }

                if (NetworkManager.Singleton != null && NetworkManager.Singleton.CustomMessagingManager != null && !_hasRegisteredWithNamedMessageHandler) {
                    Logging.Log($"RegisterNamedMessageHandler {Constants.FROM_CLIENT_TO_SERVER}.", ServerConfig);
                    NetworkManager.Singleton.CustomMessagingManager.RegisterNamedMessageHandler(Constants.FROM_CLIENT_TO_SERVER, ReceiveData);
                    _hasRegisteredWithNamedMessageHandler = true;
                }

                ulong clientId = message.ClientId;
                try {
                    PlayerFunc.Players_ClientId_SteamId.Add(clientId, "");
                }
                catch {
                    PlayerFunc.Players_ClientId_SteamId.Remove(clientId);
                    PlayerFunc.Players_ClientId_SteamId.Add(clientId, "");
                }
            }
            catch (Exception ex) {
                Logging.LogError($"Error in {nameof(Event_Everyone_OnClientConnected)}.\n{ex}", ServerConfig);
            }
        }

        /// <summary>
        /// Method called when a client has disconnect (left a server) on the server-side.
        /// Used to unset data linked to the player like rule status.
        /// </summary>
        /// <param name="message">Dictionary of string and object, content of the event.</param>
        public static void Event_Everyone_OnClientDisconnected(ClientDisconnectedFromServer message) {
            if (!ServerFunc.IsDedicatedServer())
                return;

            try {
                ulong clientId = message.ClientId;

                _sentOutOfDateMessage.Remove(clientId);

                string clientSteamId;
                try {
                    clientSteamId = PlayerFunc.Players_ClientId_SteamId[clientId];
                }
                catch {
                    //Logging.LogError($"Client Id {clientId} steam Id not found in {nameof(PlayerFunc.Players_ClientId_SteamId)}.", ServerConfig);
                    return;
                }

                RemovePlayerOffside(clientSteamId);

                _playersZone.Remove(clientSteamId);
                _playersCurrentPuckTouch.Remove(clientSteamId);
                _playersLastTimePuckPossession.Remove(clientSteamId);
                _lastTimeOnCollisionStayOrExitWasCalled.Remove(clientSteamId);
                RefVote.RemoveRef(clientSteamId);

                PlayerFunc.Players_ClientId_SteamId.Remove(clientId);
            }
            catch (Exception ex) {
                Logging.LogError($"Error in {nameof(Event_Everyone_OnClientDisconnected)}.\n{ex}", ServerConfig);
            }
        }

        internal static void Event_Everyone_OnPlayerBodySpawned(PlayerBodySpawned message) {
            if (!ServerFunc.IsDedicatedServer())
                return;

            try {
                // Prevent the default freeze behavior during faceoffs.
                if (Managers.Game.Phase == GamePhase.FaceOff) {
                    PlayerBody playerBody = message.PlayerBody;
                    if (PenaltyModule.PenalizedPlayers.TryGetValue(playerBody.Player.SteamId, out LockList<Penalty> penalties) && penalties.Count != 0)
                        return;

                    _playerUnfreezer?.RegisterPlayer(playerBody, NextFaceoffSpot, _arenaScaleX, _arenaScaleZ);
                }
            }
            catch (Exception ex) {
                Logging.LogError($"Error in {nameof(Event_Everyone_OnPlayerBodySpawned)}.\n{ex}", ServerConfig);
            }
        }

        private static void Event_CompetitiveAdjustments_OnArenaSync(Dictionary<string, object> message) {
            if (!ServerFunc.IsDedicatedServer())
                return;

            try {
                PenaltyModule.ResetCoordinates();
                _barriersLowered = false;

                ZoneFunc.ICE_X_POSITIONS = new ReadOnlyDictionary<IceElement, (double, double)>(new Dictionary<IceElement, (double, double)>(ZoneFunc.ICE_X_POSITIONS_DEFAULT));
                ZoneFunc.ICE_Z_POSITIONS = new ReadOnlyDictionary<IceElement, (double, double)>(new Dictionary<IceElement, (double, double)>(ZoneFunc.ICE_Z_POSITIONS_DEFAULT));

                // Do the scaling first.
                foreach (KeyValuePair<string, object> kvp in message) {
                    switch (kvp.Key) {
                        case "ArenaScaleWorldX":
                            double arenaScaleX = double.Parse(kvp.Value.ToString(), CultureInfo.InvariantCulture);
                            if (arenaScaleX == 0)
                                break;

                            _arenaScaleX = (float)arenaScaleX;
                            if (arenaScaleX == 1)
                                break;

                            Dictionary<IceElement, (double Start, double End)> newIceXPositions = new Dictionary<IceElement, (double, double)>(ZoneFunc.ICE_X_POSITIONS);

                            // Ice X coordinates.
                            List<IceElement> xIceElements = new List<IceElement>(newIceXPositions.Keys);
                            foreach (IceElement iceElement in xIceElements)
                                newIceXPositions[iceElement] = (newIceXPositions[iceElement].Start * arenaScaleX, newIceXPositions[iceElement].End * arenaScaleX);

                            ZoneFunc.ICE_X_POSITIONS = new ReadOnlyDictionary<IceElement, (double, double)>(newIceXPositions);

                            PenaltyModule.ScaleXCoordinates(_arenaScaleX);
                            break;

                        case "ArenaScaleWorldY":
                            double arenaScaleY = double.Parse(kvp.Value.ToString(), CultureInfo.InvariantCulture);
                            if (arenaScaleY == 0)
                                break;
                            _arenaScaleY = (float)arenaScaleY;

                            break;

                        case "ArenaScaleWorldZ":
                            double arenaScaleZ = double.Parse(kvp.Value.ToString(), CultureInfo.InvariantCulture);
                            if (arenaScaleZ == 0)
                                break;
                            _arenaScaleZ = (float)arenaScaleZ;

                            if (arenaScaleZ == 1)
                                break;

                            Dictionary<IceElement, (double Start, double End)> newIceZPositions = new Dictionary<IceElement, (double, double)>(ZoneFunc.ICE_Z_POSITIONS);

                            // Ice Z coordinates.
                            List<IceElement> zIceElements = new List<IceElement>(newIceZPositions.Keys);
                            foreach (IceElement iceElement in zIceElements)
                                newIceZPositions[iceElement] = (newIceZPositions[iceElement].Start * arenaScaleZ, newIceZPositions[iceElement].End * arenaScaleZ);

                            ZoneFunc.ICE_Z_POSITIONS = new ReadOnlyDictionary<IceElement, (double, double)>(newIceZPositions);

                            PenaltyModule.ScaleZCoordinates(_arenaScaleZ);
                            break;
                    }
                }

                // Offset after scaling to not scale the offset.
                foreach (KeyValuePair<string, object> kvp in message) {
                    switch (kvp.Key) {
                        case "ArenaOffsetX":
                            double arenaOffsetX = double.Parse(kvp.Value.ToString(), CultureInfo.InvariantCulture);
                            ArenaOffsetX = (float)arenaOffsetX;
                            if (arenaOffsetX == 0)
                                break;

                            Dictionary<IceElement, (double Start, double End)> newIceXPositions = new Dictionary<IceElement, (double, double)>(ZoneFunc.ICE_X_POSITIONS);

                            // Ice X coordinates.
                            List<IceElement> xIceElements = new List<IceElement>(newIceXPositions.Keys);
                            foreach (IceElement iceElement in xIceElements)
                                newIceXPositions[iceElement] = (newIceXPositions[iceElement].Start + arenaOffsetX, newIceXPositions[iceElement].End + arenaOffsetX);

                            ZoneFunc.ICE_X_POSITIONS = new ReadOnlyDictionary<IceElement, (double, double)>(newIceXPositions);

                            PenaltyModule.OffsetXCoordinates(ArenaOffsetX);
                            break;

                        case "ArenaOffsetY":
                            double arenaOffsetY = double.Parse(kvp.Value.ToString(), CultureInfo.InvariantCulture);
                            ArenaOffsetY = (float)arenaOffsetY;
                            ArenaOffsetY += 0.01f * _arenaScaleY;
                            if (arenaOffsetY == 0)
                                break;

                            PenaltyModule.OffsetYCoordinates(ArenaOffsetY);
                            break;

                        case "ArenaOffsetZ":
                            double arenaOffsetZ = double.Parse(kvp.Value.ToString(), CultureInfo.InvariantCulture);
                            ArenaOffsetZ = (float)arenaOffsetZ;
                            if (arenaOffsetZ == 0)
                                break;

                            Dictionary<IceElement, (double Start, double End)> newIceZPositions = new Dictionary<IceElement, (double, double)>(ZoneFunc.ICE_Z_POSITIONS);

                            // Ice X coordinates.
                            List<IceElement> zIceElements = new List<IceElement>(newIceZPositions.Keys);
                            foreach (IceElement iceElement in zIceElements)
                                newIceZPositions[iceElement] = (newIceZPositions[iceElement].Start + arenaOffsetZ, newIceZPositions[iceElement].End + arenaOffsetZ);

                            ZoneFunc.ICE_Z_POSITIONS = new ReadOnlyDictionary<IceElement, (double, double)>(newIceZPositions);

                            PenaltyModule.OffsetZCoordinates(ArenaOffsetZ);
                            break;
                    }
                }

                LowerBarriers(_boardWindowsDefaultHeight, _arenaScaleY, ArenaOffsetY);
            }
            catch (Exception ex) {
                Logging.LogError($"Error in {nameof(Event_CompetitiveAdjustments_OnArenaSync)}.\n{ex}", ServerConfig);
            }
        }

        /// <summary>
        /// Method that manages received data from client-server communications.
        /// </summary>
        /// <param name="clientId">Ulong, Id of the client that sent the data. (0 if the server sent the data)</param>
        /// <param name="reader">FastBufferReader, stream containing the received data.</param>
        public static void ReceiveData(ulong clientId, FastBufferReader reader) {
            try {
                string dataName, dataStr;
                if (clientId == NetworkManager.ServerClientId) // If client Id is 0, we received data from the server, so we are client-sided.
                    (dataName, dataStr) = NetworkCommunication.GetData(clientId, reader, ClientConfig);
                else
                    (dataName, dataStr) = NetworkCommunication.GetData(clientId, reader, ServerConfig);

                if (string.IsNullOrEmpty(dataStr))
                    return;

                int? refSignalSeed = null;
                switch (dataName) {
                    case RefSignals.SHOW_SIGNAL_BLUE:
                    case RefSignals.STOP_SIGNAL_BLUE:
                    case RefSignals.SHOW_SIGNAL_RED:
                    case RefSignals.STOP_SIGNAL_RED: // CLIENT-SIDE : The seed of the ref sound is sent with the signal ("signal;seed"), like the music.
                        (dataStr, refSignalSeed) = RefSignals.ParseSignalData(dataStr);
                        break;
                }

                switch (dataName) {
                    case Constants.MOD_NAME + "_" + nameof(MOD_VERSION): // CLIENT-SIDE : Mod version check, kick if client and server versions are not the same.
                        _serverHasResponded = true;

                        if (MOD_VERSION == dataStr)
                            break;
                        else if (OLD_MOD_VERSIONS.Contains(dataStr)) {
                            _addServerModVersionOutOfDateMessage = true;
                            break;
                        }

                        _askForModOutOfDateWarning = true;
                        break;

                    case RefSignals.SHOW_SIGNAL_BLUE: // CLIENT-SIDE : Show blue team ref signal in the UI.
                        if (_refSignalsBlueTeam == null)
                            break;

                        if (_refSignalsBlueTeam.Errors.Count != 0) {
                            Logging.LogError($"There was an error when initializing {nameof(_refSignalsBlueTeam)}.", ClientConfig);
                            foreach (string error in _refSignalsBlueTeam.Errors)
                                Logging.LogError(error, ClientConfig);
                        }
                        else {
                            if (ClientConfig.TeamColor2DRefs)
                                _refSignalsBlueTeam.ShowSignal(dataStr + "_" + RefSignals.BLUE);
                            else
                                _refSignalsBlueTeam.ShowSignal(dataStr);

                            if (ClientConfig.RefereeSounds)
                                PlayRefSoundPending(dataStr, PlayerTeam.Blue, refSignalSeed);
                        }
                        break;

                    case RefSignals.STOP_SIGNAL_BLUE: // CLIENT-SIDE : Hide blue team ref signal in the UI.
                        StopBlueRefSignals(dataStr);

                        if (ClientConfig.RefereeSounds)
                            PlayRefSoundCancelled(dataStr, PlayerTeam.Blue, refSignalSeed);
                        break;

                    case RefSignals.SHOW_SIGNAL_RED: // CLIENT-SIDE : Show red team ref signal in the UI.
                        if (_refSignalsRedTeam == null)
                            break;

                        if (_refSignalsRedTeam.Errors.Count != 0) {
                            Logging.LogError($"There was an error when initializing {nameof(_refSignalsRedTeam)}.", ClientConfig);
                            foreach (string error in _refSignalsRedTeam.Errors)
                                Logging.LogError(error, ClientConfig);
                        }
                        else {
                            if (ClientConfig.TeamColor2DRefs)
                                _refSignalsRedTeam.ShowSignal(dataStr + "_" + RefSignals.RED);
                            else
                                _refSignalsRedTeam.ShowSignal(dataStr);

                            if (ClientConfig.RefereeSounds)
                                PlayRefSoundPending(dataStr, PlayerTeam.Red, refSignalSeed);
                        }
                        break;

                    case RefSignals.STOP_SIGNAL_RED: // CLIENT-SIDE : Hide red team ref signal in the UI.
                        StopRedRefSignals(dataStr);
                        if (ClientConfig.RefereeSounds)
                            PlayRefSoundCancelled(dataStr, PlayerTeam.Red, refSignalSeed);
                        break;

                    case RefSignals.SIGNAL_LABEL_BLUE: // CLIENT-SIDE : Label of a blue team ref signal that is about to be shown in the UI.
                        AddRefSignalLabel(_refSignalsBlueTeam, dataStr, RefSignals.BLUE);
                        break;

                    case RefSignals.SIGNAL_LABEL_RED: // CLIENT-SIDE : Label of a red team ref signal that is about to be shown in the UI.
                        AddRefSignalLabel(_refSignalsRedTeam, dataStr, RefSignals.RED);
                        break;

                    case RefSignals.STOP_SIGNAL: // CLIENT-SIDE : Hide all ref signals in the UI.
                        StopBlueRefSignals(dataStr);
                        StopRedRefSignals(dataStr);
                        _refSoundsPendingPlayed.Clear();
                        break;

                    case Codebase.Constants.PENALIZED_PLAYER_PENDING_DATANAME: // CLIENT-SIDE : A player has received a penalty.
                        if (!string.IsNullOrEmpty(dataStr) && !_clientPenalizedPlayersSteamId.Contains(dataStr))
                            _clientPenalizedPlayersSteamId.Add(dataStr);
                        break;

                    case Codebase.Constants.PENALIZED_PLAYERS_DATANAME: // CLIENT-SIDE : Full list of the penalized players.
                        _clientPenalizedPlayersSteamId.Clear();
                        foreach (string penalizedPlayerSteamId in dataStr.Split(';')) {
                            if (!string.IsNullOrEmpty(penalizedPlayerSteamId) && !_clientPenalizedPlayersSteamId.Contains(penalizedPlayerSteamId))
                                _clientPenalizedPlayersSteamId.Add(penalizedPlayerSteamId);
                        }
                        break;

                    case Codebase.Constants.UNPENALIZED_PLAYER_DATANAME: // CLIENT-SIDE : A player has no more penalties.
                        _clientPenalizedPlayersSteamId.Remove(dataStr);
                        break;

                    case Codebase.Constants.REMOVED_ALL_PENALTIES_DATANAME: // CLIENT-SIDE : Remove all penalty timers.
                        if (dataStr != "1")
                            break;

                        _clientPenalizedPlayersSteamId.Clear();

                        foreach (var penaltyTimer in PenLabelUI.PenaltyTimers)
                            penaltyTimer.Timer.Reset();
                        PenLabelUI.PenaltyTimers.Clear();
                        break;

                    case Codebase.Constants.PENALTIES_PAUSED_DATANAME: // CLIENT-SIDE : Pause penalty timers.
                        if (dataStr != "1")
                            break;

                        foreach (var penaltyTimer in PenLabelUI.PenaltyTimers)
                            penaltyTimer.Timer.Pause();
                        break;

                    case Codebase.Constants.PENALTIES_UNPAUSED_DATANAME: // CLIENT-SIDE : Start penalty timers.
                        foreach (var penaltyTimer in PenLabelUI.PenaltyTimers)
                            penaltyTimer.Timer.Reset();
                        PenLabelUI.PenaltyTimers.Clear();

                        string[] dataStrSplittedUnpausedPenalties = dataStr.Split(';');
                        foreach (string playerPenaltyTimer in dataStrSplittedUnpausedPenalties) {
                            string[] playerPenaltyTimerSplitted = playerPenaltyTimer.Split('!');
                            PausableTimer newTimer = new PausableTimer(() => {
                                PenLabelUI.PenaltyTimers.Remove(PenLabelUI.PenaltyTimers.First(x => x.SteamId == playerPenaltyTimerSplitted[0] && x.Timer.TimerEnded()));
                                if (PenLabelUI.PenaltyTimers.Count(x => x.SteamId == playerPenaltyTimerSplitted[0]) != 0)
                                    PenLabelUI.PenaltyTimers.First(x => x.SteamId == playerPenaltyTimerSplitted[0]).Timer.Start();
                            }, long.Parse(playerPenaltyTimerSplitted[1]));
                            if (playerPenaltyTimerSplitted[2] == "1")
                                newTimer.Start();

                            PenLabelUI.PenaltyTimers.Add((playerPenaltyTimerSplitted[0], newTimer));
                        }
                        break;

                    case Constants.MOD_NAME + "_kick": // SERVER-SIDE : Kick the client that asked to be kicked.
                        if (dataStr != "1")
                            break;

                        Managers.Server.Server_KickPlayer(PlayerRegistry.GetPlayerByClientId(clientId), DisconnectionCode.Kicked,
                            $"{Constants.WORKSHOP_MOD_NAME} mod is out of date or {Constants.WORKSHOP_MOD_NAME} is enabled. Disable all Rulesets, unsubscribe in the workshop and restart your game to update.", false);

                        if (!_sentOutOfDateMessage.TryGetValue(clientId, out DateTime lastCheckTime)) {
                            lastCheckTime = DateTime.MinValue;
                            _sentOutOfDateMessage.Add(clientId, lastCheckTime);
                        }

                        DateTime utcNow = DateTime.UtcNow;
                        if (lastCheckTime + TimeSpan.FromSeconds(900) < utcNow) {
                            if (string.IsNullOrEmpty(PlayerRegistry.GetPlayerByClientId(clientId).Username))
                                break;

                            Logging.Log($"Warning client {clientId} mod out of date.", ServerConfig);
                            SystemChatMessages.Add($"{PlayerRegistry.GetPlayerByClientId(clientId).Username} : {Constants.WORKSHOP_MOD_NAME} Mod is out of date or was enabled manually. Disable all Rulesets and/or unsubscribe from {Constants.WORKSHOP_MOD_NAME} in the workshop and restart your game to update.");
                            _sentOutOfDateMessage[clientId] = utcNow;
                        }
                        break;

                    case Constants.ASK_SERVER_FOR_STARTUP_DATA: // SERVER-SIDE : Send the necessary data to client.
                        if (dataStr != "1")
                            break;

                        NetworkCommunication.SendData(Constants.MOD_NAME + "_" + nameof(MOD_VERSION), MOD_VERSION, clientId, Constants.FROM_SERVER_TO_CLIENT, ServerConfig);
                        NetworkCommunication.SendData(SoundsSystem.LOAD_EXTRA_SOUNDS, SystemFunc.GetModContentPath(SOUNDS_DIRECTORY_NAME),
                            clientId, Codebase.Constants.SOUNDS_FROM_SERVER_TO_CLIENT, ServerConfig);
                        break;

                    case RefSignals.OFFSIDE_LINESMAN: // SERVER-SIDE : Call an offside.
                        if (Paused || Managers.Game.Phase != GamePhase.Play)
                            break;

                        Player offsideReferee = PlayerRegistry.GetPlayerByClientId(clientId);
                        if (!HasRefPowers(offsideReferee))
                            break;

                        if (!int.TryParse(dataStr, out int offsideTeamInt))
                            break;

                        CallOffside((PlayerTeam)offsideTeamInt, offsideReferee, false);
                        break;

                    case Codebase.Constants.REF_INTENTIONALOFFSIDE_DATANAME: // SERVER-SIDE : Call an intentional offside.
                        if (Paused || Managers.Game.Phase != GamePhase.Play)
                            break;

                        Player intentionalOffsideReferee = PlayerRegistry.GetPlayerByClientId(clientId);
                        if (!HasRefPowers(intentionalOffsideReferee))
                            break;

                        if (!int.TryParse(dataStr, out int intentionalOffsideTeamInt))
                            break;

                        CallOffside((PlayerTeam)intentionalOffsideTeamInt, intentionalOffsideReferee, true, true);
                        break;

                    case RefSignals.HIGHSTICK_LINESMAN: // SERVER-SIDE : Call a high stick stoppage.
                        if (Paused || Managers.Game.Phase != GamePhase.Play)
                            break;

                        Player highStickReferee = PlayerRegistry.GetPlayerByClientId(clientId);
                        if (!HasRefPowers(highStickReferee))
                            break;

                        if (!int.TryParse(dataStr, out int highStickTeamInt))
                            break;

                        if (_puckLastStateBeforeCall[Rule.HighStick].Position == Vector3.zero)
                            _puckLastStateBeforeCall[Rule.HighStick] = _puckLastStateBeforeCall[Rule.Offside];
                        CallHighStick((PlayerTeam)highStickTeamInt, highStickReferee);
                        break;

                    case RefSignals.ICING_LINESMAN: // SERVER-SIDE : Call an icing.
                        if (Paused || Managers.Game.Phase != GamePhase.Play)
                            break;

                        Player icingReferee = PlayerRegistry.GetPlayerByClientId(clientId);
                        if (!HasRefPowers(icingReferee))
                            break;

                        if (!int.TryParse(dataStr, out int icingTeamInt))
                            break;

                        CallIcing((PlayerTeam)icingTeamInt, icingReferee);
                        break;

                    case "gs" + RefSignals.INTERFERENCE_REF: // SERVER-SIDE : Call a goalie interference stoppage. // TODO : Constant.
                        if (Paused || Managers.Game.Phase != GamePhase.Play)
                            break;

                        Player gintReferee = PlayerRegistry.GetPlayerByClientId(clientId);
                        if (!HasRefPowers(gintReferee))
                            break;

                        if (!int.TryParse(dataStr, out int gIntStoppageTeamInt))
                            break;

                        CallGoalieInt((PlayerTeam)gIntStoppageTeamInt, gintReferee);
                        break;

                    case Codebase.Constants.REFMODE_DATANAME: // SERVER-SIDE : Remove rules to make the server reffable.
                        if (!ServerConfig.RefMode)
                            break;

                        Player refModeReferee = PlayerRegistry.GetPlayerByClientId(clientId);
                        if (!HasRefPowers(refModeReferee))
                            break;

                        if (!int.TryParse(dataStr, out int refModeInt))
                            break;

                        if (refModeInt < 0 || refModeInt > 3)
                            break;

                        ChangeRefMode((RefMode)refModeInt);
                        break;

                    case "addrefsteamid": // SERVER-SIDE : Add a ref for a game. // TODO : Constant.
                        if (!ServerConfig.RefMode || !IsAdmin(clientId))
                            break;

                        RefVote.AddRef(dataStr);
                        break;

                    case "addpermrefsteamid": // SERVER-SIDE : Add a permanent ref (until server restarts). // TODO : Constant.
                        /*PuckManager.Instance.Server_SpawnPuck(PenaltyModule.DELAY_OF_GAME_CORNER_TOP_RIGHT_LINE_1_POSITION_1, Quaternion.identity, Vector3.zero).Server_Freeze();
                        PuckManager.Instance.Server_SpawnPuck(PenaltyModule.DELAY_OF_GAME_CORNER_TOP_RIGHT_LINE_1_POSITION_2, Quaternion.identity, Vector3.zero).Server_Freeze();

                        PuckManager.Instance.Server_SpawnPuck(PenaltyModule.DELAY_OF_GAME_CORNER_TOP_RIGHT_LINE_2_POSITION_1, Quaternion.identity, Vector3.zero).Server_Freeze();
                        PuckManager.Instance.Server_SpawnPuck(PenaltyModule.DELAY_OF_GAME_CORNER_TOP_RIGHT_LINE_2_POSITION_2, Quaternion.identity, Vector3.zero).Server_Freeze();*/

                        if (!ServerConfig.RefMode || !IsAdmin(clientId))
                            break;

                        Player addedPermaRefSteamIdPlayer = PlayerRegistry.GetPlayerBySteamId(dataStr);
                        if (addedPermaRefSteamIdPlayer != null && addedPermaRefSteamIdPlayer) {
                            RefVote.AddRef(dataStr, false);
                            _permaRefsSteamId.Add(dataStr);

                            SystemChatMessages.Add($"#{addedPermaRefSteamIdPlayer.Number} {addedPermaRefSteamIdPlayer.Username} is now a referee until server restart. {REF_UI_KEY_MESSAGE_SUFFIX}");
                            Logging.Log($"Added #{addedPermaRefSteamIdPlayer.Number} {addedPermaRefSteamIdPlayer.Username} [{dataStr}] as a referee until server restart.", ServerConfig);
                        }
                        break;

                    case "removerefsteamid": // SERVER-SIDE : Remove a ref. // TODO : Constant.
                        if (!ServerConfig.RefMode || !IsAdmin(clientId))
                            break;

                        RefVote.RemoveRef(dataStr, true);
                        break;

                    case "rule": // SERVER-SIDE : Change rule. // TODO : Constant.
                        if (!IsAdmin(clientId))
                            break;

                        if (dataStr.Contains("offside")) {
                            string[] splittedDataStrOff = dataStr.Replace("offside", "").Trim().Split(' ');

                            bool offToggle;
                            if (splittedDataStrOff[1] == "1")
                                offToggle = true;
                            else if (splittedDataStrOff[1] == "0")
                                offToggle = false;
                            else
                                break;

                            if (splittedDataStrOff[0] == "b")
                                ServerConfig.Offside.BlueTeam = offToggle;
                            else if (splittedDataStrOff[0] == "r")
                                ServerConfig.Offside.RedTeam = offToggle;
                        }
                        else if (dataStr.Contains("icing")) {
                            string[] splittedDataStrOff = dataStr.Replace("icing", "").Trim().Split(' ');

                            bool offToggle;
                            if (splittedDataStrOff[1] == "1")
                                offToggle = true;
                            else if (splittedDataStrOff[1] == "0")
                                offToggle = false;
                            else
                                break;

                            if (splittedDataStrOff[0] == "b")
                                ServerConfig.Icing.BlueTeam = offToggle;
                            else if (splittedDataStrOff[0] == "r")
                                ServerConfig.Icing.RedTeam = offToggle;
                        }
                        else if (dataStr.Contains("highstick")) {
                            string[] splittedDataStrOff = dataStr.Replace("highstick", "").Trim().Split(' ');

                            bool offToggle;
                            if (splittedDataStrOff[1] == "1")
                                offToggle = true;
                            else if (splittedDataStrOff[1] == "0")
                                offToggle = false;
                            else
                                break;

                            if (splittedDataStrOff[0] == "b")
                                ServerConfig.HighStick.BlueTeam = offToggle;
                            else if (splittedDataStrOff[0] == "r")
                                ServerConfig.HighStick.RedTeam = offToggle;
                        }
                        else if (dataStr.Contains("gint")) {
                            string[] splittedDataStrOff = dataStr.Replace("gint", "").Trim().Split(' ');

                            bool offToggle;
                            if (splittedDataStrOff[1] == "1")
                                offToggle = true;
                            else if (splittedDataStrOff[1] == "0")
                                offToggle = false;
                            else
                                break;

                            if (splittedDataStrOff[0] == "b")
                                ServerConfig.GInt.BlueTeam = offToggle;
                            else if (splittedDataStrOff[0] == "r")
                                ServerConfig.GInt.RedTeam = offToggle;
                        }
                        break;

                    case Codebase.Constants.GIVE_PENALTY_DATANAME: // SERVER-SIDE : Give penalty.
                        if (Managers.Game.Phase != GamePhase.Play && Managers.Game.Phase != GamePhase.FaceOff && Managers.Game.Phase != GamePhase.Intermission)
                            break;

                        Player penReferee = PlayerRegistry.GetPlayerByClientId(clientId);
                        if (!HasRefPowers(penReferee))
                            break;

                        PenaltyType penaltyType;
                        if (dataStr.Contains("gint")) {
                            dataStr = dataStr.Replace("gint", "");
                            penaltyType = PenaltyType.GoalieInterference;
                        }
                        else if (dataStr.Contains("int")) {
                            dataStr = dataStr.Replace("interference", "").Replace("int", "");
                            penaltyType = PenaltyType.Interference;
                        }
                        else if (dataStr.Contains("trip")) {
                            dataStr = dataStr.Replace("tripping", "").Replace("trip", "");
                            penaltyType = PenaltyType.Tripping;
                        }
                        else if (dataStr.Contains("embel")) {
                            dataStr = dataStr.Replace("embel", "");
                            penaltyType = PenaltyType.Embellishment;
                        }
                        else if (dataStr.Contains("dog")) {
                            dataStr = dataStr.Replace("dog", "");
                            penaltyType = PenaltyType.DelayOfGame;
                        }
                        else if (dataStr.Contains("foff")) {
                            dataStr = dataStr.Replace("foff", "");
                            penaltyType = PenaltyType.FaceoffViolation;
                        }
                        else if (dataStr.Contains("rough")) {
                            dataStr = dataStr.Replace("roughing", "").Replace("rough", "");
                            penaltyType = PenaltyType.Roughing;
                        }
                        else if (dataStr.Contains("charge") || dataStr.Contains("charging")) {
                            dataStr = dataStr.Replace("charge", "").Replace("charging", "");
                            penaltyType = PenaltyType.Charging;
                        }
                        else if (dataStr.Contains("slash")) {
                            dataStr = dataStr.Replace("slashing", "").Replace("slash", "");
                            penaltyType = PenaltyType.Slashing;
                        }
                        else if (dataStr.Contains("hs")) {
                            dataStr = dataStr.Replace("hs", "");
                            penaltyType = PenaltyType.HighStick;
                        }
                        else if (dataStr.Contains("hook")) {
                            dataStr = dataStr.Replace("hooking", "").Replace("hook", "");
                            penaltyType = PenaltyType.Hooking;
                        }
                        else if (dataStr.Contains("fight")) {
                            dataStr = dataStr.Replace("fighting", "").Replace("fight", "");
                            penaltyType = PenaltyType.Fighting;
                        }
                        else if (dataStr.Contains("unsport")) {
                            dataStr = dataStr.Replace("unsportsmanlike", "").Replace("unsportsman", "").Replace("unsports", "").Replace("unsport", "");
                            penaltyType = PenaltyType.Unsportsmanlike;
                        }
                        else
                            break;

                        string[] steamIdsPen = dataStr.Trim().Split(' ');

                        string steamIdReceivingPlayer = "";
                        if (steamIdsPen.Length == 0)
                            break;

                        if (steamIdsPen.Length >= 2)
                            steamIdReceivingPlayer = steamIdsPen[1];

                        Player penPlayer = PlayerRegistry.GetPlayerBySteamId(steamIdsPen[0]);
                        if (penPlayer == null || !penPlayer)
                            break;

                        PenaltyModule.GivePenalty(penaltyType, penPlayer, steamIdReceivingPlayer, penReferee);
                        break;

                    case Codebase.Constants.REMOVED_ALL_PENALTIES_REFMODE_DATANAME: // SERVER-SIDE : Remove all penalties.
                        Player removeAllPenReferee = PlayerRegistry.GetPlayerByClientId(clientId);
                        if (!HasRefPowers(removeAllPenReferee))
                            break;

                        PenaltyModule.RemoveAllPenalties();
                        break;

                    case Codebase.Constants.REMOVE_PENALTY_DATANAME: // SERVER-SIDE : Remove one penalty.
                        Player removePenReferee = PlayerRegistry.GetPlayerByClientId(clientId);
                        if (!HasRefPowers(removePenReferee))
                            break;

                        dataStr = dataStr.Trim();
                        if (dataStr == "b")
                            PenaltyModule.RemoveOnePenalty(PlayerTeam.Blue);
                        else if (dataStr == "r")
                            PenaltyModule.RemoveOnePenalty(PlayerTeam.Red);
                        break;

                    case Codebase.Constants.REF_PAUSE_DATANAME: // SERVER-SIDE : Pause the game by human ref.
                        if (dataStr != "1")
                            break;

                        if (Paused)
                            break;

                        if (Managers.Game.Phase != GamePhase.Play)
                            break;

                        Player pauseReferee = PlayerRegistry.GetPlayerByClientId(clientId);
                        if (!HasRefPowers(pauseReferee))
                            break;

                        NextFaceoffSpot = Faceoff.GetNextFaceoffPosition(PlayerTeam.None, Rule.None, _puckLastStateBeforeCall[Rule.None]);
                        SystemChatMessages.Add($"#{pauseReferee.Number} {pauseReferee.Username} CALLED THE PLAY DEAD");
                        SystemChatMessages.Add($"NEXT FACEOFF {NextFaceoffSpot}");
                        _lastStoppageReason = Rule.None;
                        DoFaceoff("", "", int.MaxValue, int.MaxValue);
                        break;

                    case Codebase.Constants.REF_UNPAUSE_DATANAME: // SERVER-SIDE : Unpause the game by human ref.
                        if (dataStr != "1")
                            break;

                        if (!Paused)
                            break;

                        if (Managers.Game.Phase != GamePhase.Play)
                            break;

                        Player unpauseReferee = PlayerRegistry.GetPlayerByClientId(clientId);
                        if (!HasRefPowers(unpauseReferee))
                            break;

                        NetworkCommunication.SendDataToAll(SoundsSystem.PLAY_SOUND, SoundsSystem.FormatSoundStrForCommunication(SoundsSystem.WHISTLE),
                            Codebase.Constants.SOUNDS_FROM_SERVER_TO_CLIENT, ServerConfig);

                        _doFaceoff = true;
                        break;

                    case Codebase.Constants.REF_NEXTFACEOFFSPOT_DATANAME: // SERVER-SIDE : Changed next faceoff spot by human ref.
                        if (Managers.Game.Phase != GamePhase.Play)
                            break;

                        Player nextFaceoffSpotReferee = PlayerRegistry.GetPlayerByClientId(clientId);
                        if (!HasRefPowers(nextFaceoffSpotReferee))
                            break;

                        if (dataStr == "c")
                            NextFaceoffSpot = FaceoffSpot.Center;
                        else if (dataStr.Contains("bbll"))
                            NextFaceoffSpot = FaceoffSpot.BlueTeamBLLeft;
                        else if (dataStr.Contains("bblr"))
                            NextFaceoffSpot = FaceoffSpot.BlueTeamBLRight;
                        else if (dataStr.Contains("rbll"))
                            NextFaceoffSpot = FaceoffSpot.RedTeamBLLeft;
                        else if (dataStr.Contains("rblr"))
                            NextFaceoffSpot = FaceoffSpot.RedTeamBLRight;
                        else if (dataStr.Contains("bdzl"))
                            NextFaceoffSpot = FaceoffSpot.BlueTeamDZoneLeft;
                        else if (dataStr.Contains("bdzr"))
                            NextFaceoffSpot = FaceoffSpot.BlueTeamDZoneRight;
                        else if (dataStr.Contains("rdzl"))
                            NextFaceoffSpot = FaceoffSpot.RedTeamDZoneLeft;
                        else if (dataStr.Contains("rdzr"))
                            NextFaceoffSpot = FaceoffSpot.RedTeamDZoneRight;
                        else
                            break;

                        SystemChatMessages.Add($"#{nextFaceoffSpotReferee.Number} {nextFaceoffSpotReferee.Username} CHANGED FACEOFF TO {NextFaceoffSpot}");
                        break;

                    case Codebase.Constants.REF_REVERTTOLASTFACEOFF_DATANAME: // SERVER-SIDE : Redo last x faceoff.
                        if ((Managers.Game.Phase != GamePhase.Play && Managers.Game.Phase != GamePhase.FaceOff) || Paused)
                            break;

                        Player revertToLastFaceoffReferee = PlayerRegistry.GetPlayerByClientId(clientId);
                        if (!HasRefPowers(revertToLastFaceoffReferee))
                            break;

                        if (!int.TryParse(dataStr, out int lastFaceoffCount))
                            break;

                        if (Faceoffs.Count < lastFaceoffCount)
                            break;

                        List<FaceoffState> lastFaceoffsReversed = new List<FaceoffState>(Faceoffs);
                        lastFaceoffsReversed.Reverse();
                        FaceoffState lastFaceoff = lastFaceoffsReversed.ElementAt(lastFaceoffCount - 1);
                        while (true) {
                            FaceoffState lastFaceoffToRemove = Faceoffs.Last();
                            if (lastFaceoffToRemove != lastFaceoff)
                                Faceoffs.Remove(lastFaceoffToRemove);
                            else
                                break;
                        }
                        Faceoffs.Remove(lastFaceoff);

                        NextFaceoffSpot = lastFaceoff.FaceoffSpot;
                        _periodTickRemaining = lastFaceoff.PeriodTickRemaining;

                        if (dataStr == "1")
                            SystemChatMessages.Add($"#{revertToLastFaceoffReferee.Number} {revertToLastFaceoffReferee.Username} REVERTED TO LAST FACEOFF");
                        else if (dataStr == "11" || dataStr == "12" || dataStr == "13")
                            SystemChatMessages.Add($"#{revertToLastFaceoffReferee.Number} {revertToLastFaceoffReferee.Username} REVERTED TO {dataStr}TH LAST FACEOFF");
                        else {
                            char lastFaceoffCountLastChar = dataStr.Last();
                            if (lastFaceoffCountLastChar == '1')
                                SystemChatMessages.Add($"#{revertToLastFaceoffReferee.Number} {revertToLastFaceoffReferee.Username} REVERTED TO {dataStr}ST LAST FACEOFF");
                            else if (lastFaceoffCountLastChar == '2')
                                SystemChatMessages.Add($"#{revertToLastFaceoffReferee.Number} {revertToLastFaceoffReferee.Username} REVERTED TO {dataStr}ND LAST FACEOFF");
                            else if (lastFaceoffCountLastChar == '3')
                                SystemChatMessages.Add($"#{revertToLastFaceoffReferee.Number} {revertToLastFaceoffReferee.Username} REVERTED TO {dataStr}RD LAST FACEOFF");
                            else
                                SystemChatMessages.Add($"#{revertToLastFaceoffReferee.Number} {revertToLastFaceoffReferee.Username} REVERTED TO {dataStr}TH LAST FACEOFF");
                        }

                        RefCallFaceoff(_periodTickRemaining, lastFaceoff.Period, lastFaceoff.BlueScore, lastFaceoff.RedScore, lastFaceoff.IsOvertime, true);
                        break;

                    case Codebase.Constants.REF_CALLPENDING_DATANAME: // SERVER-SIDE : Ref call pending.
                        if (Paused || Managers.Game.Phase != GamePhase.Play)
                            break;

                        Player callPendingReferee = PlayerRegistry.GetPlayerByClientId(clientId);
                        if (!HasRefPowers(callPendingReferee))
                            break;

                        string[] callPendingDataStrSplitted = dataStr.Split(' ');

                        if (callPendingDataStrSplitted.Length != 3)
                            break;

                        bool activePendingCall;
                        if (callPendingDataStrSplitted[0] == "1" || callPendingDataStrSplitted[0] == "true")
                            activePendingCall = true;
                        else
                            activePendingCall = false;

                        int callPendingTeamInt;
                        if (callPendingDataStrSplitted[1].StartsWith("b"))
                            callPendingTeamInt = 1;
                        else if (callPendingDataStrSplitted[1].StartsWith("r"))
                            callPendingTeamInt = 2;
                        else if (!int.TryParse(callPendingDataStrSplitted[1], out callPendingTeamInt))
                            break;

                        PlayerTeam callPendingTeam = (PlayerTeam)callPendingTeamInt;

                        if (callPendingDataStrSplitted[2].Contains("off"))
                            WarnOffside(activePendingCall, callPendingTeam, true);
                        else if (callPendingDataStrSplitted[2].Contains("ic"))
                            WarnIcing(activePendingCall, callPendingTeam, true);
                        else if (callPendingDataStrSplitted[2].Contains("hs") || callPendingDataStrSplitted[2].Contains("high"))
                            WarnHighStick(activePendingCall, callPendingTeam, true);
                        break;

                    case Codebase.Constants.REF_VOTE_DATANAME: // SERVER-SIDE : Start a vote to become ref or vote for the current vote.
                        if (!ServerConfig.RefMode)
                            return;

                        Player addRefPlayer = PlayerRegistry.GetPlayerByClientId(clientId);
                        if (addRefPlayer == null || !addRefPlayer)
                            break;

                        if (RefVote.AddRefVotingInProgress) {
                            if (addRefPlayer.Team != PlayerTeam.Blue && addRefPlayer.Team != PlayerTeam.Red) {
                                SystemFunc.SendChatMessageToClients("Only players can vote.", clientId);
                                break;
                            }
                            RefVote.AddRefVote(clientId);
                        }
                        else {
                            if (addRefPlayer.Team != PlayerTeam.Spectator) {
                                SystemFunc.SendChatMessageToClients("Only spectators can become referee.", clientId);
                                break;
                            }

                            RefVote.StartAddRefVote(30000, ((PlayerRegistry.GetPlayers().Where(x => x.Team == PlayerTeam.Red || x.Team == PlayerTeam.Blue).Count() + 1) / 2) + 2, addRefPlayer);
                        }
                        break;

                    case Codebase.Constants.REF_VOTEREMOVE_DATANAME: // SERVER-SIDE : Start a vote to remove a ref.
                        if (!ServerConfig.RefMode)
                            return;

                        Player removeRefLocalPlayer = PlayerRegistry.GetPlayerByClientId(clientId);
                        if (removeRefLocalPlayer == null || !removeRefLocalPlayer)
                            break;

                        string removeRefLocalPlayerSteamId = removeRefLocalPlayer.SteamId;

                        if (RefVote.RemoveRefVotingInProgress) {
                            if (removeRefLocalPlayer.Team != PlayerTeam.Blue && removeRefLocalPlayer.Team != PlayerTeam.Red) {
                                SystemFunc.SendChatMessageToClients("Only players can vote.", clientId);
                                break;
                            }

                            RefVote.RemoveRefVote(clientId);
                        }
                        else {
                            if (dataStr == "-100" && CurrentRefsSteamId.ContainsKey(removeRefLocalPlayerSteamId)) {
                                RefVote.RemoveRef(removeRefLocalPlayerSteamId);
                                break;
                            }

                            if (removeRefLocalPlayer.Team != PlayerTeam.Blue && removeRefLocalPlayer.Team != PlayerTeam.Red) {
                                SystemFunc.SendChatMessageToClients("Only players can vote.", clientId);
                                break;
                            }

                            Player removeRefPlayer;

                            if (long.TryParse(dataStr, out long removeRefPlayerIdentifier)) {
                                if (removeRefPlayerIdentifier > -100 && removeRefPlayerIdentifier < 100)
                                    removeRefPlayer = PlayerRegistry.GetPlayers().FirstOrDefault(x => x.Number == (int)removeRefPlayerIdentifier);
                                else if (removeRefPlayerIdentifier == -100) {
                                    if (CurrentRefsSteamId.Count != 1) {
                                        SystemFunc.SendChatMessageToClients("Referee not found.", clientId);
                                        break;
                                    }

                                    removeRefPlayer = PlayerRegistry.GetPlayerBySteamId(CurrentRefsSteamId.First().Key);
                                }
                                else
                                    removeRefPlayer = PlayerRegistry.GetPlayerBySteamId(removeRefPlayerIdentifier.ToString());
                            }
                            else
                                removeRefPlayer = PlayerRegistry.GetPlayerByUsername(dataStr);

                            if (removeRefPlayer == null || !removeRefPlayer) {
                                SystemFunc.SendChatMessageToClients("Referee not found.", clientId);
                                break;
                            }

                            RefVote.StartRemoveRefVote(40000, (PlayerRegistry.GetPlayers().Where(x => x.Team == PlayerTeam.Red || x.Team == PlayerTeam.Blue).Count() - 2) / 2, removeRefPlayer);
                        }
                        break;

                    case Codebase.Constants.REF_DISALLOWGOAL_DATANAME: // SERVER-SIDE : Disallow last team goal.
                        if (Managers.Game.Phase != GamePhase.Play && Managers.Game.Phase != GamePhase.FaceOff &&
                            Managers.Game.Phase != GamePhase.Intermission && Managers.Game.Phase != GamePhase.Replay &&
                            Managers.Game.Phase != GamePhase.RedScore && Managers.Game.Phase != GamePhase.BlueScore)
                            break;

                        Player disallowGoalReferee = PlayerRegistry.GetPlayerByClientId(clientId);
                        if (!HasRefPowers(disallowGoalReferee))
                            break;

                        int disallowedGoalTeamInt;
                        if (dataStr.StartsWith("b"))
                            disallowedGoalTeamInt = 1;
                        else if (dataStr.StartsWith("r"))
                            disallowedGoalTeamInt = 2;
                        else if (!int.TryParse(dataStr, out disallowedGoalTeamInt))
                            break;

                        PlayerTeam disallowedGoalTeam = (PlayerTeam)disallowedGoalTeamInt;
                        if (DisallowLastGoal(disallowedGoalTeam, IsAdmin(disallowGoalReferee.SteamId)))
                            SystemChatMessages.Add($"#{disallowGoalReferee.Number} {disallowGoalReferee.Username} DISALLOWED {disallowedGoalTeam.ToString().ToUpper()} TEAM GOAL");
                        else
                            SystemFunc.SendChatMessageToClients("Goal couldn't be disallowed. (Too late or no goal to disallow)", clientId);
                        break;

                    case Codebase.Constants.REF_FACEOFFVIOLATION_DATANAME: // SERVER-SIDE : Call a faceoff violation.
                        if (Managers.Game.Phase != GamePhase.Play && Managers.Game.Phase != GamePhase.FaceOff)
                            break;

                        Player faceoffViolationReferee = PlayerRegistry.GetPlayerByClientId(clientId);
                        if (!HasRefPowers(faceoffViolationReferee))
                            break;

                        if (!IsAdmin(faceoffViolationReferee.SteamId) && GetMillisecondsSinceLastFaceoff() > 4000 + ((FaceoffDuration + 1) * 1000)) // TODO : Config.
                            break;

                        int faceoffViolationTeamInt;
                        if (dataStr.StartsWith("b"))
                            faceoffViolationTeamInt = 1;
                        else if (dataStr.StartsWith("r"))
                            faceoffViolationTeamInt = 2;
                        else if (!int.TryParse(dataStr, out faceoffViolationTeamInt))
                            break;

                        PlayerTeam faceoffViolationTeam = (PlayerTeam)faceoffViolationTeamInt;
                        List<Player> possiblePlayersForFaceoffViolation = new List<Player>();
                        foreach (Player player in PlayerRegistry.GetPlayersByTeam(faceoffViolationTeam)) {
                            if (!Codebase.PlayerFunc.IsPlayerPlaying(player))
                                continue;

                            if (player.PlayerPosition == null || string.IsNullOrEmpty(player.PlayerPosition.Name))
                                continue;

                            possiblePlayersForFaceoffViolation.Add(player);
                        }

                        if (possiblePlayersForFaceoffViolation.Count == 0)
                            break;

                        Dictionary<string, bool> positionsOrder = new Dictionary<string, bool>(PenaltyModule.POSITION_IS_PENALIZED_DEFAULT);
                        positionsOrder.Remove(Codebase.PlayerFunc.GOALIE_POSITION);

                        string playerPositionOnFaceoff = positionsOrder.First().Key;
                        while (PenaltyModule.PositionIsPenalized[faceoffViolationTeam][playerPositionOnFaceoff]) {
                            positionsOrder.Remove(playerPositionOnFaceoff);
                            if (positionsOrder.Count == 0)
                                break;

                            playerPositionOnFaceoff = positionsOrder.First().Key;
                        }
                        if (positionsOrder.Count == 0)
                            break;

                        Player faceoffViolationPlayer = possiblePlayersForFaceoffViolation.FirstOrDefault(x => x.PlayerPosition.Name == playerPositionOnFaceoff);
                        if (faceoffViolationPlayer == null || faceoffViolationPlayer.Equals(default) || !faceoffViolationPlayer)
                            break;

                        // The validator is not created at startup if the automatic faceoff violations are disabled in the config.
                        if (_puckValidator == null)
                            CreatePuckValidator();

                        _puckValidator.HandlePuckViolation(faceoffViolationPlayer, faceoffViolationReferee);
                        break;

                    case TOGGLE_HIGHSTICK_DATANAME: // SERVER-SIDE : Toggle high stick rule.
                        Player toggleHsPlayer = PlayerRegistry.GetPlayerByClientId(clientId);
                        if (toggleHsPlayer == null || !toggleHsPlayer)
                            break;

                        string toggleHsPlayerSteamId = toggleHsPlayer.SteamId;

                        if (!IsAdmin(toggleHsPlayerSteamId))
                            break;

                        dataStr = dataStr.Trim();
                        if (dataStr == "b") {
                            ServerConfig.HighStick.BlueTeam = !ServerConfig.HighStick.BlueTeam;
                            if (ServerConfig.HighStick.BlueTeam)
                                SystemChatMessages.Add("High stick is now enabled for the blue team.");
                            else
                                SystemChatMessages.Add("High stick is now disabled for the blue team.");
                        }
                        else if (dataStr == "r") {
                            ServerConfig.HighStick.RedTeam = !ServerConfig.HighStick.RedTeam;
                            if (ServerConfig.HighStick.RedTeam)
                                SystemChatMessages.Add("High stick is now enabled for the red team.");
                            else
                                SystemChatMessages.Add("High stick is now disabled for the red team.");
                        }
                        break;

                    case TOGGLE_OFFSIDE_DATANAME: // SERVER-SIDE : Toggle offside rule.
                        Player toggleOffPlayer = PlayerRegistry.GetPlayerByClientId(clientId);
                        if (toggleOffPlayer == null || !toggleOffPlayer)
                            break;

                        string toggleOffPlayerSteamId = toggleOffPlayer.SteamId;

                        if (!IsAdmin(toggleOffPlayerSteamId))
                            break;

                        dataStr = dataStr.Trim();
                        if (dataStr == "b") {
                            ServerConfig.Offside.BlueTeam = !ServerConfig.Offside.BlueTeam;
                            if (ServerConfig.Offside.BlueTeam)
                                SystemChatMessages.Add("Offside is now enabled for the blue team.");
                            else
                                SystemChatMessages.Add("Offside is now disabled for the blue team.");
                        }
                        else if (dataStr == "r") {
                            ServerConfig.Offside.RedTeam = !ServerConfig.Offside.RedTeam;
                            if (ServerConfig.Offside.RedTeam)
                                SystemChatMessages.Add("Offside is now enabled for the red team.");
                            else
                                SystemChatMessages.Add("Offside is now disabled for the red team.");
                        }
                        break;

                    case TOGGLE_ICING_DATANAME: // SERVER-SIDE : Toggle icing rule.
                        Player toggleIcePlayer = PlayerRegistry.GetPlayerByClientId(clientId);
                        if (toggleIcePlayer == null || !toggleIcePlayer)
                            break;

                        string toggleIcePlayerSteamId = toggleIcePlayer.SteamId;

                        if (!IsAdmin(toggleIcePlayerSteamId))
                            break;

                        dataStr = dataStr.Trim();
                        if (dataStr == "b") {
                            ServerConfig.Icing.BlueTeam = !ServerConfig.Icing.BlueTeam;
                            if (ServerConfig.Icing.BlueTeam)
                                SystemChatMessages.Add("Icing is now enabled for the blue team.");
                            else
                                SystemChatMessages.Add("Icing is now disabled for the blue team.");
                        }
                        else if (dataStr == "r") {
                            ServerConfig.Icing.RedTeam = !ServerConfig.Icing.RedTeam;
                            if (ServerConfig.Icing.RedTeam)
                                SystemChatMessages.Add("Icing is now enabled for the red team.");
                            else
                                SystemChatMessages.Add("Icing is now disabled for the red team.");
                        }
                        break;

                    case TOGGLE_GINTERFERENCE_DATANAME: // SERVER-SIDE : Toggle gint rule.
                        Player toggleGIntPlayer = PlayerRegistry.GetPlayerByClientId(clientId);
                        if (toggleGIntPlayer == null || !toggleGIntPlayer)
                            break;

                        string toggleGIntPlayerSteamId = toggleGIntPlayer.SteamId;

                        if (!IsAdmin(toggleGIntPlayerSteamId))
                            break;

                        dataStr = dataStr.Trim();
                        if (dataStr == "b") {
                            ServerConfig.GInt.BlueTeam = !ServerConfig.GInt.BlueTeam;
                            if (ServerConfig.GInt.BlueTeam)
                                SystemChatMessages.Add("Goalie interference stoppage is now enabled for the blue team.");
                            else
                                SystemChatMessages.Add("Goalie interference stoppage is now disabled for the blue team.");
                        }
                        else if (dataStr == "r") {
                            ServerConfig.GInt.RedTeam = !ServerConfig.GInt.RedTeam;
                            if (ServerConfig.GInt.RedTeam)
                                SystemChatMessages.Add("Goalie interference stoppage is now enabled for the red team.");
                            else
                                SystemChatMessages.Add("Goalie interference stoppage is now disabled for the red team.");
                        }
                        break;

                    case TOGGLE_DEFERRED_ICING_DATANAME: // SERVER-SIDE : Toggle deferred icing rule.
                        if (dataStr != "1")
                            break;

                        Player toggleDefIcePlayer = PlayerRegistry.GetPlayerByClientId(clientId);
                        if (toggleDefIcePlayer == null || !toggleDefIcePlayer)
                            break;

                        string toggleDefIcePlayerSteamId = toggleDefIcePlayer.SteamId;

                        if (!IsAdmin(toggleDefIcePlayerSteamId))
                            break;
                        ServerConfig.Icing.Deferred = !ServerConfig.Icing.Deferred;
                        if (ServerConfig.Icing.Deferred)
                            SystemChatMessages.Add("Deferred icing is now enabled.");
                        else
                            SystemChatMessages.Add("Deferred icing is now disabled.");
                        break;

                    case "refvotecooldown": // CLIENT-SIDE : Show local chat message for ref cooldown.
                        SystemFunc.AddClientChatMessage($"Referee voting is on cooldown for {dataStr} seconds.");
                        break;
                }
            }
            catch (Exception ex) {
                Logging.LogError($"Error in {nameof(ReceiveData)}.\n{ex}", ServerConfig);
            }
        }

        /// <summary>
        /// Method that sends a ref signal to all clients, with a random seed of the team in the same data ("signal;seed"),
        /// like the music, so that every client picks the same random ref sound.
        /// </summary>
        /// <param name="dataName">String, data name of the signal (show or stop, blue or red team).</param>
        /// <param name="signal">String, name of the signal.</param>
        private static void SendRefSignal(string dataName, string signal) {
            PlayerTeam team = dataName == RefSignals.SHOW_SIGNAL_BLUE || dataName == RefSignals.STOP_SIGNAL_BLUE ? PlayerTeam.Blue : PlayerTeam.Red;

            int seed;
            System.Random rng = _refSignalSeedRNG[team];
            lock (rng)
                seed = rng.Next(0, 100000);

            NetworkCommunication.SendDataToAll(dataName, RefSignals.FormatSignalData(signal, seed), Constants.FROM_SERVER_TO_CLIENT, ServerConfig);
        }

        /// <summary>
        /// Function that returns the random of a team to use to pick a ref sound.
        /// </summary>
        /// <param name="team">PlayerTeam, team of the signal.</param>
        /// <param name="seed">Nullable int, seed sent by the server with the signal.</param>
        /// <returns>Random of the team, reseeded with the seed of the server if there is one.</returns>
        private static System.Random GetRefSoundsRNG(PlayerTeam team, int? seed) {
            if (seed != null)
                _refSoundsRNG[team] = new System.Random((int)seed);
            return _refSoundsRNG[team];
        }

        /// <summary>
        /// Function that returns the numbers of the ref sound files of a prefix that are in the sounds directory of the mod.
        /// The directory is read once per prefix, then the result is reused.
        /// </summary>
        /// <param name="prefix">String, prefix of the ref sounds (icing_on_, offside_off_, etc.).</param>
        /// <returns>List of int, numbers of the sounds found in ascending order. Empty if there is none.</returns>
        private static List<int> GetRefSoundNumbers(string prefix) {
            lock (_refSoundNumbers) {
                if (_refSoundNumbers.TryGetValue(prefix, out List<int> cachedNumbers))
                    return cachedNumbers;

                List<int> numbers = new List<int>();
                try {
                    string path = SystemFunc.GetModContentPath(SOUNDS_DIRECTORY_NAME);
                    if (System.IO.Directory.Exists(path)) {
                        foreach (string file in System.IO.Directory.GetFiles(path, prefix + "*" + SOUND_EXTENSION, System.IO.SearchOption.AllDirectories)) {
                            string fileName = System.IO.Path.GetFileNameWithoutExtension(file);
                            if (fileName.Length > prefix.Length &&
                                int.TryParse(fileName.Substring(prefix.Length), NumberStyles.None, CultureInfo.InvariantCulture, out int number) &&
                                !numbers.Contains(number))
                                numbers.Add(number);
                        }

                        numbers.Sort();
                    }

                    if (numbers.Count == 0)
                        Logging.LogError($"No ref sound \"{prefix}*{SOUND_EXTENSION}\" found in \"{path}\".", ServerConfig);
                }
                catch (Exception ex) {
                    Logging.LogError($"Error in {nameof(GetRefSoundNumbers)}.\n{ex}", ServerConfig);
                }

                // Only keep the result if sounds were found, so the directory is read again next time if it was missing or empty.
                if (numbers.Count != 0)
                    _refSoundNumbers.Add(prefix, numbers);

                return numbers;
            }
        }

        /// <summary>
        /// Function that picks a random ref sound of a prefix from the files that are in the sounds directory of the mod.
        /// </summary>
        /// <param name="prefix">String, prefix of the ref sounds (icing_on_, offside_off_, etc.).</param>
        /// <param name="rng">Random, random of the team used to pick the sound.</param>
        /// <returns>String, name of the sound, or an empty string if there is no sound for the prefix.</returns>
        private static string GetRandomRefSound(string prefix, System.Random rng) {
            List<int> numbers = GetRefSoundNumbers(prefix);
            if (numbers.Count == 0)
                return "";

            return prefix + numbers[rng.Next(0, numbers.Count)].ToString(CultureInfo.InvariantCulture);
        }

        private static void PlayRefSoundPending(string dataStr, PlayerTeam team, int? seed = null) {
            RefSoundDelayer.Schedule(dataStr + (team == PlayerTeam.Blue ? "b" : "r"), true,
                () => PlayRefSoundPendingNow(dataStr, team, seed));
        }

        private static void PlayRefSoundCancelled(string dataStr, PlayerTeam team, int? seed = null) {
            RefSoundDelayer.Schedule(dataStr + (team == PlayerTeam.Blue ? "b" : "r"), false,
                () => PlayRefSoundCancelledNow(dataStr, team, seed));
        }

        private static void PlayRefSoundPendingNow(string dataStr, PlayerTeam team, int? seed = null) {
            if (Managers.Game.Phase != GamePhase.Play)
                return;

            if (dataStr == RefSignals.OFFSIDE_LINESMAN && !IsPuckInOffsideHalf(team))
                return;

            System.Random rng = GetRefSoundsRNG(team, seed);
            string refCallSound = "";
            switch (dataStr) {
                case RefSignals.ICING_LINESMAN:
                    refCallSound = GetRandomRefSound(ICING_PENDING_AUDIO_PREFIX, rng);
                    break;

                case RefSignals.OFFSIDE_LINESMAN:
                    refCallSound = GetRandomRefSound(OFFSIDE_PENDING_AUDIO_PREFIX, rng);
                    break;
            }

            if (string.IsNullOrEmpty(refCallSound))
                return;

            string key = dataStr + (team == PlayerTeam.Blue ? "b" : "r");
            _refSoundsPendingPlayed.Add(key);

            ModEvents.TriggerEvent(
                Codebase.Constants.SOUNDS_MOD_NAME + "Event_PlaySound",
                new Dictionary<string, object> {
                    { "name", refCallSound },
                    { "type", key },
                    { "cancelcurrent", true },
                    { "volume", ClientConfig.RefereeSoundsVolume * 0.3f },
                }
            );
        }

        private static void PlayRefSoundCancelledNow(string dataStr, PlayerTeam team, int? seed = null) {
            // Only play the cancelled sound if the pending sound of the same call was actually played.
            if (!_refSoundsPendingPlayed.Remove(dataStr + (team == PlayerTeam.Blue ? "b" : "r")))
                return;

            if (Managers.Game.Phase != GamePhase.Play)
                return;

            if (dataStr == RefSignals.OFFSIDE_LINESMAN && !IsPuckInOffsideHalf(team))
                return;

            System.Random rng = GetRefSoundsRNG(team, seed);
            string refCallSound = "";
            switch (dataStr) {
                case RefSignals.ICING_LINESMAN:
                    refCallSound = GetRandomRefSound(ICING_CANCELLED_AUDIO_PREFIX, rng);
                    break;

                case RefSignals.OFFSIDE_LINESMAN:
                    refCallSound = GetRandomRefSound(OFFSIDE_CANCELLED_AUDIO_PREFIX, rng);
                    break;
            }

            if (string.IsNullOrEmpty(refCallSound))
                return;

            ModEvents.TriggerEvent(
                Codebase.Constants.SOUNDS_MOD_NAME + "Event_PlaySound",
                new Dictionary<string, object> {
                    { "name", refCallSound },
                    { "type", dataStr + (team == PlayerTeam.Blue ? "b" : "r") },
                    { "cancelcurrent", true },
                    { "volume", ClientConfig.RefereeSoundsVolume * 0.3f },
                }
            );
        }

        /// <summary>
        /// Function that returns true if the puck is in the half of the ice where the offside of the given team is called (the other team's half).
        /// </summary>
        /// <param name="team">PlayerTeam, team that is offside.</param>
        /// <returns>Bool, true if the puck is in the other team's half of the ice.</returns>
        private static bool IsPuckInOffsideHalf(PlayerTeam team) {
            Puck puck = PuckRegistry.GetPuck();
            if (puck == null || !puck)
                return false;

            Codebase.Zone puckZone = ZoneFunc.GetZone(puck.Rigidbody.transform.position, ZoneFunc.DEFAULT_ZONE, Codebase.Constants.PUCK_RADIUS);
            return ZoneFunc.GetTeamZones(TeamFunc.GetOtherTeam(team), true).Contains(puckZone);
        }

        internal static void FreezeStick(Stick stick) {
            /*stick.Server_Freeze();
            _frozenSticks.Add(stick);

            if (_frozenSticks.Count == 1)
                PatchStickFreezeFunctions();*/
        }

        internal static void UnfreezeStick(Stick stick) {
            /*stick.Server_Unfreeze();

            if (_frozenSticks.Remove(stick) && _frozenSticks.Count == 0)
                UnpatchStickFreezeFunctions();*/
        }

        private static bool DisallowLastGoal(PlayerTeam team, bool isAdmin) {
            if (_goals[team].Count == 0)
                return false;

            FaceoffState lastGoal = _goals[team].Last();

            if (lastGoal.IsOvertime && Managers.Game.Phase == GamePhase.Replay) // TODO : Fix OT goal disallow.
                return false;

            if (!isAdmin && (DateTime.UtcNow - lastGoal.DateTime).TotalMilliseconds > 30000) // TODO : Config.
                return false;

            _goals[team].Remove(lastGoal);

            NextFaceoffSpot = lastGoal.FaceoffSpot;
            _periodTickRemaining = lastGoal.PeriodTickRemaining;

            RefCallFaceoff(lastGoal.PeriodTickRemaining, lastGoal.Period, lastGoal.BlueScore, lastGoal.RedScore, lastGoal.IsOvertime);

            return true;
        }

        private static void RefCallFaceoff(int tick, int period, int blueScore, int redScore, bool isOvertime, bool ignoreIsPaused = false) {
            if (Managers.Game.Phase == GamePhase.Replay) {
                Managers.Game.Server_SetGameState(null, null, period, blueScore, redScore, isOvertime);
                ChangedPhase = true;
            }
            else {
                Managers.Game.Server_SetGameState(GamePhase.Play, tick, period, blueScore, redScore, isOvertime);
                if (ignoreIsPaused)
                    _paused = false;
                DoFaceoff("", "", 2000, 2500, true, false); // TODO : Config.
            }
        }

        private static void RecordGoalStatus(PlayerTeam byTeam, Puck puck, int tick, int period, int blueScore, int redScore, bool isOvertime) {
            FaceoffSpot faceoffSpot = FaceoffSpot.Center;

            if (byTeam == PlayerTeam.Red) {
                if (puck.Rigidbody.transform.position.x > 0)
                    faceoffSpot = FaceoffSpot.BlueTeamDZoneRight;
                else
                    faceoffSpot = FaceoffSpot.BlueTeamDZoneLeft;
            }
            else if (byTeam == PlayerTeam.Blue) {
                if (puck.Rigidbody.transform.position.x > 0)
                    faceoffSpot = FaceoffSpot.RedTeamDZoneRight;
                else
                    faceoffSpot = FaceoffSpot.RedTeamDZoneLeft;
            }

            _goals[byTeam].Add(new FaceoffState {
                FaceoffSpot = faceoffSpot,
                Period = period,
                PeriodTickRemaining = tick,
                IsOvertime = isOvertime,
                BlueScore = blueScore,
                RedScore = redScore,
            });
        }

        internal static void ChangeRefMode(RefMode refMode) {
            if (CurrentRefMode == refMode)
                return;

            CurrentRefMode = refMode;

            if (ServerConfigBackup != null && (refMode != RefMode.AI)) {
                ServerConfig = new Configs.ServerConfig(ServerConfigBackup);
                ServerConfigBackup = null;
            }

            if (refMode == RefMode.Hybrid || refMode == RefMode.LinesmanOnly) {
                if (ServerConfigBackup == null)
                    ServerConfigBackup = new Configs.ServerConfig(ServerConfig);

                ServerConfig.Offside.BlueTeam = false;
                ServerConfig.Offside.RedTeam = false;

                ServerConfig.Icing.BlueTeam = false;
                ServerConfig.Icing.RedTeam = false;

                ServerConfig.HighStick.BlueTeam = false;
                ServerConfig.HighStick.RedTeam = false;

                ServerConfig.Penalty.FaceoffViolation = false;
                ServerConfig.Faceoff.EnableViolations = false;

                if (refMode == RefMode.LinesmanOnly) {
                    NetworkCommunication.SendDataToAll(RefSignals.STOP_SIGNAL, RefSignals.ALL, Constants.FROM_SERVER_TO_CLIENT, ServerConfig);

                    Logging.Log($"Ref mode has been enabled. (Linesman only)", ServerConfig);
                    SystemChatMessages.Add("Ref mode has been enabled. (Linesman only)");
                    return;
                }
            }

            if (refMode == RefMode.Hybrid || refMode == RefMode.RefereeOnly) {
                if (ServerConfigBackup == null)
                    ServerConfigBackup = new Configs.ServerConfig(ServerConfig);

                ServerConfig.Penalty.Charging = false;
                ServerConfig.Penalty.DelayOfGame = false;
                ServerConfig.Penalty.Embellishment = false;
                ServerConfig.Penalty.GoalieInterference = false;
                ServerConfig.Penalty.Interference = false;
                ServerConfig.Penalty.Roughing = false;
                ServerConfig.Penalty.Slashing = false;
                ServerConfig.Penalty.HighStick = false;
                ServerConfig.Penalty.Hooking = false;

                ServerConfig.GInt.BlueTeam = false;
                ServerConfig.GInt.RedTeam = false;

                if (refMode == RefMode.RefereeOnly) {
                    NetworkCommunication.SendDataToAll(RefSignals.STOP_SIGNAL, RefSignals.ALL, Constants.FROM_SERVER_TO_CLIENT, ServerConfig);

                    Logging.Log($"Ref mode has been enabled. (Referee only)", ServerConfig);
                    SystemChatMessages.Add("Ref mode has been enabled. (Referee only)");
                    return;
                }
            }

            if (refMode == RefMode.Hybrid) {
                NetworkCommunication.SendDataToAll(RefSignals.STOP_SIGNAL, RefSignals.ALL, Constants.FROM_SERVER_TO_CLIENT, ServerConfig);

                Logging.Log($"Ref mode has been enabled. (Hybrid)", ServerConfig);
                SystemChatMessages.Add("Ref mode has been enabled. (Hybrid)");
                return;
            }

            if (refMode == RefMode.AI) {
                if (ServerConfigBackup != null) {
                    ServerConfig = new Configs.ServerConfig(ServerConfigBackup);
                    ServerConfigBackup = null;

                    Logging.Log($"Ref mode has been disabled.", ServerConfig);
                    SystemChatMessages.Add("Ref mode has been disabled.");
                    return;
                }
            }
        }

        private static bool HasRefPowers(Player player) {
            if (player == null || !player)
                return false;

            string playerSteamId = player.SteamId;

            if (string.IsNullOrEmpty(playerSteamId))
                return false;

            if (!IsAdmin(playerSteamId) && !CurrentRefsSteamId.ContainsKey(playerSteamId))
                return false;

            return true;
        }

        private static void LowerBarriers(float boardWindowsDefaultHeight, float arenaScaleY, float arenaOffsetY) {
            try {
                if (_barriersLowered || !ServerConfig.LowerBarriers)
                    return;

                GameObject barrierCollider = GameObject.Find("Barrier Collider");
                if (!barrierCollider) {
                    // The level might not be loaded yet, or the object was renamed by a game update.
                    if (!_barrierColliderNotFoundLogged && SystemFunc.IsLevelScene(SceneManager.GetActiveScene())) {
                        _barrierColliderNotFoundLogged = true;
                        Logging.LogError($"\"Barrier Collider\" object was not found in {nameof(LowerBarriers)}. The barriers were not lowered.", ServerConfig);
                    }

                    return;
                }

                barrierCollider.transform.position = new Vector3(barrierCollider.transform.position.x, (boardWindowsDefaultHeight * arenaScaleY) + arenaOffsetY, barrierCollider.transform.position.z);
                Logging.Log($"Lowered Barrier Collider to {(boardWindowsDefaultHeight * arenaScaleY) + arenaOffsetY} (arenaScaleY {arenaScaleY}) (arenaOffsetY {arenaOffsetY})", ServerConfig, true);

                _barriersLowered = true;
            }
            catch (Exception ex) {
                Logging.LogError($"Error in {nameof(LowerBarriers)}.\n{ex}", ServerConfig);
            }
        }

        private static void CallOffside(PlayerTeam team, Player referee = null, bool intentionalOffsides = true, bool forceIntentionalOffsides = false) {
            if (PenaltyModule.PenaltyToBeCalled[PlayerTeam.Blue])
                CallPenalty(PlayerTeam.Blue);
            else if (PenaltyModule.PenaltyToBeCalled[PlayerTeam.Red])
                CallPenalty(PlayerTeam.Red);
            else {
                // Intentional offside.
                if (forceIntentionalOffsides ||
                    (intentionalOffsides &&
                    ((team == PlayerTeam.Blue && ServerConfig.Offside.IntentionalOffsideBlueTeam) ||
                    (team == PlayerTeam.Red && ServerConfig.Offside.IntentionalOffsideRedTeam)) &&
                    (DateTime.UtcNow - GetOffsideLongestTime(team)).TotalMilliseconds > ServerConfig.Offside.IntentionalOffsideMillisecondsThreshold)) {
                    SendChat(Rule.Offside, team, true, false, referee, "INTENTIONAL ");
                    NextFaceoffSpot = Faceoff.GetNextFaceoffPosition(team, Rule.Icing, _puckLastStateBeforeCall[Rule.Offside]);
                    _lastStoppageReason = Rule.Icing;
                    IcingStaminaDrainLogic(team);
                }
                else { // Normal offside.
                    SendChat(Rule.Offside, team, true, false, referee);
                    NextFaceoffSpot = Faceoff.GetNextFaceoffPosition(team, Rule.Offside, _puckLastStateBeforeCall[Rule.Offside]);
                    _lastStoppageReason = Rule.Offside;
                }

                DoFaceoff();
            }
        }

        private static void CallHighStick(PlayerTeam team, Player referee = null) {
            if (PenaltyModule.PenaltyToBeCalled[PlayerTeam.Blue])
                CallPenalty(PlayerTeam.Blue);
            else if (PenaltyModule.PenaltyToBeCalled[PlayerTeam.Red])
                CallPenalty(PlayerTeam.Red);
            else {
                NextFaceoffSpot = Faceoff.GetNextFaceoffPosition(team, Rule.HighStick, _puckLastStateBeforeCall[Rule.HighStick]);
                SendChat(Rule.HighStick, team, true, false, referee);
                ResetHighSticks();
                _lastStoppageReason = Rule.HighStick;
                DoFaceoff(RefSignals.GetSignalConstant(true, team), RefSignals.HIGHSTICK_REF);
            }
        }

        private static void CallGoalieInt(PlayerTeam team, Player referee = null) {
            if (PenaltyModule.PenaltyToBeCalled[PlayerTeam.Blue])
                CallPenalty(PlayerTeam.Blue);
            else if (PenaltyModule.PenaltyToBeCalled[PlayerTeam.Red])
                CallPenalty(PlayerTeam.Red);
            else {
                NextFaceoffSpot = Faceoff.GetNextFaceoffPosition(team, Rule.GoalieInt, _puckLastStateBeforeCall[Rule.GoalieInt]);
                SendChat(Rule.GoalieInt, team, true, false, referee);
                _lastStoppageReason = Rule.GoalieInt;
                DoFaceoff(RefSignals.GetSignalConstant(true, team), RefSignals.INTERFERENCE_REF, signalLabel: PenaltyType.GoalieInterference.GetDescription("ToString"));
            }
        }

        private static void CallIcing(PlayerTeam team, Player referee = null) {
            PlayerTeam otherTeam = TeamFunc.GetOtherTeam(team);
            if (PenaltyModule.PenaltyToBeCalled[otherTeam] && !PenaltyModule.PenaltyToBeCalled[team])
                CallPenalty(otherTeam, true);
            else {
                NextFaceoffSpot = Faceoff.GetNextFaceoffPosition(team, Rule.Icing, _puckLastStateBeforeCall[Rule.Icing]);
                SendChat(Rule.Icing, team, true, false, referee);
                _lastStoppageReason = Rule.Icing;
                IcingStaminaDrainLogic(team);
                DoFaceoff();
            }
        }

        private static void IcingStaminaDrainLogic(PlayerTeam team, bool addDrainAmount = true) {
            int remainingPlayTick = Managers.Game.Tick;
            if (addDrainAmount) {
                if (_lastIcing[TeamFunc.GetOtherTeam(team)] > _lastIcing[team] && _lastIcing[team] - remainingPlayTick <= ServerConfig.Icing.StaminaDrainDivisionAmountPenaltyTime)
                    _icingStaminaDrainPenaltyAmount[team] += 1;
                else
                    _icingStaminaDrainPenaltyAmount[team] = 0;
            }

            _lastIcing[team] = remainingPlayTick;
        }

        private static void CallDelayOfGameStoppage(PlayerTeam team, bool carryOverIcing = false, Player referee = null) {
            if (PenaltyModule.PenaltyToBeCalled[PlayerTeam.Blue])
                CallPenalty(PlayerTeam.Blue);
            else if (PenaltyModule.PenaltyToBeCalled[PlayerTeam.Red])
                CallPenalty(PlayerTeam.Red);
            else {
                NextFaceoffSpot = Faceoff.GetNextFaceoffPosition(team, Rule.DelayOfGame, _puckLastStateBeforeCall[Rule.DelayOfGame]);
                SendChat(Rule.DelayOfGame, team, true, false, referee);
                if (carryOverIcing) {
                    _lastStoppageReason = Rule.Icing;
                    IcingStaminaDrainLogic(team, false);
                }
                else
                    _lastStoppageReason = Rule.Offside;
                DoFaceoff();
            }
        }

        internal static void CallPenalty(PlayerTeam team, bool wasIcing = false, Player referee = null) {
            string refSignal = "";
            // TODO : Get more signals.
            switch (PenaltyModule.LastPenaltyCalled) {
                case PenaltyType.Interference:
                    refSignal = RefSignals.INTERFERENCE_REF;
                    break;
            }
            if (!string.IsNullOrEmpty(refSignal)) {
                NetworkCommunication.SendDataToAll(RefSignals.STOP_SIGNAL, RefSignals.ALL, Constants.FROM_SERVER_TO_CLIENT, ServerConfig);
                SendRefSignal(RefSignals.GetSignalConstant(true, team), refSignal);
            }

            if (wasIcing)
                NextFaceoffSpot = FaceoffSpot.Center;
            else if (team == PlayerTeam.Blue) {
                if (_puckLastStateBeforeCall[Rule.Offside].Position.x > 0)
                    NextFaceoffSpot = FaceoffSpot.BlueTeamDZoneRight;
                else
                    NextFaceoffSpot = FaceoffSpot.BlueTeamDZoneLeft;
            }
            else if (team == PlayerTeam.Red) {
                if (_puckLastStateBeforeCall[Rule.Offside].Position.x > 0)
                    NextFaceoffSpot = FaceoffSpot.RedTeamDZoneRight;
                else
                    NextFaceoffSpot = FaceoffSpot.RedTeamDZoneLeft;
            }
            else
                NextFaceoffSpot = FaceoffSpot.Center;

            SendChat(Rule.Penalty, team, true, false, referee);
            _lastStoppageReason = Rule.Penalty;
            bool startOfPowerplay = (team == PlayerTeam.Blue && PenaltyModule.PenalizedPlayersCountBlueTeam > PenaltyModule.PenalizedPlayersCountRedTeam) || (team == PlayerTeam.Red && PenaltyModule.PenalizedPlayersCountRedTeam > PenaltyModule.PenalizedPlayersCountBlueTeam);

            if (startOfPowerplay)
                DoFaceoff(millisecondsPauseMin: 7250, millisecondsPauseMax: 9250, startOfPowerplay: startOfPowerplay);
            else
                DoFaceoff(startOfPowerplay: startOfPowerplay);
        }

        private static void AddRefSignalLabel(RefSignals refSignals, string dataStr, string teamSuffix) {
            if (refSignals == null || refSignals.Errors.Count != 0 || string.IsNullOrEmpty(dataStr))
                return;

            int separatorIndex = dataStr.IndexOf(RefSignals.SIGNAL_LABEL_SEPARATOR);
            if (separatorIndex <= 0)
                return;

            string signal = dataStr.Substring(0, separatorIndex);
            if (ClientConfig.TeamColor2DRefs)
                signal += "_" + teamSuffix;

            refSignals.AddSignalLabel(signal, dataStr.Substring(separatorIndex + 1));
        }

        private static void StopBlueRefSignals(string dataStr) {
            if (_refSignalsBlueTeam == null)
                return;

            if (_refSignalsBlueTeam.Errors.Count != 0) {
                Logging.LogError($"There was an error when initializing {nameof(_refSignalsBlueTeam)}.", ClientConfig);
                foreach (string error in _refSignalsBlueTeam.Errors)
                    Logging.LogError(error, ClientConfig);
            }
            else {
                if (dataStr == RefSignals.ALL)
                    _refSignalsBlueTeam.StopAllSignals();
                else if (ClientConfig.TeamColor2DRefs)
                    _refSignalsBlueTeam.StopSignal(dataStr + "_" + RefSignals.BLUE);
                else
                    _refSignalsBlueTeam.StopSignal(dataStr);
            }
        }

        private static void StopRedRefSignals(string dataStr) {
            if (_refSignalsRedTeam == null)
                return;

            if (_refSignalsRedTeam.Errors.Count != 0) {
                Logging.LogError($"There was an error when initializing {nameof(_refSignalsRedTeam)}.", ClientConfig);
                foreach (string error in _refSignalsRedTeam.Errors)
                    Logging.LogError(error, ClientConfig);
            }
            else {
                if (dataStr == RefSignals.ALL)
                    _refSignalsRedTeam.StopAllSignals();
                else if (ClientConfig.TeamColor2DRefs)
                    _refSignalsRedTeam.StopSignal(dataStr + "_" + RefSignals.RED);
                else
                    _refSignalsRedTeam.StopSignal(dataStr);
            }
        }

        private static void ServerManager_Update_IcingLogic(PlayerTeam team, Puck puck, Dictionary<PlayerTeam, bool?> icingHasToBeWarned) {
            if (!IsIcingEnabled(team)) {
                // Icing has been turned off for the team (penalty, ref mode or command) while its icing was pending.
                // Call it off instead of leaving it pending where nothing can see it, until icing is turned back on for the team.
                if (_isIcingActive[team]) {
                    WarnIcing(false, team, true);
                    ResetIcing(team, true);
                }

                return;
            }

            if (icingHasToBeWarned[team] != null && !((bool)icingHasToBeWarned[team]))
                return;

            if (!IsIcingPossible(puck, team, false) && _isIcingActive[team]) {
                WarnIcing(false, team);
                ResetIcing(team, true);
            }
            else if (!_isIcingActive[team] && IsIcingPossible(puck, team) && _puckZone == ZoneFunc.GetTeamZones(TeamFunc.GetOtherTeam(team))[1]) {
                _puckLastStateBeforeCall[Rule.Icing] = (puck.Rigidbody.transform.position, _puckZone);
                _isIcingActiveTimers[team].Change((int)(ServerConfig.Icing.MaxActiveTime * _arenaScaleZ), Timeout.Infinite);
                icingHasToBeWarned[team] = true;
                _isIcingActive[team] = true;

                _icingActiveSince[team] = DateTime.UtcNow;
                _deferredIcingUndecidedCount = 0;
                _deferredIcingUndecidedReason = "";
            }
        }

        /// <summary>
        /// Method that launches when the mod is being enabled.
        /// </summary>
        /// <returns>Bool, true if the mod successfully enabled.</returns>
        public bool OnEnable() {
            try {
                if (_harmonyPatched)
                    return true;

                Logging.Log($"Enabling...", ServerConfig, true);

                if (Application.version != Codebase.Constants.CURRENT_APPLICATION_VERSION)
                    Logging.LogWarning($"Server game version is {Application.version} and not {Codebase.Constants.CURRENT_APPLICATION_VERSION} !", ServerConfig);

                _harmony.PatchAll();
                //UnpatchStickFreezeFunctions();

                Logging.Log($"Enabled.", ServerConfig, true);

                NetworkCommunication.AddToNotLogList(DATA_NAMES_TO_IGNORE);

                if (ServerFunc.IsDedicatedServer()) {
                    if (NetworkManager.Singleton != null && NetworkManager.Singleton.CustomMessagingManager != null) {
                        Logging.Log($"RegisterNamedMessageHandler {Constants.FROM_CLIENT_TO_SERVER}.", ServerConfig);
                        NetworkManager.Singleton.CustomMessagingManager.RegisterNamedMessageHandler(Constants.FROM_CLIENT_TO_SERVER, ReceiveData);
                        _hasRegisteredWithNamedMessageHandler = true;
                    }

                    Logging.Log("Setting server sided config.", ServerConfig, true);
                    ServerConfig = Configs.ServerConfig.ReadConfig();
                    ServerConfigBackup = null;

                    PenaltyModule.ResetCoordinates();
                }
                else {
                    Logging.Log("Setting client sided config.", ServerConfig, true);
                    ClientConfig = Configs.ClientConfig.ReadConfig();

                    //_getStickLocation = new InputAction(binding: "<keyboard>/#(o)");
                    //_getStickLocation.Enable();
                }

                Logging.Log("Subscribing to events.", ServerConfig, true);

                if (ServerFunc.IsDedicatedServer()) {
                    EventManager.Subscribe<ClientConnectedToServer>(Event_Everyone_OnClientConnected);
                    EventManager.Subscribe<ClientDisconnectedFromServer>(Event_Everyone_OnClientDisconnected);
                    EventManager.Subscribe<PlayerGameStateChanged>(Event_Everyone_OnPlayerGameStateChanged);
                    EventManager.Subscribe<PlayerPositionChanged>(Event_Server_OnPlayerPositionChanged);
                    ModEvents.AddEventListener(Codebase.Constants.RULESET_MOD_NAME, Event_OnRulesetTrigger);
                    EventManager.Subscribe<PlayerBodySpawned>(Event_Everyone_OnPlayerBodySpawned);
                    ModEvents.AddEventListener(nameof(Event_CompetitiveAdjustments_OnArenaSync), Event_CompetitiveAdjustments_OnArenaSync);
                    EventManager.Subscribe<PlayerBodyIsSprintingChanged>(Event_Everyone_OnPlayerBodyIsSprintingChanged);
                    EventManager.Subscribe<PlayerTeamChangeRequested>(Event_Server_OnPlayerRequestTeam);

                    if (ServerConfig.Faceoff.FreezeSkatersBeforeDrop || ServerConfig.Faceoff.FreezeGoaliesBeforeDrop) {
                        // Create player unfreezer/tether system
                        GameObject playerUnfreezerObj = new GameObject("FaceOffPlayerUnfreezer");
                        _playerUnfreezer = playerUnfreezerObj.AddComponent<FaceOffPlayerUnfreezer>();
                        UnityEngine.Object.DontDestroyOnLoad(playerUnfreezerObj);
                    }

                    if (ServerConfig.Faceoff.EnableViolations)
                        CreatePuckValidator();
                }
                else {
                    EventManager.Subscribe<SceneLoaded>(Event_OnSceneLoaded);
                    EventManager.Subscribe<ClientStopped>(Event_OnClientStopped);
                    RefUIController.Initialize();
                }

                Logging.Log("Unpatching unused code depending on ServerConfig.", ServerConfig, true);

                if (ServerFunc.IsDedicatedServer()) {
                    if (!ServerConfig.FixOutOfBoundsLooping)
                        _harmony.Unpatch(typeof(PhysicsManager).GetMethod("Update", BindingFlags.NonPublic | BindingFlags.Instance), typeof(PhysicsManager_Update_PuckLoop_Patch).GetMethod("Postfix"));

                    if (!ServerConfig.Faceoff.UseCustomFaceoff) {
                        _harmony.Unpatch(typeof(PuckManager).GetMethod("SpawnPuck", BindingFlags.NonPublic | BindingFlags.Instance), typeof(PuckManager_SpawnPuck_Patch).GetMethod("Prefix"));
                        _harmony.Unpatch(typeof(Player).GetMethod(nameof(Player.Server_SpawnCharacter)), typeof(Player_Server_SpawnCharacter_Patch).GetMethod("Postfix"));
                    }

                    _harmony.Unpatch(typeof(PhysicsManager).GetMethod("Update", BindingFlags.NonPublic | BindingFlags.Instance), typeof(PhysicsManager_Update_ClientPatch).GetMethod("Postfix"));
                }
                else {
                    _harmony.Unpatch(typeof(PhysicsManager).GetMethod("Update", BindingFlags.NonPublic | BindingFlags.Instance), typeof(PhysicsManager_Update_PuckLoop_Patch).GetMethod("Postfix"));
                    _harmony.Unpatch(typeof(PhysicsManager).GetMethod("Update", BindingFlags.NonPublic | BindingFlags.Instance), typeof(PhysicsManager_Update_Patch).GetMethod("Postfix"));
                    _harmony.Unpatch(typeof(BaseGameMode<BaseGameModeConfig>).GetMethod("HandleGameStateChanged", BindingFlags.NonPublic | BindingFlags.Instance), typeof(BaseGameMode_HandleGameStateChanged_Patch).GetMethod("Prefix"));
                    _harmony.Unpatch(typeof(BaseGameMode<BaseGameModeConfig>).GetMethod("HandleGameStateChanged", BindingFlags.NonPublic | BindingFlags.Instance), typeof(BaseGameMode_HandleGameStateChanged_Patch).GetMethod("Postfix"));
                }

                _harmonyPatched = true;
                Logic = true;

                return true;
            }
            catch (Exception ex) {
                Logging.LogError($"Failed to enable.\n{ex}", ServerConfig);
            }

            return false;
        }

        /// <summary>
        /// Method that launches when the mod is being disabled.
        /// </summary>
        /// <returns>Bool, true if the mod successfully disabled.</returns>
        public bool OnDisable() {
            try {
                if (!_harmonyPatched)
                    return true;

                if (_refSignalsBlueTeam != null && _refSignalsBlueTeam.Errors.Count != 0) {
                    Logging.LogError("There was an error when initializing _refSignalsBlueTeam.", ServerConfig);
                    foreach (string error in _refSignalsBlueTeam.Errors)
                        Logging.LogError(error, ServerConfig);
                }

                if (_refSignalsRedTeam != null && _refSignalsRedTeam.Errors.Count != 0) {
                    Logging.LogError("There was an error when initializing _refSignalsRedTeam.", ServerConfig);
                    foreach (string error in _refSignalsRedTeam.Errors)
                        Logging.LogError(error, ServerConfig);
                }

                Logging.Log($"Disabling...", ServerConfig, true);

                Logging.Log("Unsubscribing from events.", ServerConfig, true);
                NetworkCommunication.RemoveFromNotLogList(DATA_NAMES_TO_IGNORE);
                if (ServerFunc.IsDedicatedServer()) {
                    EventManager.Unsubscribe<ClientConnectedToServer>(Event_Everyone_OnClientConnected);
                    EventManager.Unsubscribe<ClientDisconnectedFromServer>(Event_Everyone_OnClientDisconnected);
                    EventManager.Unsubscribe<PlayerGameStateChanged>(Event_Everyone_OnPlayerGameStateChanged);
                    EventManager.Unsubscribe<PlayerPositionChanged>(Event_Server_OnPlayerPositionChanged);
                    ModEvents.RemoveEventListener(Codebase.Constants.RULESET_MOD_NAME, Event_OnRulesetTrigger);
                    EventManager.Unsubscribe<PlayerBodySpawned>(Event_Everyone_OnPlayerBodySpawned);
                    ModEvents.RemoveEventListener(nameof(Event_CompetitiveAdjustments_OnArenaSync), Event_CompetitiveAdjustments_OnArenaSync);
                    EventManager.Unsubscribe<PlayerBodyIsSprintingChanged>(Event_Everyone_OnPlayerBodyIsSprintingChanged);
                    EventManager.Unsubscribe<PlayerTeamChangeRequested>(Event_Server_OnPlayerRequestTeam);
                    NetworkManager.Singleton?.CustomMessagingManager?.UnregisterNamedMessageHandler(Constants.FROM_CLIENT_TO_SERVER);
                }
                else {
                    EventManager.Unsubscribe<SceneLoaded>(Event_OnSceneLoaded);
                    EventManager.Unsubscribe<ClientStopped>(Event_OnClientStopped);
                    Event_OnClientStopped(new ClientStopped(false));
                    RefUIController.Dispose();
                    NetworkManager.Singleton?.CustomMessagingManager?.UnregisterNamedMessageHandler(Constants.FROM_SERVER_TO_CLIENT);
                    //_getStickLocation.Disable();
                }

                _hasRegisteredWithNamedMessageHandler = false;
                _serverHasResponded = false;
                _askServerForStartupDataCount = 0;

                if (_refSignalsBlueTeam != null) {
                    _refSignalsBlueTeam.StopAllSignals();
                    _refSignalsBlueTeam.DestroyGameObjects();
                    _refSignalsBlueTeam = null;
                }

                if (_refSignalsRedTeam != null) {
                    _refSignalsRedTeam.StopAllSignals();
                    _refSignalsRedTeam.DestroyGameObjects();
                    _refSignalsRedTeam = null;
                }

                PenLabelUI.Dispose();

                if (_playerUnfreezer != null) {
                    UnityEngine.Object.Destroy(_playerUnfreezer.gameObject);
                    _playerUnfreezer = null;
                }

                if (_puckValidator != null) {
                    UnityEngine.Object.Destroy(_puckValidator.gameObject);
                    _puckValidator = null;
                }

                if (_penaltiesLabelBlue != null) {
                    _penaltiesLabelBlue.RemoveFromHierarchy();
                    _penaltiesLabelBlue = null;
                }

                if (_penaltiesLabelRed != null) {
                    _penaltiesLabelRed.RemoveFromHierarchy();
                    _penaltiesLabelRed = null;
                }

                _harmony.UnpatchSelf();

                Logging.Log($"Disabled.", ServerConfig, true);

                _harmonyPatched = false;
                Logic = false;

                return true;
            }
            catch (Exception ex) {
                Logging.LogError($"Failed to disable.\n{ex}", ServerConfig);
            }

            return false;
        }

        /// <summary>
        /// Function that sends and sets the SOG for a player when a goal is scored.
        /// </summary>
        /// <param name="player">Player, player that scored.</param>
        private static void SendSOGDuringGoal(Player player) {
            try {
                ModEvents.TriggerEvent(Codebase.Constants.STATS_MOD_NAME, new Dictionary<string, object> { { Codebase.Constants.SOG, player.SteamId } });
                if (!NetworkCommunication.GetDataNamesToIgnore().Contains(Codebase.Constants.SOG))
                    Logging.Log($"Sent data \"{Codebase.Constants.SOG}\" to {Codebase.Constants.STATS_MOD_NAME}.", ServerConfig);
            }
            catch (Exception ex) {
                Logging.LogError($"Error in {nameof(SendSOGDuringGoal)}.\n{ex}", ServerConfig);
            }
        }

        internal static void PauseGame(bool callStopTicking = true) {
            if (callStopTicking) {
                PenaltyModule.PausePenalties();
                Managers.Game.Server_StopTicking();
            }
            else if (!_paused)
                PenaltyModule.PausePenalties();

            _paused = true;
        }

        internal static void UnpauseGame(GamePhase gamePhase, bool callStartTicking = true) {
            if (callStartTicking)
                Managers.Game.Server_StartTicking();

            if (gamePhase == GamePhase.Play)
                PenaltyModule.UnpausePenalties();

            _paused = false;
        }

        private static List<PlayerPosition> GetPositions(PlayerTeam team) {
            List<PlayerPosition> positions = new List<PlayerPosition>();
            foreach (PlayerPosition ppos in PlayerRegistry.GetPlayerPositions()) {
                if (ppos && ppos.Team == team)
                    positions.Add(ppos);
            }

            return positions;
        }

        internal static List<(string Position, bool IsPenalized)> GetClaimedPositions(PlayerTeam team) {
            List<PlayerPosition> positions = GetPositions(team);

            List<(string Position, bool IsPenalized)> claimedPositions = new List<(string, bool)>();
            foreach (PlayerPosition playerPosition in positions) {
                if (playerPosition.IsClaimed) {
                    string playerSteamId = playerPosition.ClaimedByPlayer.SteamId;
                    if (!PenaltyModule.PenalizedPlayers.Any(x => x.Key == playerSteamId) || PenaltyModule.PenalizedPlayers[playerSteamId].Count == 0)
                        claimedPositions.Add((playerPosition.Name, false));
                    else
                        claimedPositions.Add((playerPosition.Name, true));
                }
            }

            return claimedPositions;
        }

        internal static List<(string Position, bool IsPenalized)> GetFakedClaimedPositions(PlayerTeam team, List<(string Position, bool IsPenalized)> claimedPositions) {
            List<(string Position, bool IsPenalized)> fakedClaimedPositions = new List<(string Position, bool IsPenalized)>(claimedPositions);

            List<PlayerPosition> positions = GetPositions(team);

            foreach (PlayerPosition playerPosition in positions) {
                if (playerPosition.IsClaimed) {
                    string playerSteamId = playerPosition.ClaimedByPlayer.SteamId;
                    if (!PenaltyModule.PenalizedPlayers.Any(x => x.Key == playerSteamId) || PenaltyModule.PenalizedPlayers[playerSteamId].Count == 0) {
                        string positionName = PenaltyModule.FakePlayerPositionForFaceoffByAvailability(playerPosition.Name, team, fakedClaimedPositions);
                        if (!fakedClaimedPositions.Any(x => x.Position == positionName && x.IsPenalized == false))
                            fakedClaimedPositions.Add((positionName, false));
                    }
                }
            }

            return fakedClaimedPositions;
        }

        internal static bool PlayerWasCollidedRecently(string steamId, int milliseconds) {
            DateTime now = DateTime.UtcNow;
            return new List<PlayerCollision>(_playerCollisions).Any(x =>
                (x.Player1SteamId == steamId || x.Player2SteamId == steamId) &&
                (now - x.DateTime).TotalMilliseconds < milliseconds);
        }

        /// <summary>
        /// Function that checks if a player collided with any player other than the given one during a period of time.
        /// </summary>
        /// <param name="steamId">String, steam Id of the player.</param>
        /// <param name="exceptSteamId">String, steam Id of the player whose collisions are ignored.</param>
        /// <param name="from">DateTime, start of the period.</param>
        /// <param name="to">DateTime, end of the period.</param>
        /// <returns>Bool, true if the player collided with another player during the period.</returns>
        internal static bool PlayerCollidedWithAnotherPlayer(string steamId, string exceptSteamId, DateTime from, DateTime to) {
            return new List<PlayerCollision>(_playerCollisions).Any(x =>
                x.DateTime >= from && x.DateTime <= to &&
                ((x.Player1SteamId == steamId && x.Player2SteamId != exceptSteamId) || (x.Player2SteamId == steamId && x.Player1SteamId != exceptSteamId)));
        }

        internal static string GetPuckCarrierSteamId(bool checkForChallenge = true) {
            return Codebase.PlayerFunc.GetPlayerSteamIdInPossession(ServerConfig.MinPossessionMilliseconds,
                ServerConfig.MaxPossessionMilliseconds, _playersCurrentPuckTouch, _lastTimeOnCollisionStayOrExitWasCalled, checkForChallenge);
        }

        internal static bool PlayerTouchedPuckRecently(string steamId, int milliseconds) {
            return _playersOnPuckTipIncludedTime.TryGetValue(steamId, out var touch) &&
                (DateTime.UtcNow - touch.LastTouchTime).TotalMilliseconds < milliseconds;
        }

        /// <summary>
        /// Method that loads the assets for the client-side ref UI.
        /// </summary>
        private static void LoadAssets() {
            if (_refSignalsBlueTeam == null) {
                GameObject refSignalsBlueTeamGameObject = new GameObject(Constants.MOD_NAME + "RefSignalsBlueTeam");
                _refSignalsBlueTeam = refSignalsBlueTeamGameObject.AddComponent<RefSignals>();
                _refSignalsBlueTeam.LoadImages(PlayerTeam.Blue);
            }

            if (_refSignalsRedTeam == null) {
                GameObject refSignalsRedTeamGameObject = new GameObject(Constants.MOD_NAME + "RefSignalsRedTeam");
                _refSignalsRedTeam = refSignalsRedTeamGameObject.AddComponent<RefSignals>();
                _refSignalsRedTeam.LoadImages(PlayerTeam.Red);
            }

            PenLabelUI.AddPenaltiesLabel();
        }
        #endregion

        /*private static InputAction _getStickLocation;

        /// <summary>
        /// Class that patches the Update event from PlayerInput.
        /// </summary>
        [HarmonyPatch(typeof(PlayerInput), "Update")]
        public class PlayerInput_Update_Patch {
            [HarmonyPrefix]
            public static bool Prefix() {
                try {
                    // If this is the server, do not use the patch.
                    if (ServerFunc.IsDedicatedServer())
                        return true;

                    UIChat chat = UIChat.Instance;

                    if (chat.IsFocused)
                        return true;

                    if (_getStickLocation.WasPressedThisFrame()) {
                        Logging.Log($"Puck scale : {_puckScale}. Puck position : ZMin = {PuckRegistry.GetPuck().Rigidbody.transform.position.z - PuckRadius}, ZMax = {PuckRegistry.GetPuck().Rigidbody.transform.position.z + PuckRadius}", ClientConfig);
                        Logging.Log($"Player position : {PlayerRegistry.LocalPlayer.PlayerBody.Rigidbody.transform.position}", ClientConfig);
                    }

                }
                catch (Exception ex) {
                    Logging.LogError($"Error in PlayerInput_Update_Patch Prefix().\n{ex}", ClientConfig);
                }

                return true;
            }
        }*/
    }

    public enum Rule {
        None,
        [Description("OFFSIDE"), Category("ToString")]
        Offside,
        [Description("ICING"), Category("ToString")]
        Icing,
        [Description("HIGH STICK"), Category("ToString")]
        HighStick,
        [Description("GOALIE INTERFERENCE"), Category("ToString")]
        GoalieInt,
        [Description("OUT OF BOUNDS"), Category("ToString")]
        DelayOfGame,
        [Description("PENALTY"), Category("ToString")]
        Penalty,
    }

    public enum RefMode {
        AI = 0,
        Hybrid = 1,
        LinesmanOnly = 2,
        RefereeOnly = 3,
    }

    internal class PlayerCollision {
        internal string Player1SteamId { get; }

        internal string Player2SteamId { get; }

        internal PlayerTeam Player1Team { get; }

        internal PlayerTeam Player2Team { get; }

        internal float Force { get; }

        internal DateTime DateTime { get; }

        internal bool SameTeam => Player1Team == Player2Team;

        internal PlayerCollision(string player1SteamId, string player2SteamId, PlayerTeam player1Team, PlayerTeam player2Team, float force, DateTime dateTime) {
            Player1SteamId = player1SteamId;
            Player2SteamId = player2SteamId;
            Player1Team = player1Team;
            Player2Team = player2Team;
            Force = force;
            DateTime = dateTime;
        }

        internal PlayerCollision(string player1SteamId, string player2SteamId, PlayerTeam player1Team, PlayerTeam player2Team, float force) {
            Player1SteamId = player1SteamId;
            Player2SteamId = player2SteamId;
            Player1Team = player1Team;
            Player2Team = player2Team;
            Force = force;
            DateTime = DateTime.UtcNow;
        }
    }

    internal static class RefVote {
        private const int ADD_REF_MINIMUM_VOTES = 3;

        private const int REMOVE_REF_MINIMUM_VOTES = 1;

        private static Timer _addRefTimer = null;

        private static int _addRefVotes = 0;

        private static int _addRefVotesNeeded = ADD_REF_MINIMUM_VOTES;

        private static Player _addRefVotePlayer = null;

        private static readonly LockList<ulong> _addRefVoteClientIds = new LockList<ulong>();

        private static string _addRefVotePlayerSteamId = "";

        private static LockDictionary<string, DateTime> _lastAddRefVote = new LockDictionary<string, DateTime>();

        private static Timer _removeRefTimer = null;

        private static int _removeRefVotes = 0;

        private static int _removeRefVotesNeeded = REMOVE_REF_MINIMUM_VOTES;

        private static Player _removeRefVotePlayer = null;

        private static readonly LockList<ulong> _removeRefVoteClientIds = new LockList<ulong>();

        private static string _removeRefVotePlayerSteamId = "";

        private static LockDictionary<string, DateTime> _lastRemoveRef = new LockDictionary<string, DateTime>();

        internal static bool AddRefVotingInProgress => _addRefTimer != null;

        internal static bool RemoveRefVotingInProgress => _removeRefTimer != null;

        internal static void StartAddRefVote(int timeForVoteMilliseconds, int votesNeeded, Player player) {
            if (!Ruleset.ServerConfig.RefMode)
                return;

            string playerSteamId = player.SteamId;

            if (Ruleset.CurrentRefsSteamId.ContainsKey(playerSteamId))
                return;

            if (_lastAddRefVote.TryGetValue(playerSteamId, out DateTime lastAddVote)) {
                double secondsSinceLastAddVote = (DateTime.UtcNow - lastAddVote).TotalSeconds;
                if (secondsSinceLastAddVote < 30d) { // TODO : Config 30d.
                    secondsSinceLastAddVote = Math.Round(secondsSinceLastAddVote, 1, MidpointRounding.AwayFromZero);
                    NetworkCommunication.SendData("refvotecooldown", (30d - secondsSinceLastAddVote).ToString(CultureInfo.InvariantCulture), player.OwnerClientId, Constants.FROM_SERVER_TO_CLIENT, Ruleset.ServerConfig);
                    return;
                }
            }

            if (_lastRemoveRef.TryGetValue(playerSteamId, out DateTime lastRemove)) {
                double secondsSinceLastRemove = (DateTime.UtcNow - lastRemove).TotalSeconds;
                if (secondsSinceLastRemove < 600d) { // TODO : Config 600d.
                    secondsSinceLastRemove = Math.Round(secondsSinceLastRemove, 1, MidpointRounding.AwayFromZero);
                    NetworkCommunication.SendData("refvotecooldown", (600d - secondsSinceLastRemove).ToString(CultureInfo.InvariantCulture), player.OwnerClientId, Constants.FROM_SERVER_TO_CLIENT, Ruleset.ServerConfig);
                    return;
                }
            }

            if (votesNeeded < ADD_REF_MINIMUM_VOTES)
                votesNeeded = ADD_REF_MINIMUM_VOTES;

            StopAddRef();

            _addRefVotePlayer = player;
            _addRefVotePlayerSteamId = playerSteamId;

            _addRefTimer = new Timer((_) => {
                _lastAddRefVote.AddOrUpdate(_addRefVotePlayerSteamId, DateTime.UtcNow);
                StopAddRef();
                if (_addRefVotePlayer == null || !_addRefVotePlayer) {
                    Ruleset.SystemChatMessages.Add($"Add referee vote expired.");
                    return;
                }
                Ruleset.SystemChatMessages.Add($"Add referee #{_addRefVotePlayer.Number} {_addRefVotePlayer.Username} vote expired.");
            },
            null, timeForVoteMilliseconds, Timeout.Infinite);

            _addRefVotesNeeded = votesNeeded;
            AddRefVote(player.OwnerClientId);
        }

        internal static void StopAddRef() {
            if (_addRefTimer != null) {
                _addRefTimer.Change(Timeout.Infinite, Timeout.Infinite);
                _addRefTimer.Dispose();
                _addRefTimer = null;
            }

            _addRefVoteClientIds.Clear();
            Interlocked.Exchange(ref _addRefVotes, 0);
        }

        internal static void AddRefVote(ulong clientId) {
            if (_addRefVoteClientIds.Contains(clientId))
                return;

            _addRefVoteClientIds.Add(clientId);

            Interlocked.Increment(ref _addRefVotes);
            if (_addRefVotes >= _addRefVotesNeeded) {
                StopAddRef();
                if (_addRefVotePlayer == null || !_addRefVotePlayer)
                    return;

                AddRef(_addRefVotePlayer.SteamId);
            }
            else
                Ruleset.SystemChatMessages.Add($"Add referee #{_addRefVotePlayer.Number} {_addRefVotePlayer.Username} votes needed {_addRefVotes}/{_addRefVotesNeeded}. (/voteref)");
        }

        internal static void AddRef(string steamId, bool showMessage = true) {
            if (Ruleset.CurrentRefsSteamId.ContainsKey(steamId))
                return;

            Player newRef = PlayerRegistry.GetPlayerBySteamId(steamId);
            if (newRef == null || !newRef || newRef.Team != PlayerTeam.Spectator)
                return;

            _lastAddRefVote.AddOrUpdate(steamId, DateTime.UtcNow);

            int refModeGameAmount = Ruleset.ServerConfig.RefModeGameAmount;
            if (Managers.Game.Phase == GamePhase.Warmup || Managers.Game.Phase == GamePhase.GameOver || Managers.Game.Phase == GamePhase.PostGame)
                refModeGameAmount += 1;

            Ruleset.CurrentRefsSteamId.Add(steamId, refModeGameAmount);
            if (Ruleset.CurrentRefsSteamId.Count == 1 && Ruleset.CurrentRefMode == RefMode.AI)
                Ruleset.ChangeRefMode(RefMode.Hybrid);

            if (showMessage) {
                Ruleset.SystemChatMessages.Add($"#{newRef.Number} {newRef.Username} is now a referee for {Ruleset.ServerConfig.RefModeGameAmount} game{(Ruleset.ServerConfig.RefModeGameAmount > 1 ? "s" : "")}. {Ruleset.REF_UI_KEY_MESSAGE_SUFFIX}");
                Logging.Log($"Added #{newRef.Number} {newRef.Username} [{newRef.SteamId}] as a referee for {Ruleset.ServerConfig.RefModeGameAmount} game{(Ruleset.ServerConfig.RefModeGameAmount > 1 ? "s" : "")}.", Ruleset.ServerConfig);
            }
        }

        internal static void StartRemoveRefVote(int timeForVoteMilliseconds, int votesNeeded, Player player) {
            if (!Ruleset.ServerConfig.RefMode)
                return;

            string playerSteamId = player.SteamId;

            if (!Ruleset.CurrentRefsSteamId.ContainsKey(playerSteamId))
                return;

            if (votesNeeded < REMOVE_REF_MINIMUM_VOTES)
                votesNeeded = REMOVE_REF_MINIMUM_VOTES;

            StopRemoveRef();

            _removeRefVotePlayer = player;
            _removeRefVotePlayerSteamId = playerSteamId;

            _removeRefTimer = new Timer((_) => {
                StopRemoveRef();
                Ruleset.SystemChatMessages.Add($"Remove referee #{_removeRefVotePlayer.Number} {_removeRefVotePlayer.Username} vote expired.");
            },
            null, timeForVoteMilliseconds, Timeout.Infinite);

            _removeRefVotesNeeded = votesNeeded;
            RemoveRefVote(player.OwnerClientId);
        }

        internal static void StopRemoveRef() {
            if (_removeRefTimer != null) {
                _removeRefTimer.Change(Timeout.Infinite, Timeout.Infinite);
                _removeRefTimer.Dispose();
                _removeRefTimer = null;
            }

            _removeRefVoteClientIds.Clear();
            Interlocked.Exchange(ref _removeRefVotes, 0);
        }

        internal static void RemoveRefVote(ulong clientId) {
            if (_removeRefVoteClientIds.Contains(clientId))
                return;

            _removeRefVoteClientIds.Add(clientId);

            Interlocked.Increment(ref _removeRefVotes);
            if (_removeRefVotes >= _removeRefVotesNeeded)
                RemoveRef(_removeRefVotePlayerSteamId, true);
            else
                Ruleset.SystemChatMessages.Add($"Remove referee #{_removeRefVotePlayer.Number} {_removeRefVotePlayer.Username} votes needed {_removeRefVotes}/{_removeRefVotesNeeded}. (/voteremoveref)");
        }

        internal static void RemoveRef(string steamId, bool addCooldown = false) {
            if (_removeRefVotePlayerSteamId == steamId)
                StopRemoveRef();

            if (_addRefVotePlayerSteamId == steamId)
                StopAddRef();

            if (!Ruleset.CurrentRefsSteamId.ContainsKey(steamId))
                return;

            Player removeRefVotePlayer = _removeRefVotePlayer;
            if (_removeRefVotePlayerSteamId == steamId)
                StopRemoveRef();
            else {
                removeRefVotePlayer = PlayerRegistry.GetPlayerBySteamId(steamId);
                if (!removeRefVotePlayer)
                    removeRefVotePlayer = null;
            }

            if (addCooldown)
                _lastRemoveRef.AddOrUpdate(steamId, DateTime.UtcNow);

            Ruleset.CurrentRefsSteamId.Remove(steamId);
            if (Ruleset.CurrentRefsSteamId.Count == 0)
                Ruleset.ChangeRefMode(RefMode.AI);

            if (removeRefVotePlayer == null || !removeRefVotePlayer)
                return;

            Ruleset.SystemChatMessages.Add($"#{removeRefVotePlayer.Number} {removeRefVotePlayer.Username} is not a referee anymore.");
            Logging.Log($"Removed #{removeRefVotePlayer.Number} {removeRefVotePlayer.Username} [{steamId}] as a referee.", Ruleset.ServerConfig);
        }

        internal static void RemoveAllRefs(bool forceRemoveAll = true) {
            if (forceRemoveAll)
                Ruleset.CurrentRefsSteamId.Clear();
            else {
                foreach (var kvp in new Dictionary<string, int>(Ruleset.CurrentRefsSteamId)) {
                    Ruleset.CurrentRefsSteamId[kvp.Key] = kvp.Value - 1;
                    if (Ruleset.CurrentRefsSteamId[kvp.Key] <= 0)
                        RemoveRef(kvp.Key);
                }
            }

            if (Ruleset.CurrentRefsSteamId.Count == 0)
                Ruleset.ChangeRefMode(RefMode.AI);
        }
    }

    internal class PlayerIcing {
        internal PlayerTeam Team { get; set; }

        internal float X { get; set; }

        internal float Z { get; set; }

        internal bool IsBehindBlueTeamHashmarks { get; set; }

        internal bool IsBehindRedTeamHashmarks { get; set; }

        internal bool IsBehindHashmarks => IsBehindBlueTeamHashmarks || IsBehindRedTeamHashmarks;
    }

    internal class PlayerSprint {
        private double _totalSprintTime = 0;
        internal DateTime LastSprintTime { get; set; } = DateTime.UtcNow;

        internal double TotalSprintTime {
            get {
                if (IsSprinting)
                    return (DateTime.UtcNow - LastSprintTime).TotalMilliseconds + _totalSprintTime;

                return _totalSprintTime;
            }
            set {
                _totalSprintTime = value;
            }
        }

        internal bool IsSprinting { get; set; } = true;

        internal bool WasSprinting(int millisecondsAgo) {
            return IsSprinting || (DateTime.UtcNow - LastSprintTime).TotalMilliseconds < millisecondsAgo;
        }
    }

    internal class OffsideObject {
        internal PlayerTeam Team { get; set; } = PlayerTeam.None;

        internal bool IsOffside { get; set; } = false;

        internal DateTime Time { get; set; } = DateTime.MaxValue;

        internal OffsideObject() { }

        internal OffsideObject(PlayerTeam team) {
            Team = team;
            IsOffside = Ruleset.IsOffside(team);
            if (IsOffside)
                Time = Ruleset.GetOffsideLongestTime(team);
            else
                Time = DateTime.UtcNow;
        }

        internal OffsideObject(PlayerTeam team, bool isOffside) {
            Team = team;
            IsOffside = isOffside;
        }

        internal OffsideObject(PlayerTeam team, bool isOffside, DateTime time) {
            Team = team;
            IsOffside = isOffside;
            Time = time;
        }
    }

    internal class IcingObject {
        internal Stopwatch Watch { get; set; } = null;

        internal float Delta { get; set; } = 0;

        internal bool DeltaHasBeenChecked { get; set; } = false;

        internal int FrameCheck { get; set; } = 0;

        internal bool AnySkaterBehindHashmarks { get; set; } = false;

        /// <summary>
        /// Dictionary of string and Stopwatch, skaters of the defending team (Steam Id) that are close enough to touch the puck and since when. Used to wave off the icing if the puck is avoided.
        /// </summary>
        internal Dictionary<string, Stopwatch> PuckInReachWatches { get; } = new Dictionary<string, Stopwatch>();

        /// <summary>
        /// Stopwatch, time since PuckInReachWatches was last updated.
        /// </summary>
        internal Stopwatch LastPuckInReachCheckWatch { get; } = Stopwatch.StartNew();

        /// <summary>
        /// Zone, zone of the puck when it left the stick. Used for the time limit of the icing.
        /// </summary>
        internal Codebase.Zone PuckZone { get; set; } = ZoneFunc.DEFAULT_ZONE;

        internal IcingObject() { }

        internal IcingObject(Stopwatch watch, float delta, bool anySkaterBehindHashmarks, Codebase.Zone puckZone) {
            Watch = watch;
            Delta = delta;
            AnySkaterBehindHashmarks = anySkaterBehindHashmarks;
            PuckZone = puckZone;
        }
    }

    internal class HighStickObject {
        private bool _handPass = false;

        internal PlayerTeam Team { get; set; } = PlayerTeam.None;

        internal bool IsActive { get; set; } = false;

        internal bool AboveShoulders { get; set; } = false;

        internal bool HandPass {
            get => _handPass && AboveShoulders;
            set => _handPass = value;
        }

        internal string PlayerSteamId = string.Empty;

        internal HighStickObject() { }

        internal HighStickObject(PlayerTeam team, bool isActive, bool aboveShoulders, bool handPass, string playerSteamId) {
            Team = team;
            IsActive = isActive;
            AboveShoulders = aboveShoulders;
            HandPass = handPass;
            PlayerSteamId = playerSteamId;
        }
    }

    internal class PlayerWithCoordinate {
        internal Player Player { get; set; }

        internal Vector3 Position { get; set; }

        internal Quaternion Rotation { get; set; }
    }

    internal class FaceoffState {
        internal int PeriodTickRemaining { get; set; } = 0;

        internal FaceoffSpot FaceoffSpot { get; set; } = FaceoffSpot.Center;

        internal int BlueScore { get; set; } = 0;

        internal int RedScore { get; set; } = 0;

        internal int Period { get; set; } = 1;

        internal bool IsOvertime { get; set; } = false;

        internal DateTime DateTime { get; } = DateTime.UtcNow;

        internal FaceoffState() { }

        internal FaceoffState(int periodTickRemaining, FaceoffSpot faceoffSpot, int blueScore, int redScore, int period, bool isOvertime) {
            PeriodTickRemaining = periodTickRemaining;
            FaceoffSpot = faceoffSpot;
            BlueScore = blueScore;
            RedScore = redScore;
            Period = period;
            IsOvertime = isOvertime;
        }
    }

    public static class EnumExtensions {
        public static string GetDescription(this Enum enumValue, string category = "") {
            // Get the FieldInfo for the enum member
            FieldInfo fieldInfo = enumValue.GetType().GetField(enumValue.ToString());

            // Check if the field exists and has a DescriptionAttribute
            if (fieldInfo != null) {
                if (!string.IsNullOrEmpty(category)) {
                    CategoryAttribute[] categoryAttributes = (CategoryAttribute[])fieldInfo.GetCustomAttributes(typeof(CategoryAttribute), false);
                    if (categoryAttributes == null || categoryAttributes.Length == 0 || categoryAttributes[0].Category.ToLower() != category.ToLower())
                        return enumValue.ToString();
                }

                DescriptionAttribute[] descriptionAttributes = (DescriptionAttribute[])fieldInfo.GetCustomAttributes(typeof(DescriptionAttribute), false);
                if (descriptionAttributes != null && descriptionAttributes.Length > 0)
                    return descriptionAttributes[0].Description;
            }

            return enumValue.ToString();
        }
    }

    public static class Vector3Extensions {
        /// <summary>
        /// Determines which side of the line from A to B the point P lies on.
        /// </summary>
        /// <param name="P">The point to check.</param>
        /// <param name="A">Start point of the line.</param>
        /// <param name="B">End point of the line.</param>
        /// <returns>
        /// A positive value if P is to the "left" of the line AB.
        /// A negative value if P is to the "right" of the line AB.
        /// Zero if P is collinear with the line AB.
        /// </returns>
        public static float GetSideOfLine(this Vector3 P, Vector3 A, Vector3 B) {
            // The 2D "cross product" (signed area of the triangle formed by A, B, P)
            // cross = (P.x - A.x) * (B.z - A.z) - (P.z - A.z) * (B.x - A.x);
            return (P.x - A.x) * (B.z - A.z) - (P.z - A.z) * (B.x - A.x);
        }
    }
}
