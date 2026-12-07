using Codebase.Configs;
using System.Collections.Generic;

namespace oomtm450PuckMod_Ruleset.Configs {
    /// <summary>
    /// Class containing the old configuration from oomtm450_ruleset_serverconfig.json used for this mod.
    /// </summary>
    public class OldServerConfig : ISubConfig {
        #region Properties
        /// <summary>
        /// Bool, true if the info logs must be printed.
        /// </summary>
        public bool LogInfo { get; } = true;

        /// <summary>
        /// OldOffsideConfig, config related to offsides.
        /// </summary>
        public OldOffsideConfig Offside { get; } = new OldOffsideConfig();

        /// <summary>
        /// OldIcingConfig, config related to icings.
        /// </summary>
        public OldIcingConfig Icing { get; } = new OldIcingConfig();

        /// <summary>
        /// OldHighStickConfig, config related to high sticks.
        /// </summary>
        public OldHighStickConfig HighStick { get; } = new OldHighStickConfig();

        /// <summary>
        /// OldGIntConfig, config related to goalie interferences.
        /// </summary>
        public OldGIntConfig GInt { get; } = new OldGIntConfig();

        /// <summary>
        /// OldPenaltyConfig, config related to penalties.
        /// </summary>
        public OldPenaltyConfig Penalty { get; } = new OldPenaltyConfig();

        /// <summary>
        /// OldFaceoffConfig, config related to faceoffs.
        /// </summary>
        public OldFaceoffConfig Faceoff { get; } = new OldFaceoffConfig();

        /// <summary>
        /// Int, number of milliseconds for a puck to not be considered tipped by a player's stick.
        /// </summary>
        public int MaxTippedMilliseconds { get; } = 31; // TODO : Change next release.

        /// <summary>
        /// Float, puck speed tipping ratio.
        /// </summary>
        public float PuckSpeedTippingRatio { get; } = 0.025f;

        /// <summary>
        /// Int, number of milliseconds for a possession to be considered with challenge.
        /// </summary>
        public int MinPossessionMilliseconds { get; } = 333;

        /// <summary>
        /// Int, number of milliseconds for a possession to be considered without challenging.
        /// </summary>
        public int MaxPossessionMilliseconds { get; } = 1250;

        /// <summary>
        /// Bool, authorize ref mode to be voted or activated by an admin.
        /// </summary>
        public bool RefMode { get; } = true;

        /// <summary>
        /// Int, number of games a newly added ref will be doing before being automaticaly removed.
        /// </summary>
        public int RefModeGameAmount { get; } = 2;

        /// <summary>
        /// Float, default standing player height.
        /// </summary>
        public float DefaultPlayerHeight { get; } = 0.0338f; // TODO : Check in new Puck build.

        /// <summary>
        /// Bool, true the mod has to log all phase changes and stoppages.
        /// </summary>
        public bool LogPhaseChangeAndStoppage { get; } = true;

        /// <summary>
        /// Bool, true if the glass barriers has to be lowered.
        /// </summary>
        public bool LowerBarriers { get; } = true;

        /// <summary>
        /// Float, Y offset to use when teleporting/spawning players and pucks related to Ruleset.
        /// </summary>
        public float YOffsetForTeleport { get; } = 0.01f;
        /// <summary>
        /// Bool, true if the out of bounds looping bug has to be fixed.
        /// </summary>
        public bool FixOutOfBoundsLooping { get; } = true;
        #endregion

        #region Methods/Functions
        /// <summary>
        /// Method that updates this config with the new default values, if the old default values were used.
        /// </summary>
        /// <param name="oldConfig">ISubConfig, config with old values.</param>
        /// <exception cref="System.NotImplementedException">The old configs UpdateDefaultValues are not to be used.</exception>
        public void UpdateDefaultValues(ISubConfig oldConfig) {
            throw new System.NotImplementedException();
        }
        #endregion
    }

