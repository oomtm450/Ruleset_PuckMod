using Codebase;
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace oomtm450PuckMod_Ruleset {
    internal enum SlashContext {
        Neutral,
        VictimHasPuck,
        VictimHasPuckFromBehind,
        VictimFromBehind,
    }

    internal struct SlashResult {
        internal bool IsSlash;
        internal bool IsAxe;
        internal SlashContext Context;
        internal Player Attacker;
        internal Player Victim;
        internal string Reason;
    }

    internal static class StickOnStickDetector {
        #region Tunables (TODO : move to PenaltyConfig once values are settled)
        private const float MIN_ATTACKER_SWING_SPEED = 29f;   // Peak tip speed of the attacker's stick.
        private const float MAX_VICTIM_SWING_SPEED = 11.5f;     // Above this on a blade hit = mutual stick battle.
        private const float AGGRESSOR_RATIO = 1.9f;              // Attacker must be at least this many times faster than the victim stick.
        private const float MIN_APPROACH_DOT = 0.55f;          // How head-on the strike is (abs of dot between relative velocity and contact normal).
        private const float SWING_WINDOW = 0.15f;              // Seconds of history used for peak speed / height.

        private const float AXE_MIN_DROP = 1f;               // Vertical drop (in ice-relative units) between peak height and contact.
        private const float AXE_MIN_DOWN_RATIO = 0.6f;         // -v.y / |v| at the fastest sample.

        private const float BEHIND_DOT = -0.3f;                // dot(victimFacing, toAttacker) below this = attacker is behind.
        private const float FACING_MIN_SPEED = 1f;             // Under this speed, use transform.forward as facing.

        private const int PUCK_PLAY_EXEMPTION_MS = 150;        // Attacker touched the puck this recently = stick check, not slash.
        private const int VICTIM_PUCK_RECENT_MS = 250;         // Victim touched the puck this recently = treated as having the puck.

        private const float SCRUM_RADIUS = 2f;
        private const int SCRUM_PLAYER_COUNT = 2;              // Other players (besides attacker/victim) near the contact.
        private const float SCRUM_SPEED_MULTIPLIER = 1.5f;     // In a scrum, swing must be this much harder than the minimum.

        private const float LIFT_MIN_UP_RATIO = 0.08f;
        private const float LIFT_MAX_DOWN_RATIO = -0.08f;
        private const float LIFT_MIN_UNDER_NORMAL = 0.35f;     // Contact normal pointing this much downward toward the attacker = attacker's stick is under the victim's stick.
        private const float LIFT_WEAK_UP_RATIO = 0.02f;        // Both the swing at contact AND the peak swing going up at least this much = lift, even if neither passes its own threshold.
        private const float FLAT_SWING_MAX_DOWN = 0.15f;       // Swing with less downward motion than this = flat swing, not a chop.
        private const float NEUTRAL_FLAT_SPEED_MULTIPLIER = 1.25f; // Neutral context (no puck, not from behind) : a flat swing must be this much faster to be a slash.
        private const float LIFT_MIN_VICTIM_RISE = 0.15f;      // Victim's stick rising this much after the contact (before confirmation) = it got lifted, not slashed.

        private const int PAIR_COOLDOWN_MS = 500;
        private const float SAMPLE_HISTORY = 0.3f;

        private const float CONTACT_GAP = 0.15f;   // Contacts closer than this belong to the same session.
        private const float STUCK_AFTER = 0.2f;    // A session older than this = hooked/stuck, not a swing.
        private const float STUCK_RELEASE_WINDOW = 0.5f; // After a stuck session, the release/fling is not a swing.

        private const float PENDING_MAX_WAIT = 0.5f;     // A pending slash is confirmed after this long at the latest.

        private const int PUCK_CONTESTED_MS = 400;

        private const float SLASH_MIN_IMPULSE = 5.3f;
        #endregion

        private struct Sample {
            internal Vector3 TipPos;
            internal Vector3 RelPos;
            internal float Time;
        }

        private struct ContactSession {
            internal float Start;
            internal float Last;
        }

        private static readonly LockDictionary<string, ContactSession> _contacts = new LockDictionary<string, ContactSession>();
        private static readonly LockDictionary<Stick, LockList<Sample>> _samples = new LockDictionary<Stick, LockList<Sample>>();
        private static readonly LockDictionary<string, DateTime> _pairCooldown = new LockDictionary<string, DateTime>();

        private static readonly LockDictionary<string, float> _recentlyStuck = new LockDictionary<string, float>();

        private struct PendingSlash {
            internal SlashResult Result;
            internal string ContactKey;
            internal string PairKey;
            internal float Time;
            internal Stick VictimStick;
            internal float VictimStartY;
            internal float VictimMaxY;
        }

        // Slashes waiting for confirmation : the call is only made once we know the sticks did not stay stuck together.
        private static readonly LockList<PendingSlash> _pending = new LockList<PendingSlash>();

        #region Tracking
        /// <summary>
        /// Call every frame on the server (from PhysicsManager_Update_Patch)
        /// </summary>
        internal static void RecordAll() {
            foreach (Player player in Codebase.PlayerFunc.GetSpawnedPlayers()) {
                if (!Codebase.PlayerFunc.IsPlayerPlaying(player) || !player.Stick || !player.PlayerBody)
                    continue;

                Record(player.Stick, GetTipPosition(player.Stick), player.PlayerBody);
            }

            foreach (Stick dead in _samples.Keys.Where(x => !x).ToList())
                _samples.Remove(dead);
        }

        /// <summary>
        /// Call on faceoff / goal / intermission, along with the other Reset functions.
        /// </summary>
        internal static void Reset() {
            _samples.Clear();
            _pairCooldown.Clear();
            _contacts.Clear();
            _recentlyStuck.Clear();
            _pending.Clear();
        }

        /// <summary>
        /// Call every frame on the server, after RecordAll. Returns the slashes that are now confirmed.
        /// A slash is detected on the first contact, but if the sticks (or the stick and the victim's body)
        /// stay in contact after it, the stick was stuck and it is not a slash.
        /// </summary>
        internal static List<SlashResult> ResolvePending() {
            List<SlashResult> confirmed = new List<SlashResult>();
            if (_pending.Count == 0)
                return confirmed;

            float now = Time.time;
            LockList<PendingSlash> pendings = new LockList<PendingSlash>(_pending);
            _pending.Clear();

            for (int i = 0; i < pendings.Count; i++) {
                PendingSlash p = pendings[i];

                bool stuck = (_recentlyStuck.TryGetValue(p.ContactKey, out float stuckT) && stuckT >= p.Time)
                    || StickOnBodyDetector.IsStickHeldOnBody(p.PairKey, STUCK_AFTER, p.Time);

                if (stuck) {
                    Logging.LogDebug($"SLASH cancelled {p.PairKey} : stick got stuck after the contact", Ruleset.ServerConfig);
                    continue;
                }

                // Stick lift : the victim's stick went up after the contact.
                if (p.VictimStick && p.VictimStick.Rigidbody)
                    p.VictimMaxY = Mathf.Max(p.VictimMaxY, p.VictimStick.Rigidbody.worldCenterOfMass.y);
                float victimRise = p.VictimMaxY - p.VictimStartY;
                if (victimRise > LIFT_MIN_VICTIM_RISE) {
                    Logging.LogDebug($"SLASH cancelled {p.PairKey} : stick lift (victim stick rose {victimRise:F2} > {LIFT_MIN_VICTIM_RISE:F2})", Ruleset.ServerConfig);
                    continue;
                }

                bool contactEnded = !_contacts.TryGetValue(p.ContactKey, out ContactSession session) || now - session.Last > CONTACT_GAP;
                if (!contactEnded && now - p.Time < PENDING_MAX_WAIT) {
                    _pending.Add(p); // Still touching, keep waiting.
                    continue;
                }

                if (!p.Result.Attacker || !p.Result.Victim)
                    continue;

                Logging.LogDebug($"SLASH confirmed {p.PairKey} Reason:{p.Result.Reason} victimRise={victimRise:F2}", Ruleset.ServerConfig);
                confirmed.Add(p.Result);
            }

            return confirmed;
        }

        // TODO : Replace with the real blade tip point if you have it. The Rigidbody position is only a placeholder.
        private static Vector3 GetTipPosition(Stick stick) {
            return stick.Rigidbody.position;
        }

        private static void Record(Stick stick, Vector3 tipPos, PlayerBody body) {
            if (!_samples.TryGetValue(stick, out LockList<Sample> list)) {
                list = new LockList<Sample>();
                _samples[stick] = list;
            }

            float now = Time.time;
            list.Add(new Sample {
                TipPos = tipPos,
                RelPos = body.transform.InverseTransformPoint(tipPos),
                Time = now,
            });
            list.RemoveAll(s => now - s.Time > SAMPLE_HISTORY);
        }

        private static (float PeakSpeed, float PeakY, float DownRatio, float RecentUpRatio) Analyze(Stick stick, float window) {
            if (!stick || !_samples.TryGetValue(stick, out LockList<Sample> list) || list.Count < 2)
                return (0f, float.MinValue, 0f, 0f);

            list = new LockList<Sample>(list);

            float now = Time.time;
            float peakSpeed = 0f, peakY = float.MinValue, downRatio = 0f;
            Vector3 recentDelta = Vector3.zero;
            float recentTime = 0f;

            for (int i = 1; i < list.Count; i++) {
                if (now - list[i].Time > window)
                    continue;

                float dt = Mathf.Max(list[i].Time - list[i - 1].Time, 0.0001f);
                Vector3 v = (list[i].RelPos - list[i - 1].RelPos) / dt;
                float speed = v.magnitude;

                if (speed > peakSpeed) {
                    peakSpeed = speed;
                    downRatio = speed > 0f ? -v.y / speed : 0f;
                }

                peakY = Mathf.Max(peakY, list[i].TipPos.y);

                // Last ~60 ms of motion, i.e. what the stick was doing at contact.
                if (now - list[i].Time <= 0.06f) {
                    recentDelta += list[i].RelPos - list[i - 1].RelPos;
                    recentTime += dt;
                }
            }

            float recentUp = 0f;
            if (recentTime > 0f && recentDelta.sqrMagnitude > 0.0001f)
                recentUp = recentDelta.normalized.y; // +1 = straight up, -1 = straight down

            return (peakSpeed, peakY, downRatio, recentUp);
        }
        #endregion

        #region Decision
        internal static float GetPeakSwingSpeed(Stick stick) => Analyze(stick, SWING_WINDOW).PeakSpeed;

        /// <summary>
        /// Call from the stick's OnCollisionEnter patch, once the blade/shaft detection is done.
        /// Safe to call from both sticks of the same collision (pair cooldown prevents double calls).
        /// </summary>
        /// <param name="selfStick">Stick, the stick that received OnCollisionEnter.</param>
        /// <param name="c">Collision, the collision.</param>
        internal static SlashResult Evaluate(Stick selfStick, Collision c) {
            SlashResult result = new SlashResult {
                IsSlash = false,
                Context = SlashContext.Neutral,
            };

            try {
                if (!selfStick || !selfStick.Player || c.contactCount == 0)
                    return Fail(result, "Invalid stick/contact");

                // Who is hit ? Another stick, or an opposing player's body.
                Stick otherStick = c.GetContact(0).otherCollider.GetComponentInParent<Stick>();
                //PlayerBody otherBody = otherStick ? null : SystemFunc.GetPlayerBody(c.gameObject);

                Stick attackerStick;
                Stick victimStick;
                Player victimPlayer;

                (float PeakSpeed, float PeakY, float DownRatio, float RecentUpRatio) attackerAnalyze, victimAnalyze;

                if (otherStick && otherStick.Player) {
                    // Aggressor = the stick with the highest recent swing speed.
                    var self = Analyze(selfStick, SWING_WINDOW);
                    var other = Analyze(otherStick, SWING_WINDOW);

                    if (self.PeakSpeed >= other.PeakSpeed) {
                        attackerStick = selfStick;
                        attackerAnalyze = self;

                        victimStick = otherStick;
                        victimAnalyze = other;
                    }
                    else {
                        attackerStick = otherStick;
                        attackerAnalyze = other;

                        victimStick = selfStick;
                        victimAnalyze = self;
                    }
                    victimPlayer = victimStick.Player;
                }
                /*else if (otherBody && otherBody.Player) {
                    attackerStick = selfStick;
                    victimStick = null;
                    victimPlayer = otherBody.Player;
                }*/
                else
                    return Fail(result, "Target is not a stick");

                if (!victimStick)
                    return Fail(result, "No victim stick");

                Player attacker = attackerStick.Player;
                result.Attacker = attacker;
                result.Victim = victimPlayer;

                if (!Codebase.PlayerFunc.IsPlayerPlaying(attacker) || !Codebase.PlayerFunc.IsPlayerPlaying(victimPlayer))
                    return Fail(result, "Player not playing");

                if (attacker.Team == victimPlayer.Team)
                    return Fail(result, $"Same team ({attacker.Username} {victimPlayer.Username})");

                if (Ruleset.ServerConfig.Penalty.SlashingFaceoffProtectionMilliseconds > Ruleset.GetMillisecondsSinceLastFaceoff() - ((Ruleset.FaceoffDuration + 1) * 1000))
                    return Fail(result, $"Faceoff was not {Ruleset.ServerConfig.Penalty.SlashingFaceoffProtectionMilliseconds} milliseconds ago or more");

                if (Codebase.PlayerFunc.IsGoalie(attacker))
                    return Fail(result, "Goalie attacker");

                if (Codebase.PlayerFunc.IsGoalie(victimPlayer))
                    return Fail(result, "Goalie victim");

                if (!victimPlayer.PlayerBody.IsUpright)
                    return Fail(result, "Victim is on the ground");

                string attackerId = attacker.SteamId;
                string victimId = victimPlayer.SteamId;

                string contactKey = GetContactKey(attackerId, victimId);
                RegisterContact(selfStick, c);

                if (_recentlyStuck.TryGetValue(contactKey, out float stuckT) && Time.time - stuckT < STUCK_RELEASE_WINDOW)
                    return Fail(result, $"Stuck contact / release ({Time.time - stuckT:F2}s ago)");

                // Cooldown, so one swing is one call.
                string pairKey = attackerId + ">" + victimId;

                // Attacker's stick was stuck on the victim's body : the release/fling is not a swing.
                if (StickOnBodyDetector.IsStickHeldOnBody(pairKey, STUCK_AFTER, Time.time - STUCK_RELEASE_WINDOW))
                    return Fail(result, "Stuck on body / release");
                DateTime now = DateTime.UtcNow;
                if (_pairCooldown.TryGetValue(pairKey, out DateTime lastCall) && (now - lastCall).TotalMilliseconds < PAIR_COOLDOWN_MS)
                    return Fail(result, "Pair cooldown");

                // Swing data.
                float victimSpeed = victimAnalyze.PeakSpeed;

                Vector3 contactPoint = c.GetContact(0).point;
                float contactY = contactPoint.y - Ruleset.ArenaOffsetY;
                float peakY = attackerAnalyze.PeakY - Ruleset.ArenaOffsetY;
                float drop = peakY - contactY;

                // Axe : high tip, big vertical drop, mostly downward swing, on the shaft (or on a player).
                float downAtContact = -attackerAnalyze.RecentUpRatio;   // +1 = straight down at contact
                float downScore = Mathf.Max(attackerAnalyze.DownRatio, downAtContact);
                bool isAxe = drop > AXE_MIN_DROP && downScore > AXE_MIN_DOWN_RATIO;
                result.IsAxe = isAxe;

                // Context : puck and position of the attacker relative to the victim.
                string carrierId = Ruleset.GetPuckCarrierSteamId(false);
                bool victimHasPuck = carrierId == victimId || Ruleset.PlayerTouchedPuckRecently(victimId, VICTIM_PUCK_RECENT_MS);

                bool fromBehind = false;
                float behind = 0f;
                PlayerBody victimBody = victimPlayer.PlayerBody;
                PlayerBody attackerBody = attacker.PlayerBody;
                if (victimBody && attackerBody) {
                    Vector3 toAttacker = attackerBody.transform.position - victimBody.transform.position;
                    toAttacker.y = 0f; toAttacker.Normalize();

                    Vector3 fwd = victimBody.Rigidbody.rotation * Vector3.forward;
                    fwd.y = 0f; fwd.Normalize();
                    float behindFwd = Vector3.Dot(fwd, toAttacker);

                    Vector3 vel = victimBody.Rigidbody.linearVelocity; vel.y = 0f;
                    float bodySpeed = vel.magnitude;
                    float behindVel = bodySpeed >= FACING_MIN_SPEED ? Vector3.Dot(vel.normalized, toAttacker) : behindFwd;

                    behind = Mathf.Max(behindFwd, behindVel);   // behind only if BOTH say so
                    fromBehind = behind < BEHIND_DOT;
                }

                bool contested = Ruleset.PlayerTouchedPuckRecently(attackerId, PUCK_CONTESTED_MS)
                  && Ruleset.PlayerTouchedPuckRecently(victimId, PUCK_CONTESTED_MS);

                SlashContext ctx = (victimHasPuck && !contested)
                    ? (fromBehind ? SlashContext.VictimHasPuckFromBehind : SlashContext.VictimHasPuck)
                    : (fromBehind ? SlashContext.VictimFromBehind : SlashContext.Neutral);

                result.Context = ctx;
                float m = GetThresholdMultiplier(ctx);

                float impulse = ImpactUtil.GetImpact(c);
                float approach = Mathf.Abs(Vector3.Dot(c.relativeVelocity.normalized, c.GetContact(0).normal));

                // Contact normal points from the other collider toward selfStick. under : +1 = attacker's stick is directly under the victim's stick.
                float normalY = c.GetContact(0).normal.y;
                float under = attackerStick == selfStick ? -normalY : normalY;

                float minImpulse = Mathf.Max(Ruleset.ServerConfig.Penalty.SlashingForceThreshold * m, SLASH_MIN_IMPULSE);
                if (impulse < minImpulse)
                    return Fail(result, $"Impact too light (impulse:{impulse} < minImpulse:{minImpulse})");

                // Tuning log for near-misses and hits.
                if (attackerAnalyze.PeakSpeed >= MIN_ATTACKER_SWING_SPEED * m * 0.5f) {
                    Logging.LogDebug($"SLASH candidate {pairKey} ctx={ctx} axe={isAxe} up={attackerAnalyze.RecentUpRatio:F2} atkSpeed={attackerAnalyze.PeakSpeed:F2} vicSpeed={victimSpeed:F2} impulse={impulse:F2} approach={approach:F2} drop={drop:F2} down={attackerAnalyze.DownRatio:F2} behind={behind:F2} under={under:F2}", Ruleset.ServerConfig);
                }

                // 1. Clear aggressor with enough swing speed.
                if (attackerAnalyze.PeakSpeed < MIN_ATTACKER_SWING_SPEED * m)
                    return Fail(result, $"Swing too slow (attackerAnalyze.PeakSpeed:{attackerAnalyze.PeakSpeed} < MIN_ATTACKER_SWING_SPEED:{MIN_ATTACKER_SWING_SPEED} * m:{m} ({MIN_ATTACKER_SWING_SPEED * m}))");

                // 2. Attacker playing the puck.
                if (Ruleset.PlayerTouchedPuckRecently(attackerId, PUCK_PLAY_EXEMPTION_MS))
                    return Fail(result, "Attacker playing the puck");

                if (!isAxe) {
                    // 3.1. Impact.
                    if (impulse < Ruleset.ServerConfig.Penalty.SlashingForceThreshold * m)
                        return Fail(result, $"Impact too light (impulse:{impulse} < MIN_IMPULSE:{Ruleset.ServerConfig.Penalty.SlashingForceThreshold} * m:{m} ({Ruleset.ServerConfig.Penalty.SlashingForceThreshold * m}))");

                    if (attackerAnalyze.PeakSpeed < victimSpeed * AGGRESSOR_RATIO)
                        return Fail(result, $"No clear aggressor (attackerAnalyze.PeakSpeed:{attackerAnalyze.PeakSpeed} < victimSpeed:{victimSpeed} * AGGRESSOR_RATIO:{AGGRESSOR_RATIO} ({victimSpeed * AGGRESSOR_RATIO}))");

                    // 4. Mutual blade battle.
                    if ((ctx != SlashContext.VictimHasPuckFromBehind && ctx != SlashContext.VictimFromBehind) && victimSpeed > MAX_VICTIM_SWING_SPEED)
                        return Fail(result, $"Mutual blade battle (victimSpeed:{victimSpeed} > MAX_VICTIM_SWING_SPEED:{MAX_VICTIM_SWING_SPEED})");

                    // 5. Angle.
                    if (approach < MIN_APPROACH_DOT)
                        return Fail(result, $"Glancing hit (approach:{approach} < MIN_APPROACH_DOT:{MIN_APPROACH_DOT})");

                    // 6. Stick lift: attacker's blade comes up under the victim's stick.
                    if (attackerAnalyze.RecentUpRatio > LIFT_MIN_UP_RATIO || attackerAnalyze.DownRatio < LIFT_MAX_DOWN_RATIO || under > LIFT_MIN_UNDER_NORMAL)
                        return Fail(result, $"Stick lift (attackerAnalyze.RecentUpRatio:{attackerAnalyze.RecentUpRatio} > LIFT_MIN_UP_RATIO:{LIFT_MIN_UP_RATIO} || attackerAnalyze.DownRatio:{attackerAnalyze.DownRatio} < LIFT_MAX_DOWN_RATIO:{LIFT_MAX_DOWN_RATIO} || under:{under} > LIFT_MIN_UNDER_NORMAL:{LIFT_MIN_UNDER_NORMAL})");

                    // 6.1. Weaker lift : the swing is going up both at contact and at its fastest point (a slash is flat or downward).
                    if (attackerAnalyze.RecentUpRatio > LIFT_WEAK_UP_RATIO && attackerAnalyze.DownRatio < -LIFT_WEAK_UP_RATIO && under >= 0f)
                        return Fail(result, $"Stick lift, upward swing (attackerAnalyze.RecentUpRatio:{attackerAnalyze.RecentUpRatio} > {LIFT_WEAK_UP_RATIO} && attackerAnalyze.DownRatio:{attackerAnalyze.DownRatio} < {-LIFT_WEAK_UP_RATIO})");

                    // 6.2. Neutral stick check : no puck, not from behind, flat swing = stick-on-stick play unless it is really hard.
                    if (ctx == SlashContext.Neutral && downScore < FLAT_SWING_MAX_DOWN && attackerAnalyze.PeakSpeed < MIN_ATTACKER_SWING_SPEED * m * NEUTRAL_FLAT_SPEED_MULTIPLIER)
                        return Fail(result, $"Neutral flat stick check (downScore:{downScore} < {FLAT_SWING_MAX_DOWN} && attackerAnalyze.PeakSpeed:{attackerAnalyze.PeakSpeed} < {MIN_ATTACKER_SWING_SPEED * m * NEUTRAL_FLAT_SPEED_MULTIPLIER})");

                    // 7. Scrum.
                    if (ctx != SlashContext.VictimHasPuckFromBehind &&
                        CountPlayersNear(contactPoint, SCRUM_RADIUS, attackerId, victimId) >= SCRUM_PLAYER_COUNT &&
                        attackerAnalyze.PeakSpeed < MIN_ATTACKER_SWING_SPEED * SCRUM_SPEED_MULTIPLIER)
                        return Fail(result, "Scrum");
                }
                else {
                    // 3.2. Impact.
                    if (impulse < Ruleset.ServerConfig.Penalty.SlashingAxeForceThreshold * m)
                        return Fail(result, $"Impact too light (impulse:{impulse} < MIN_IMPULSE:{Ruleset.ServerConfig.Penalty.SlashingAxeForceThreshold} * m:{m} ({Ruleset.ServerConfig.Penalty.SlashingAxeForceThreshold * m}))");
                }

                _pairCooldown[pairKey] = now;
                result.IsSlash = true;
                result.Reason = isAxe ? "Axe" : (ctx == SlashContext.VictimHasPuck ? "Slash on puck carrier" : (ctx == SlashContext.VictimHasPuckFromBehind ? "Slash from behind on puck carrier" : (ctx == SlashContext.VictimFromBehind ? "Slash from behind" : "Slash")));

                // Not called right away : ResolvePending confirms it once the sticks have separated without getting stuck.
                float victimStartY = victimStick.Rigidbody ? victimStick.Rigidbody.worldCenterOfMass.y : 0f;
                _pending.Add(new PendingSlash {
                    Result = result,
                    ContactKey = contactKey,
                    PairKey = pairKey,
                    Time = Time.time,
                    VictimStick = victimStick,
                    VictimStartY = victimStartY,
                    VictimMaxY = victimStartY,
                });
                return result;
            }
            catch (Exception ex) {
                Logging.LogError($"Error in {nameof(StickOnStickDetector)}.{nameof(Evaluate)}.\n{ex}", Ruleset.ServerConfig);
                return Fail(result, "Exception");
            }
        }

        private static float GetThresholdMultiplier(SlashContext ctx) {
            switch (ctx) {
                case SlashContext.VictimHasPuckFromBehind:
                    return 0.6f;
                case SlashContext.VictimHasPuck:
                    return 0.8f;
                case SlashContext.VictimFromBehind:
                    return 1.0f;
                default:
                    return 1.15f;
            }
        }

        private static int CountPlayersNear(Vector3 point, float radius, string excludeSteamId1, string excludeSteamId2) {
            int count = 0;
            foreach (Player p in Codebase.PlayerFunc.GetSpawnedPlayers()) {
                if (!Codebase.PlayerFunc.IsPlayerPlaying(p))
                    continue;

                string id = p.SteamId;
                if (id == excludeSteamId1 || id == excludeSteamId2)
                    continue;

                if (SystemFunc.GetDistance(point.x, point.z, p.PlayerBody.transform.position.x, p.PlayerBody.transform.position.z) <= radius)
                    count++;
            }
            return count;
        }

        private static SlashResult Fail(SlashResult result, string reason) {
            result.IsSlash = false;
            result.Reason = reason;
            return result;
        }

        /// <summary>
        /// Call on Enter AND Stay for any stick-vs-stick contact (blade/blade included).
        /// </summary>
        internal static void RegisterContact(Stick selfStick, Collision c) {
            try {
                if (!selfStick || !selfStick.Player || c.contactCount == 0)
                    return;

                Stick other = c.GetContact(0).otherCollider.GetComponentInParent<Stick>();
                if (!other || !other.Player)
                    return;

                string key = GetContactKey(selfStick.Player.SteamId, other.Player.SteamId);
                float t = Time.time;

                if (!_contacts.TryGetValue(key, out ContactSession s) || t - s.Last > CONTACT_GAP)
                    s = new ContactSession { Start = t, Last = t };
                else
                    s.Last = t;
                _contacts[key] = s;

                if (s.Last - s.Start > STUCK_AFTER)
                    _recentlyStuck[key] = t;
            }
            catch (Exception ex) {
                Logging.LogError($"Error in {nameof(StickOnStickDetector)}.{nameof(RegisterContact)}.\n{ex}", Ruleset.ServerConfig);
            }
        }

        private static string GetContactKey(string idA, string idB) => string.CompareOrdinal(idA, idB) < 0 ? idA + "|" + idB : idB + "|" + idA;
        #endregion
    }
}