    /// <summary>
    /// Class containing the old config for penalties.
    /// </summary>
    public class OldPenaltyConfig : ISubConfig {
        /// <summary>
        /// Int, max number of penalties given to one player.
        /// </summary>
        public int MaxPenaltiesCountPerPlayer { get; } = 2;
        /// <summary>
        /// Int, max number of penalized players per team.
        /// </summary>
        public int MaxPenalizedPlayersPerTeam { get; } = 2;
        /// <summary>
        /// Int, maximum number of players per team where penalties don't count.
        /// </summary>
        public int MaximumPenaltyImmunedPlayersCountPerTeam { get; } = 2;

        /// <summary>
        /// Bool, true if player interference is enabled.
        /// </summary>
        public bool Interference { get; } = true;
        /// <summary>
        /// Int, time in the box for a player interference penalty in milliseconds.
        /// </summary>
        public int InterferenceTime { get; } = 45000;
        /// <summary>
        /// Int, interference can be called after this number of milliseconds after touching the puck.
        /// </summary>
        public int InterferenceMillisecondsThreshold { get; } = 1600;
        /// <summary>
        /// Int, interference can be called after this number of milliseconds after the player hit fell.
        /// </summary>
        public int InterferenceOnSamePlayerMillisecondsThreshold { get; } = 5000;
        /// <summary>
        /// Float, minimum y for a hit to be considered.
        /// </summary>
        public float JumpHeightMinimum { get; } = 0.044f;

        /// <summary>
        /// Bool, true if goalie interference is enabled.
        /// </summary>
        public bool GoalieInterference { get; } = true;
        /// <summary>
        /// Int, time in the box for a goalie interference penalty in milliseconds.
        /// </summary>
        public int GoalieInterferenceTime { get; } = 45000;

        /// <summary>
        /// Int, time for a late slip/fall to be considered as interference against the opposing player.
        /// </summary>
        public int LateInterferenceTimeThreshold { get; } = 500;

        /// <summary>
        /// Bool, true if delay of game is enabled and the invisible wall has to be lowered.
        /// </summary>
        public bool DelayOfGame { get; } = true;
        /// <summary>
        /// Int, time in the box for a delay of game penalty in milliseconds.
        /// </summary>
        public int DelayOfGameTime { get; } = 45000;
        /// <summary>
        /// Float, delta of the puck Z direction to use with the delay of game.
        /// </summary>
        public float DelayOfGameZDelta { get; } = 0.0125f;
        /// <summary>
        /// Int, delay of game can be called if someone didn't touch the puck this number of milliseconds before leaving the stick.
        /// </summary>
        public int DelayOfGameMillisecondsThreshold { get; } = 25;
        /// <summary>
        /// Int, delay of game can be called after this number of milliseconds after a faceoff since the last touch.
        /// </summary>
        public int DelayOfGameFaceoffProtectionMilliseconds { get; } = 2250;

        /// <summary>
        /// Bool, true if faceoff violation penalty is enabled.
        /// </summary>
        public bool FaceoffViolation { get; } = true;
        /// <summary>
        /// Int, time in the box for a faceoff violation penalty in milliseconds.
        /// </summary>
        public int FaceoffViolationTime { get; } = 30000;

        /// <summary>
        /// Bool, true if embellishment penalty is enabled.
        /// </summary>
        public bool Embellishment { get; } = true;
        /// <summary>
        /// Int, time in the box for an embellishment penalty in milliseconds.
        /// </summary>
        public int EmbellishmentTime { get; } = 30000;
        /// <summary>
        /// Int, embellishment can be called after this number of milliseconds after the player gets up.
        /// </summary>
        public int EmbellishmentMillisecondsThreshold { get; } = 3250;
        /// <summary>
        /// Int, chance for an embellishment to be called. (2 is equal to 50%. 1 / 50 * 100 = 2)
        /// </summary>
        public int EmbellishmentChancePercInverse { get; } = 2;

        /// <summary>
        /// Bool, true if roughing penalty is enabled. (Embellishment revenge call, can't be called if Embellishment is off)
        /// </summary>
        public bool Roughing { get; } = true;
        /// <summary>
        /// Int, time in the box for a roughing penalty in milliseconds.
        /// </summary>
        public int RoughingTime { get; } = 30000;
        /// <summary>
        /// Int, roughing can be called after this number of milliseconds after the player gets up.
        /// </summary>
        public int RoughingMillisecondsThreshold { get; } = 6500;
        /// <summary>
        /// Int, chance for an roughing to be called. (1 is equal to 100%. 1 / 100 * 100 = 1)
        /// </summary>
        public int RoughingChancePercInverse { get; } = 2;

        /// <summary>
        /// Bool, true if charging penalty is enabled.
        /// </summary>
        public bool Charging { get; } = true;
        /// <summary>
        /// Int, time in the box for a charging penalty in milliseconds.
        /// </summary>
        public int ChargingTime { get; } = 45000;
        /// <summary>
        /// Float, skater's speed threshold to call a charging penalty.
        /// </summary>
        public float ChargingSpeedThreshold { get; } = 8.7f;
        /// <summary>
        /// Int, skater's last sprint timespan threshold to call a charging penalty in milliseconds.
        /// </summary>
        public int ChargingLastSprintTimeThreshold { get; } = 500;
        /// <summary>
        /// Int, skater's last sprint minimum total time to call a charging penalty in milliseconds.
        /// </summary>
        public int ChargingMinimumTotalSprintTime { get; } = 1400;

        /// <summary>
        /// Bool, true if slashing is enabled.
        /// </summary>
        public bool Slashing { get; } = true;
        /// <summary>
        /// Int, time in the box for a slashing penalty in milliseconds.
        /// </summary>
        public int SlashingTime { get; } = PenaltyModule.LONG_PENALTY_TIME_MS;
        /// <summary>
        /// Int, time between allowed slashes in milliseconds.
        /// </summary>
        public int SlashingAllowedHitMillisecondsThreshold { get; } = 400;
        /// <summary>
        /// Float, slash force threshold to consider a slashing penalty.
        /// </summary>
        public float SlashingForceThreshold { get; } = 10f;

        /// <summary>
        /// Bool, true if high stick penalty is enabled.
        /// </summary>
        public bool HighStick { get; } = true;
        /// <summary>
        /// Int, time in the box for a high stick penalty in milliseconds.
        /// </summary>
        public int HighStickTime { get; } = PenaltyModule.LONG_PENALTY_TIME_MS;
        /// <summary>
        /// Float, high stick force threshold to consider a slashing penalty.
        /// </summary>
        public float HighStickForceThreshold { get; } = 10f;

        /// <summary>
        /// Bool, true if hooking is enabled.
        /// </summary>
        public bool Hooking { get; } = true;
        /// <summary>
        /// Int, time in the box for a hooking penalty in milliseconds.
        /// </summary>
        public int HookingTime { get; } = PenaltyModule.LONG_PENALTY_TIME_MS;
        /// <summary>
        /// Float, hooking force threshold to consider a hooking penalty.
        /// </summary>
        public float HookingForceThreshold { get; } = 10f;

        /// <summary>
        /// Method that updates this config with the new default values, if the old default values were used.
        /// </summary>
        /// <param name="oldConfig">ISubConfig, config with old values.</param>
        /// <exception cref="System.NotImplementedException">The old configs UpdateDefaultValues are not to be used.</exception>
        public void UpdateDefaultValues(ISubConfig oldConfig) {
            throw new System.NotImplementedException();
        }
    }

    /// <summary>
    /// Class containing the old config for offsides.
    /// </summary>
    public class OldOffsideConfig : ISubConfig {
        /// <summary>
        /// Bool, true if blue team offsides are activated.
        /// </summary>
        public bool BlueTeam { get; } = true;

        /// <summary>
        /// Bool, true if red team offsides are activated.
        /// </summary>
        public bool RedTeam { get; } = true;

        /// <summary>
        /// Bool, true if blue team intentional offsides are activated.
        /// </summary>
        public bool IntentionalOffsideBlueTeam { get; } = true;

        /// <summary>
        /// Bool, true if red team intentional offsides are activated.
        /// </summary>
        public bool IntentionalOffsideRedTeam { get; } = true;

        /// <summary>
        /// Int, threshold for an intentional offside to be called in milliseconds.
        /// </summary>
        public int IntentionalOffsideMillisecondsThreshold { get; } = 3750;

        /// <summary>
        /// Method that updates this config with the new default values, if the old default values were used.
        /// </summary>
        /// <param name="oldConfig">ISubConfig, config with old values.</param>
        /// <exception cref="System.NotImplementedException">The old configs UpdateDefaultValues are not to be used.</exception>
        public void UpdateDefaultValues(ISubConfig oldConfig) {
            throw new System.NotImplementedException();
        }
    }

    /// <summary>
    /// Class containing the old config for icings.
    /// </summary>
    public class OldIcingConfig : ISubConfig {
        /// <summary>
        /// Bool, true if blue team icings are activated.
        /// </summary>
        public bool BlueTeam { get; } = true;

        /// <summary>
        /// Bool, true if red team icings are activated.
        /// </summary>
        public bool RedTeam { get; } = true;

        /// <summary>
        /// Bool, true if deferred icing is activated. If false, icing will be called when the puck is touched.
        /// </summary>
        public bool Deferred { get; } = true;

        /// <summary>
        /// Double, deferred icing max possible time multiplicator.
        /// </summary>
        public double DeferredMaxPossibleTimeMultiplicator { get; } = 310d;

        /// <summary>
        /// Double, deferred icing max possible time addition (after multiplicator).
        /// </summary>
        public double DeferredMaxPossibleTimeAddition { get; } = 10150d; // TODO : Change after release.

        /// <summary>
        /// Float, deferred icing max possible time substraction depending of players distance to puck (after addition).
        /// </summary>
        public float DeferredMaxPossibleTimeDistanceDelta { get; } = 168f; // TODO : Change after release.

        /// <summary>
        /// Dictionary of Zone and float, number of milliseconds after puck exiting the stick before arriving behind the goal line to not be considered for icing for each zone.
        /// </summary>
        public Dictionary<Codebase.Zone, float> MaxPossibleTime { get; } = new Dictionary<Codebase.Zone, float> { // TODO : Change after release.
            { Codebase.Zone.BlueTeam_BehindGoalLine, 10150f },
            { Codebase.Zone.RedTeam_BehindGoalLine, 10150f },
            { Codebase.Zone.BlueTeam_Zone, 8325f },
            { Codebase.Zone.RedTeam_Zone, 8325f },
            { Codebase.Zone.BlueTeam_Center, 6075f },
            { Codebase.Zone.RedTeam_Center, 6075f },
        };

        /// <summary>
        /// Int, number of milliseconds for icing to be called off if it has not being called.
        /// </summary>
        public int MaxActiveTime { get; } = 12000;

        /// <summary>
        /// Float, delta used to calculate the dynamic icing possible times.
        /// </summary>
        public float Delta { get; } = 22f;

        /// <summary>
        /// Float, max height before deferred icing does not check for possibility that the other team touches the puck before icing.
        /// </summary>
        public float DeferredMaxHeight { get; } = 0.75f;

        /// <summary>
        /// Bool, true if icing team stamina has to be drained.
        /// </summary>
        public bool StaminaDrain { get; } = true;

        /// <summary>
        /// Bool, true if icing team goalie stamina has to be drained.
        /// </summary>
        public bool StaminaDrainGoalie { get; } = true;

        /// <summary>
        /// Float, amount to divide the stamina by for the team causing the icing if StaminaDrain is on.
        /// </summary>
        public float StaminaDrainDivisionAmount { get; } = 2.5f;

        /// <summary>
        /// Float, amount to remove from StaminaDrainDivisionAmount when applying additional stamina drain penalties.
        /// </summary>
        public float StaminaDrainDivisionAmountPenaltyDelta { get; } = 0.5f;

        /// <summary>
        /// Float, amount to divide the stamina by for the team causing the icing if StaminaDrain is on.
        /// </summary>
        public float StaminaDrainDivisionAmountGoalie { get; } = 2f;

        /// <summary>
        /// Float, amount to remove from StaminaDrainDivisionAmount when applying additional stamina drain penalties.
        /// </summary>
        public float StaminaDrainDivisionAmountPenaltyDeltaGoalie { get; } = 1f;

        /// <summary>
        /// Int, time between 2 icings to apply additional stamina drain penalties.
        /// </summary>
        public int StaminaDrainDivisionAmountPenaltyTime { get; } = 21;

        /// <summary>
        /// Bool, true if a goalie gets out of his crease cancels an icing for the other team.
        /// </summary>
        public bool GoalieOutOfCreaseCancelsIcing { get; } = true;

        /// <summary>
        /// Bool, true if a skater camping behind his hashmarks cancels an icing for the other team.
        /// </summary>
        public bool SkaterBehindHashmarksCancelsIcing { get; } = false;

        /// <summary>
        /// Method that updates this config with the new default values, if the old default values were used.
        /// </summary>
        /// <param name="oldConfig">ISubConfig, config with old values.</param>
        /// <exception cref="System.NotImplementedException">The old configs UpdateDefaultValues are not to be used.</exception>
        public void UpdateDefaultValues(ISubConfig oldConfig) {
            throw new System.NotImplementedException();
        }
    }

    /// <summary>
    /// Class containing the old config for high sticks.
    /// </summary>
    public class OldHighStickConfig : ISubConfig {
        /// <summary>
        /// Bool, true if blue team high stick are activated.
        /// </summary>
        public bool BlueTeam { get; } = true;

        /// <summary>
        /// Bool, true if red team high stick are activated.
        /// </summary>
        public bool RedTeam { get; } = true;

        /// <summary>
        /// Float, base height before hitting the puck with a stick is considered high stick.
        /// </summary>
        public float MaxHeight { get; } = 1.882f;

        /// <summary>
        /// Float, base height before hitting the puck with a stick is considered high stick for a no goal situation.
        /// </summary>
        public float MaxHeightNoGoal { get; } = 1.81f;

        /// <summary>
        /// Int, number of milliseconds after a high stick to not be considered.
        /// </summary>
        public int MaxMilliseconds { get; } = 8000;

        /// <summary>
        /// Float, delta used to calculate the high stick maximum frames before activation.
        /// </summary>
        public float Delta { get; } = 18f;

        /// <summary>
        /// Bool, true to make a high stick a hand pass situation for blue team.
        /// </summary>
        public bool HandPassBlueTeam { get; } = true;

        /// <summary>
        /// Bool, true to make a high stick a hand pass situation for red team.
        /// </summary>
        public bool HandPassRedTeam { get; } = true;

        /// <summary>
        /// Bool, true to make only jumping high stick a hand pass situation.
        /// </summary>
        public bool HandPassWhileJumpingOnly { get; } = false;

        /// <summary>
        /// Method that updates this config with the new default values, if the old default values were used.
        /// </summary>
        /// <param name="oldConfig">ISubConfig, config with old values.</param>
        /// <exception cref="System.NotImplementedException">The old configs UpdateDefaultValues are not to be used.</exception>
        public void UpdateDefaultValues(ISubConfig oldConfig) {
            throw new System.NotImplementedException();
        }
    }

    /// <summary>
    /// Class containing the old config for goalie interferences.
    /// </summary>
    public class OldGIntConfig : ISubConfig {
        /// <summary>
        /// Bool, true if blue team is able to get their goal called off because of goalie interference.
        /// </summary>
        public bool BlueTeam { get; } = true;

        /// <summary>
        /// Bool, true if red team is able to get their goal called off because of goalie interference.
        /// </summary>
        public bool RedTeam { get; } = true;

        /// <summary>
        /// Int, number of milliseconds after a push on the goalie to be considered no goal.
        /// </summary>
        public int PushNoGoalMilliseconds { get; } = 3400;  // TODO : Change after release.

        /// <summary>
        /// Int, number of milliseconds after the first push on the goalie where a goal still counts.
        /// </summary>
        public int PushGoalGraceMilliseconds { get; set; } = 200;

        /// <summary>
        /// Float, force threshold for a push on the goalie to be considered for goalie interference.
        /// </summary>
        public float CollisionForceThreshold { get; } = 0.9675f;

        /// <summary>
        /// Int, number of milliseconds between each player push to be considered when finding blame for a goalie push.
        /// </summary>
        public int CollisionTimeThreshold { get; } = 400;

        /// <summary>
        /// Float, radius of a goalie. Make higher to augment the crease size for goalie interference calls.
        /// </summary>
        public float GoalieRadius { get; } = 0.885f;

        /// <summary>
        /// Method that updates this config with the new default values, if the old default values were used.
        /// </summary>
        /// <param name="oldConfig">ISubConfig, config with old values.</param>
        /// <exception cref="System.NotImplementedException">The old configs UpdateDefaultValues are not to be used.</exception>
        public void UpdateDefaultValues(ISubConfig oldConfig) {
            throw new System.NotImplementedException();
        }
    }

    /// <summary>
    /// Class containing the old config for goalie interferences.
    /// </summary>
    public class OldFaceoffConfig : ISubConfig {
        /// <summary>
        /// Bool, true if the custom faceoff (any faceoff not in center) should be used.
        /// </summary>
        public bool UseCustomFaceoff { get; } = true;

        /// <summary>
        /// Bool, true if the height of the puck drop on faceoffs shouldn't be modified.
        /// </summary>
        public bool UseDefaultPuckDropHeight { get; } = false;

        /// <summary>
        /// Float, height of the puck drop on faceoffs.
        /// </summary>
        public float PuckDropHeight { get; } = 1.1f;

        /// <summary>
        /// Bool, true if the faceoff violations module is enabled.
        /// </summary>
        public bool EnableViolations { get; } = true;

        /// <summary>
        /// Float, maximum height for the puck to be touched on faceoff.
        /// </summary>
        public float PuckIceContactHeight { get; } = 0.205f;

        /// <summary>
        /// Int, maximum of faceoff violations before getting penalized.
        /// </summary>
        public int MaxViolationsBeforePenalty { get; } = 2;

        /// <summary>
        /// Float, distance to teleport the penalized player.
        /// </summary>
        public float PenaltyFreezeDistance { get; } = 5f;

        /// <summary>
        /// Float, how long to freeze the penalized player.
        /// </summary>
        public float PenaltyFreezeDuration { get; } = 5f;

        /// <summary>
        /// Bool, true if skaters has to be freezed before puck drops.
        /// </summary>
        public bool FreezeSkatersBeforeDrop { get; } = true;

        /// <summary>
        /// Bool, true if goalies has to be freezed before puck drops.
        /// </summary>
        public bool FreezeGoaliesBeforeDrop { get; } = false;

        /// <summary>
        /// Float, number of seconds to freeze players before faceoff ends.
        /// </summary>
        public float FreezeBeforeDropTime { get; } = 2f;

        // Center position settings
        public float CenterMaxForward { get; } = 0;      // Centers can't move forward at all
        public float CenterMaxBackward { get; } = 1.8f;    // Backward wall
        public float CenterMaxLeft { get; } = 1f;        // Limited side movement
        public float CenterMaxRight { get; } = 1f;

        // Winger settings
        public float WingerMaxForward { get; } = 0.6f;     // Wingers can move forward a bit
        public float WingerMaxBackward { get; } = 1.8f;    // Backward wall
        public float WingerMaxToward { get; } = 0;       // Limited movement toward center (inward wall)
        public float WingerMaxAway { get; } = 2.3f;      // More movement away from center (outward wall toward boards)

        // Defense settings
        public float DefenseMaxForward { get; } = 0;     // Defense can't move forward at all
        public float DefenseMaxBackward { get; } = 0;    // Backward wall
        public float DefenseMaxToward { get; } = 2.4f;   // Movement toward center
        public float DefenseMaxAway { get; } = 2.4f;     // Movement away from center (toward boards)

        // Goalie settings
        public float GoalieMaxForward { get; } = 2f;
        public float GoalieMaxBackward { get; } = 2.1f;
        public float GoalieMaxLeft { get; } = 2.2f;
        public float GoalieMaxRight { get; } = 2.2f;

        public bool ResetPlayersOnFaceoff { get; } = true;

        /// <summary>
        /// Method that updates this config with the new default values, if the old default values were used.
        /// </summary>
        /// <param name="oldConfig">ISubConfig, config with old values.</param>
        /// <exception cref="System.NotImplementedException">The old configs UpdateDefaultValues are not to be used.</exception>
        public void UpdateDefaultValues(ISubConfig oldConfig) {
            throw new System.NotImplementedException();
        }
    }
}
