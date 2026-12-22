using System;
using System.Numerics;

namespace AllTheCircles.Sim
{
    /// <summary>
    /// Which weapons, defences and fight tactics a bot may use. The narrow styles exist for the balance harness; Classic is
    /// the bot from before turning-fight tactics (pure lead pursuit, flat turns), kept as the yardstick for them.
    /// </summary>
    public sealed class BotStyle
    {
        public string Name;
        public bool Missiles, Guns, Defend, Burner, Tactics;
        /// <summary>With tactics: when to pull to the limit and when to manage the energy (issue #125).</summary>
        public PullRule Pull = PullRule.Limit;
        /// <summary>
        /// Which circle to fight on after a pass (harness probe, rate vs radius): 0 the bot as it was, +1 two-circle (turn
        /// the same way round as the other jet), -1 one-circle (the opposite way round, nose to nose on one circle).
        /// </summary>
        public int Circle;
        /// <summary>Harness probe: a rate fighter's plan. Never sells its speed below the corner: unloads and runs to get it back.</summary>
        public bool RateFight;
        /// <summary>Harness probe: with <see cref="Circle"/>, pick the way round once at each pass and hold it only until the nose is back inside 90 deg.</summary>
        public bool CircleOnce;
        /// <summary>Harness probe: a slow jet pointing at us from outside gun range is left on the beam while we climb; we go in once its nose is off.</summary>
        public bool PunishSlow;
        /// <summary>Harness probe: this bot's own release angle for CircleOnce (deg; 0: SimConfig.BotCircleRelease).</summary>
        public float CircleRelease;
        /// <summary>Harness probe: always fly the slashing plan (one pass, run, come back), whatever the matchup says.</summary>
        public bool Slash;
        /// <summary>Harness probe: run out on dry power, not the burner (a quarter of the heat for a seeker behind).</summary>
        public bool DryRun;
        /// <summary>
        /// Seconds of turning fight without a shot before this bot leaves a stalemate, in place of the one it draws
        /// (<see cref="SimConfig.BotPatience"/> ±30%): exact, no spread. Infinity: it never leaves one. Null: the drawn one
        /// (issue #155; the harness sets it to measure a stalemate and what leaving it costs).
        /// </summary>
        public float? Patience;

        public static readonly BotStyle Full = new BotStyle { Name = "Full", Missiles = true, Guns = true, Defend = true, Burner = true, Tactics = true };
        public static readonly BotStyle MissileOnly = new BotStyle { Name = "Missile", Missiles = true, Defend = true, Burner = true, Tactics = true };
        public static readonly BotStyle GunsOnly = new BotStyle { Name = "Guns", Guns = true, Defend = true, Burner = true, Tactics = true };
        public static readonly BotStyle NoDefence = new BotStyle { Name = "No defence", Missiles = true, Guns = true, Burner = true, Tactics = true };
        public static readonly BotStyle Classic = new BotStyle { Name = "Classic", Missiles = true, Guns = true, Defend = true, Burner = true };
    }

    /// <summary>
    /// How a tactics bot spends its energy in a turning fight (issue #125). Over-pulling bleeds speed (#116): full stick
    /// gains angles for the first seconds of a turn and then falls behind a jet that holds its best sustained speed.
    /// </summary>
    public enum PullRule
    {
        /// <summary>Always pull to the alpha limit (sell out every turn): every bot's rule, since it won every situation measured (#125).</summary>
        Limit,
        /// <summary>Never sell out: once down to the best sustained speed, pull no deeper than the buffet onset and hold it.</summary>
        Manage,
        /// <summary>Real BFM: sell out when a shot can be reached before the speed is gone (or to spoil theirs), else manage.</summary>
        Situational,
    }

    /// <summary>
    /// Fighter AI on the real flight model. It flies with the same stick and throttle as a player. Priority each tick:
    ///   1. Survive: the ground, the arena edge, missiles (cut the burner, put the missile on the wing, flares, break late).
    ///   2. Fight a known enemy that's close: heat-seekers when the seeker has a tone and the shot is in range, lead for guns.
    ///   3. Otherwise keep formation on its leader, fly the plan, or advance on the last map contact.
    /// </summary>
    public sealed class BotBrain : IPilot
    {
        public BotStyle Style = BotStyle.Full;
        /// <summary>
        /// Harness only (the balance benchmark's set first turn): +1 pulls round to the right, -1 to the left, level, whatever
        /// the fight wants; 0, always in the game, the bot decides. A missile, a collision course and the ground still come first.
        /// </summary>
        public int SetTurn;
        /// <summary>The team plan and this jet's part in it. Null: the old freelance approach, each bot by its own route.</summary>
        public TeamPlan Plan;
        public Role Role;

        private readonly SimRandom _rng;
        private int _reactingTo = -1;
        private float _reaction;
        private float _breakSide = 1f;
        private float _fireAt;
        // Pilot quality: how hard they pull, how steady they aim, how quickly they see a missile.
        private readonly float _skill;
        private float _aimYaw, _aimPitch, _nextWobble;
        private readonly float _tacticAlt, _tacticOffset;
        // Breaking a stalemate: a turning fight that gives no shot for a while is left, at full power, to come back with room.
        private readonly float _patience;
        private float _lastChance = -1f, _extendUntil;
        // Where the fight's aim point was a tick ago, to see how fast it is moving (BotStyle.Tactics).
        private Vector3 _lastAim;
        private float _lastAimTime = -1f;
        // Spoiling a head-on gun pass (BotStyle.Tactics): which way, out of the line of fire, and until when.
        private Vector3 _jinkSide;
        private float _jinkUntil;
        // Slashing (Matchup.Slash): has this pass come inside the slash range since the last run out?
        private bool _slashIn, _slashRun;
        private bool _rebuild;
        // Flying to the jet's strength: the way round we are turning in this fight (0: no pass yet), when the last pass was,
        // when the way round of the first pass is settled, and a rate fighter's run out of a pass.
        private float _flow, _passAt = -1f, _settleAt, _wasClosing = 1f; private bool _through;
        private float _same, _trapFor, _trapUntil, _firstPass = -1f; private bool _over;
        public float Flow => _flow;
        private float _prevClosing = 1f, _circleSense; // CircleOnce: closing last tick, and the way round chosen at the last pass (0: none) // RateFight: unloaded, getting the speed back
        // The jet a slashing bot is fighting and when it last saw it: running, it keeps the tally a moment out of sight.
        private Aircraft _tally;
        private float _tallySeen = float.MinValue;
        /// <summary>Running out of a stalemated fight to come back with room (for the harness and debugging).</summary>
        public bool Extending { get; private set; }
        /// <summary>Until when the present run out goes on (sim time; at or before now: not running). Defending a missile
        /// on the way does not end it (for the harness).</summary>
        public float ExtendUntil => _extendUntil;
        /// <summary>The patience in use: the style's override, else the drawn one.</summary>
        public float Patience => Style.Patience ?? _patience;
        /// <summary>Jinking out of a head-on gun pass (for the harness and debugging).</summary>
        public bool Jinking { get; private set; }

        public BotBrain(int seed)
        {
            _rng = new SimRandom(seed);
            _skill = _rng.Value();
            float r = _rng.Value();
            _tacticAlt = r < 0.2f ? SimConfig.BotAdvanceLow : r < 0.7f ? SimConfig.BotAdvanceMid : SimConfig.BotAdvanceHigh;
            _tacticOffset = _rng.Range(-6000f, 6000f);
            _patience = _rng.Range(SimConfig.BotPatience * 0.7f, SimConfig.BotPatience * 1.3f);
        }

        public void Think(World w, Aircraft me, float dt, ref ControlInput input)
        {
            input = new ControlInput(); // start clean: held buttons must not stick
            Extending = Jinking = false;
            Vector3 desired;
            float speed = SimConfig.CruiseSpeed, maxG = SimMath.Lerp(7.5f, 9f, _skill);
            bool burner = false;
            var target = PickTarget(w, me) ?? Tally(w);

            bool planned = Role != null && me.LeaderId < 0;
            float commit = planned ? Role.CommitRange : SimConfig.MergeRange;
            // A silent role flies with its radar off, on eyes and the team's datalink, until it is near where the enemy should be.
            if (SimConfig.RadarWarning)
                me.RadarOn = !(planned && Role.Silent) || SimMath.Flat(EnemyGuess(w, me, target) - me.Position).Length() < SimConfig.SilentUntil;

            if (Style.Defend && me.Threat != null && Defend(w, me, ref input, out desired, ref speed)) maxG = 9f;
            else if (planned && Role.Bait && Drag(w, me, out desired, ref speed)) maxG = 6f;
            else if (target != null && Vector3.Distance(me.Position, target.Position) < commit && (!planned || !Role.CommitFromBehind || InTheirRear(me, target)))
                desired = Fight(w, me, target, ref input, ref speed, ref burner, ref maxG);
            else
            {
                _lastChance = -1f; _extendUntil = 0f;
                maxG = 4f;
                if (me.LeaderId >= 0) desired = Formation.Fly(w, me, out speed);
                else if (planned) desired = Approach(w, me, target, ref speed, ref burner);
                else desired = Advance(w, me, target);
                if (me.LeaderId >= 0) burner = true;
            }

            if (SetTurn != 0 && me.Threat == null)
            {
                desired = SimMath.Yaw(SimMath.SafeNormalize(SimMath.Flat(me.Velocity), me.Forward), SetTurn * MathF.PI * 0.5f);
                maxG = 9f;
            }
            if (AvoidCollision(w, me, ref desired)) maxG = 9f;
            desired = Autopilot.ApplySafety(w, me, desired, ref maxG);
            Autopilot.Steer(me, desired, ref input, maxG);
            // Limiter off (X_OVER): the tight jet's first one-circle turn, hard on the stick, while there is speed to spend.
            if (_over && !me.Body.InStall && input.Pitch > 0.7f && me.Speed > me.BestTurnSpeed * X.OverFloor) { input.OverPull = true; input.Pitch = 1f; X.OverTicks(); }
            _over = false;
            // At the SAM ring's edge, or outside it, run for home on the burner: a slow jet after a
            // fight is caught by a ring closing faster than it flies (#113).
            if (me.OutOfBoundsTime > 0f || Autopilot.RingPush(w, me) >= 1f)
                Autopilot.HoldSpeed(me, Math.Max(speed, SimConfig.CruiseSpeed * 1.5f), ref input, true);
            else
                Autopilot.HoldSpeed(me, speed, ref input, burner && Style.Burner);
        }

        // ---------------------------------------------------------------- survival

        /// <summary>
        /// Aim to miss: a jet on a collision course in the next <see cref="SimConfig.BotAvoidTime"/> (passing closer than
        /// <see cref="SimConfig.BotAvoidMiss"/> at the closest point) gets a full pull toward the side it would miss on,
        /// whatever else the bot wanted. Mid-airs kill both jets, so pressing a head-on gun pass to the last is a loss.
        /// </summary>
        private static bool AvoidCollision(World w, Aircraft me, ref Vector3 desired)
        {
            if (SimConfig.CollisionScale <= 0f) return false;
            float soonest = SimConfig.BotAvoidTime;
            Vector3 push = Vector3.Zero;
            foreach (var o in w.Aircraft)
            {
                if (o == me || !o.Alive) continue;
                Vector3 p = o.Position - me.Position, v = o.Velocity - me.Velocity;
                float vv = v.LengthSquared();
                if (vv < 1f || p.LengthSquared() > 1500f * 1500f) continue;
                float t = -Vector3.Dot(p, v) / vv; // seconds to the closest point
                if (t <= 0f || t >= soonest) continue;
                Vector3 miss = p + v * t; // where they'll be from us then
                if (miss.Length() > SimConfig.BotAvoidMiss) continue;
                soonest = t;
                // Pull so they pass on the side they already would (each jet pushes the other way, so they diverge); dead
                // on, break right, as both jets will: nose to nose, each turning to its own right takes them apart.
                Vector3 side = miss - Vector3.Dot(miss, me.Forward) * me.Forward;
                push = side.LengthSquared() > 9f ? -SimMath.SafeNormalize(side, me.Up)
                                                 : SimMath.SafeNormalize(Vector3.Cross(SimMath.Up, me.Forward), me.Right);
            }
            if (push == Vector3.Zero) return false;
            desired = SimMath.SafeNormalize(me.Forward + push * 2f, me.Forward);
            return true;
        }

        /// <summary>
        /// A heat seeker is beaten late: a burst of flares, and a hard break across its nose in the last moments makes it
        /// overshoot. Until then the bot keeps fighting: defending early (beaming for seconds) halved its own shots and handed the
        /// shooter a gun kill, and didn't make the missile miss more. If an enemy is close, the break turns toward it, not away.
        /// </summary>
        private bool Defend(World w, Aircraft me, ref ControlInput input, out Vector3 desired, ref float speed)
        {
            desired = me.Forward;
            var m = me.Threat;
            if (_reactingTo != m.Id)
            {
                _reactingTo = m.Id;
                _reaction = _rng.Range(0.2f, 0.8f);
                if (_rng.Chance(SimMath.Lerp(0.35f, 0.1f, _skill))) _reaction = _rng.Range(1.5f, 4f); // looking the other way
                Vector3 seen = SimMath.SafeNormalize(SimMath.Flat(m.Position - me.Position), me.Forward);
                _breakSide = Vector3.Dot(SimMath.Yaw(seen, MathF.PI * 0.5f), me.Forward) > 0f ? 1f : -1f; // the beam nearer the nose
                var near = PickTarget(w, me);
                if (near != null && Vector3.Distance(near.Position, me.Position) < 3000f)
                    _breakSide = Vector3.Dot(SimMath.Yaw(seen, MathF.PI * 0.5f), near.Position - me.Position) > 0f ? 1f : -1f; // the beam toward them
            }
            // The flare button: held through a short window late in the shot, as the warning shows it (no reaction delay, since
            // the HUD calls it), the way the old automatic dispenser did. The break still waits for the bot to look.
            var fl = WeaponDefs.Flare;
            input.Flares = me.ThreatTime < fl.AutoFirst && me.ThreatTime > fl.AutoLast && me.Flares > 0;
            float t = me.ThreatTime - _reaction;
            if (t > SimConfig.BotDefendTime) return false;

            speed = me.BestTurnSpeed * 0.9f; // and no burner: HoldSpeed is called without it
            Vector3 from = SimMath.SafeNormalize(SimMath.Flat(m.Position - me.Position), me.Forward);
            Vector3 beam = SimMath.Yaw(from, _breakSide * MathF.PI * 0.5f);
            Vector3 way = t < 1.3f ? SimMath.SafeNormalize(from * 0.7f + beam, beam) : beam; // at the end, break across its nose
            desired = SimMath.SafeNormalize(way + new Vector3(0, -0.12f, 0), me.Forward);
            if (Style.Guns) // a snap shot if the break swings the nose across someone
            {
                var tg = PickTarget(w, me);
                if (tg != null && Vector3.Distance(tg.Position, me.Position) < 1100f
                    && SimMath.Angle(me.Forward, Gunnery.Aim(me, tg, out _)) < 2f * SimMath.Deg2Rad) input.FireGun = true;
            }
            return true;
        }

        // ---------------------------------------------------------------- fighting

        private Aircraft PickTarget(World w, Aircraft me)
        {
            Aircraft best = null;
            float bestScore = float.MaxValue;
            foreach (var id in me.KnownContacts)
            {
                var t = w.Get(id);
                if (t == null || !t.Alive) continue;
                float score = Vector3.Distance(me.Position, t.Position);
                score *= 1f + 0.5f * SimMath.Angle(me.Forward, t.Position - me.Position) / MathF.PI;
                if (t.Speed < t.BestTurnSpeed * 0.8f) score *= 0.8f; // easy meat
                if (id == me.LockTargetId) score *= 0.75f;
                if (score < bestScore) { bestScore = score; best = t; }
            }
            return best;
        }

        private static int MissilesOn(World w, Aircraft me, Aircraft t)
        {
            int n = 0;
            foreach (var m in w.Missiles) if (m.Alive && m.ShooterId == me.Id && m.Homing(t.Id)) n++;
            return n;
        }

        private Vector3 Fight(World w, Aircraft me, Aircraft target, ref ControlInput input, ref float speed, ref bool burner, ref float maxG)
        {
            Vector3 to = target.Position - me.Position;
            float d = to.Length();
            Vector3 dir = to / Math.Max(d, 1f);
            float closing = Vector3.Dot(me.Velocity - target.Velocity, dir);
            float offNose = SimMath.Angle(me.Forward, to);
            bool behind = Vector3.Dot(target.Forward, dir) > 0.4f;
            float best = me.BestTurnSpeed;
            // What this jet has over that one (tactics only; the classic yardstick fights every jet the same).
            var edge = Style.Tactics ? Matchup.Of(me, target) : Matchup.Even;
            if (Style.Slash) edge = new Matchup(edge.Turn, edge.Speed, true, edge.Ripple, edge.Rate, edge.Tight);

            // Missile: a tone, a shot that can get there, and a moment's thought. With missiles to spare and the worse
            // turn, no thought and a second shot with the first still flying: spend them before the turning fight.
            var locked = w.Get(me.LockTargetId);
            if (Style.Missiles && locked != null && w.ShotBlocker(me) == null && me.LockInRange && me.LockProgress >= 1f)
            {
                if (_fireAt <= 0f) { float think = _rng.Range(0.2f, 1f); _fireAt = w.Time + (edge.Ripple ? 0f : think); }
                if (w.Time >= _fireAt && MissilesOn(w, me, locked) < (edge.Ripple ? 2 : 1)) { input.FireMissile = true; _fireAt = 0f; }
            }
            else _fireAt = 0f;

            // Guns: point the nose at the lead and fire when it's there.
            Vector3 lead = Gunnery.Aim(me, target, out float tof);
            if (Style.Guns && d < 1100f && SimMath.Angle(me.Forward, lead) < SimMath.Lerp(1.6f, 0.9f, _skill) * SimMath.Deg2Rad
                && !(SimConfig.BotNoHeadOn > 0f && SimMath.Angle(target.Forward, -dir) < SimConfig.BotNoHeadOn * SimMath.Deg2Rad))
                input.FireGun = true;

            // Stalemate: no shot for a while in a turning fight. With missiles left, run out at full power to get room and
            // speed back, then turn in again: a chasing enemy shows its nose, one that stays shows a fresh merge. With tactics
            // a bot with only its gun does it too (a fresh merge is a fresh gun pass; circling ends only when the SAM ring
            // closes), but not while the enemy's nose is anywhere near it: running then hands them a shot up the tailpipe.
            // Only if the stalemate drags on well past its patience does it go anyway.
            // With tactics, a fight where either jet nearly has its gun on the other is still going somewhere.
            bool nearShot = Style.Tactics && d < 1100f && (SimMath.Angle(me.Forward, lead) < SimConfig.BotNearShot * SimMath.Deg2Rad
                || SimMath.Angle(target.Forward, Gunnery.Aim(target, me, out _)) < SimConfig.BotNearShot * SimMath.Deg2Rad);
            if (_lastChance < 0f || nearShot || input.FireGun || input.FireMissile || (me.LockProgress >= 1f && me.LockInRange)) _lastChance = w.Time;
            bool slashOut = edge.Slash && SlashDone(me, target, d, closing, nearShot || input.FireGun || input.FireMissile);
            if (edge.Slash && me.KnownContacts.Contains(target.Id)) { _tally = target; _tallySeen = w.Time; }
            if (_extendUntil > w.Time)
            {
                // A slashing run is over at its range, or once it stops opening the range: chased, it only shows them its tail.
                bool runDone = _slashRun && w.Time - (_extendUntil - SimConfig.ExtendTime) > SimConfig.BotSlashRunMin && closing > 0f;
                if (runDone || d > (_slashRun ? SimConfig.ExtendRange : SimConfig.BotExtendRunRange)) _extendUntil = 0f;
                else
                {
                    _lastChance = w.Time; Extending = true;
                    speed = 1000f; burner = !Style.DryRun; maxG = Math.Min(maxG, _slashRun ? 4f : SimConfig.BotExtendG);
                    bool low = me.Altitude - w.Surface(me.Position) < 1500f;
                    float climb = low ? 0.25f : 0.08f; // low: get away from the ground too
                    Vector3 run;
                    if (_slashRun)
                    {
                        run = SlashRun(me, to, SimConfig.BotSlashRunAngle);
                        climb = Math.Max(climb, SimConfig.BotSlashClimb); // a zoom: the speed goes into height, kept for the next pass
                    }
                    else
                    {
                        // A stalemate run (#155). Straight away and level it is the run as it always was: the heading m long,
                        // so the climb share above is next to nothing. Otherwise a unit heading, with the run's own climb or dive.
                        if (SimConfig.BotExtendRunAngle >= 180f && SimConfig.BotExtendPitch == 0f) run = SimMath.Flat(-to);
                        else
                        {
                            run = SimConfig.BotExtendRunAngle >= 180f ? SimMath.SafeNormalize(SimMath.Flat(-to), -me.Forward) : SlashRun(me, to, SimConfig.BotExtendRunAngle);
                            climb = low ? Math.Max(SimConfig.BotExtendPitch, 0.25f) : SimConfig.BotExtendPitch;
                        }
                        if (d < SimConfig.BotExtendDryRange) burner = false; // no plume for their seeker until out of its reach
                    }
                    return SimMath.SafeNormalize(run + new Vector3(0, climb, 0), me.Forward);
                }
            }
            else if (slashOut || (Style.Missiles && me.Missiles > 0 || Style.Tactics && Style.Guns) && w.Time - _lastChance > Patience && d < SimConfig.ExtendRange * 0.6f
                     && (!Style.Tactics || w.Time - _lastChance > Patience * SimConfig.BotExtendWait
                         || SimMath.Angle(target.Forward, -to) > SimConfig.BotExtendAngle * SimMath.Deg2Rad))
            {
                _extendUntil = w.Time + SimConfig.ExtendTime;
                _slashRun = slashOut;
                _slashIn = false;
            }

            if (Style.Tactics && Doctrine(w, me, target, edge, d, dir, closing, offNose, lead, nearShot, ref speed, ref burner, ref maxG, out Vector3 run2)) return run2;

            // Energy: fight near the best turn speed. Burn to get there, or to run someone down.
            speed = best * 1.05f;
            burner = me.Speed < best * 0.95f || (behind && d > 1500f && closing < 40f);
            if (edge.Slash) { speed = best * SimConfig.BotSlashSpeed; burner = me.Speed < speed; } // keep the speed it fights with
            // Before the first pass (or, X_ARRALL, any head-on one): bring speed to spend in the turn that follows.
            if ((edge.Tight || edge.Rate) && closing > 0f && offNose < 0.6f && (_passAt < 0f || X.ArriveAll && d > 700f && SimMath.Angle(target.Forward, -dir) < 1f))
            {
                float arrive = edge.Tight ? X.TightArrive : X.Arrive;
                if (arrive > 0f) { speed = best * arrive; burner = me.Speed < speed; }
            }
            if (behind && d < 900f && closing > 60f) speed = target.Speed; // don't overshoot
            // Slow: the classic bot eases off, since a full pull only bleeds more. A tactics bot doesn't while it has the
            // height to dive for speed (Tactics may ease it by BotPullDepth, by default not at all): an eased pull loses the
            // race to point at the next merge. Low, a full pull at the stall can sink it into the ground.
            if (me.Speed < best * 0.8f && (!Style.Tactics || me.Altitude - w.Surface(me.Position) < SimConfig.BotVerticalFloor))
                maxG = Math.Min(maxG, 5f);

            if (edge.Rate && X.HoldSpeed > 0f && (!X.Only2 || _same > X.SameMin) && !nearShot)
            {
                speed = best * X.HoldSpeed; burner = me.Speed < speed;
                if (me.Speed < best * X.HoldG) maxG = Math.Min(maxG, Math.Max(1f, Autopilot.LiftG(me, SimMath.Lerp(EnergyAlpha(me), me.Body.Fbw.MaxAlpha, X.HoldDepth))));
            }
            if (edge.Rate && X.FullG && me.Speed > best * 0.9f) maxG = me.Body.Fbw.MaxG;

            if (Style.Tactics && Jink(w, me, target, d, dir, out Vector3 away)) { Jinking = true; maxG = Math.Max(maxG, 9f); return away; }

            if (w.Time >= _nextWobble)
            {
                float wobble = SimMath.Lerp(3f, 0.5f, _skill) * SimMath.Deg2Rad;
                _nextWobble = w.Time + _rng.Range(0.4f, 1.2f);
                _aimYaw = _rng.Range(-wobble, wobble);
                _aimPitch = _rng.Range(-wobble, wobble);
            }
            Vector3 aim = Style.Guns && d < 1600f ? lead : SimMath.SafeNormalize(to + target.Velocity * Math.Min(d / 600f, 4f), dir);
            // Keep height in the bank until it's time to spend it.
            float above = -to.Y, ground = SimMath.Flat(to).Length();
            if (above > 600f && ground > Math.Max(1800f, above)) aim = SimMath.SafeNormalize(SimMath.Flat(to), dir);
            else if (Style.Tactics && Cashing(me, edge, d, dir, target))
            {
                // A tight jet in one circle: spend the speed on angle. All the pull there is, no push to win the speed back.
                speed = best * X.Cash; burner = X.CashBurn && me.Speed < speed; maxG = me.Body.Fbw.MaxG;
                aim = SimMath.SafeNormalize(aim + new Vector3(0f, X.CashUp, 0f), aim);
            }
            else if (Style.Tactics) aim = Tactics(w, me, target, aim, lead, d, closing, Style.Pull, ref speed, ref burner, ref maxG);
            // Too fast to turn inside them: trade speed for height while turning (a high yo-yo).
            else if (d < 3000f && offNose > 0.5f && me.Speed > best * 1.4f)
                aim = SimMath.SafeNormalize(dir + new Vector3(0, 0.8f, 0), dir);
            if (Style.PunishSlow && !nearShot && d > 1100f && target.Speed < SimConfig.BotPunishSlow * target.BestTurnSpeed
                && SimMath.Angle(target.Forward, -dir) < SimConfig.BotPunishCone * SimMath.Deg2Rad)
            {
                // It has sold its speed to point at us: don't meet that nose. Keep it on the beam, climb, keep our speed;
                // it has to dive to fly again, and then its nose is off us.
                Vector3 beam = SimMath.Flat(Vector3.Cross(Vector3.UnitY, dir));
                if (Vector3.Dot(beam, me.Forward) < 0f) beam = -beam;
                speed = 1000f; burner = true;
                return SimMath.SafeNormalize(SimMath.SafeNormalize(beam, me.Forward) + new Vector3(0f, SimConfig.BotPunishClimb, 0f), me.Forward);
            }
            if (Style.Circle != 0 && Style.CircleOnce)
            {
                // At the pass (closing turns to opening, close in), choose once: two-circle turns toward the side the other
                // jet passed on (toward its tail), one-circle away from it. Held only until the nose is back within 90 deg.
                if (_prevClosing > 0f && closing <= 0f && d < 2000f) _circleSense = (Vector3.Dot(me.Right, dir) >= 0f ? 1f : -1f) * Style.Circle;
                _prevClosing = closing;
                if (_circleSense != 0f && (offNose < (Style.CircleRelease > 0f ? Style.CircleRelease : SimConfig.BotCircleRelease) * SimMath.Deg2Rad || d > SimConfig.BotCircleRange)) _circleSense = 0f;
                if (_circleSense != 0f && !nearShot)
                {
                    float natural = Vector3.Dot(me.Right, aim) >= 0f ? 1f : -1f;
                    if (_circleSense != natural)
                        aim = SimMath.SafeNormalize(SimMath.Flat(me.Right) * _circleSense + new Vector3(0f, Math.Clamp(aim.Y, -0.5f, 0.5f), 0f), me.Forward);
                }
            }
            else if (Style.Circle != 0 && d < SimConfig.BotCircleRange && offNose > SimConfig.BotCircleOff * SimMath.Deg2Rad && !nearShot)
            {
                // Past the pass, with the other jet off our nose: turn the way round the chosen circle asks, level, full pull.
                Vector3 ta = target.Acceleration;
                float theirs = Vector3.Cross(target.Velocity, ta).Y; // > 0: they turn right as seen from above
                float natural = Vector3.Dot(me.Right, aim) >= 0f ? 1f : -1f; // the way the pursuit turns now
                float sense = Math.Abs(theirs) < 1f ? natural : Math.Sign(theirs) * Style.Circle;
                // Only the way round is chosen: turning that way already, the fight flies as it would (vertical, nose low and all).
                if (sense != natural)
                {
                    Vector3 side = SimMath.Flat(me.Right) * sense;
                    aim = SimMath.SafeNormalize(side + new Vector3(0f, Math.Clamp(aim.Y, -0.5f, 0.5f), 0f), me.Forward);
                }
            }
            if (_flow != 0f && Style.Tactics && X.Flow && (edge.Rate || edge.Tight) && !nearShot && d < SimConfig.BotCircleRange && offNose > (edge.Tight ? _same < 0f ? X.TightFlowOne : X.TightFlowOff : _same < 0f ? X.FlowOne : X.FlowOff) * SimMath.Deg2Rad)
            {
                // Keep turning the way we are going round: a reversal costs the roll, the speed and the sight of them.
                float natural = Vector3.Dot(SimMath.SafeNormalize(SimMath.Flat(Vector3.Cross(Vector3.UnitY, me.Velocity)), me.Right), aim) >= 0f ? 1f : -1f;
                if (natural != _flow)
                    aim = SimMath.SafeNormalize(SimMath.Yaw(SimMath.SafeNormalize(SimMath.Flat(me.Velocity), me.Forward), _flow * MathF.PI * 0.5f) + new Vector3(0f, Math.Clamp(aim.Y, -0.5f, 0.5f), 0f), me.Forward);
            }
            if (edge.Rate && X.Zoom != 0f && (!X.Only2 || _same > X.SameMin) && !nearShot && offNose > 1f && me.Speed > best * X.ZoomSpeed)
                aim = SimMath.SafeNormalize(aim + new Vector3(0f, X.Zoom, 0f), aim); // the plane of the turn tilts up: they can't follow, slow
            if (Style.RateFight)
            {
                bool shotNow = d < 1100f && SimMath.Angle(me.Forward, lead) < SimConfig.BotShotCone * SimMath.Deg2Rad;
                if (me.Speed < best * SimConfig.BotRateFloor) _rebuild = true;
                else if (me.Speed > best * SimConfig.BotRateResume) _rebuild = false;
                if (_rebuild && !shotNow)
                {
                    // Out of speed: unload and run, a little nose low, on the burner, until it is back. Turning slow is their fight.
                    speed = 1000f; burner = true; maxG = Math.Min(maxG, 2.5f);
                    Vector3 run = SimMath.Flat(me.Forward) - Vector3.UnitY * (me.Altitude - w.Surface(me.Position) > SimConfig.BotVerticalFloor ? 0.2f : 0f);
                    return SimMath.SafeNormalize(run, me.Forward);
                }
                if (!shotNow && me.Speed < best * 1.1f)
                {
                    // Near the corner: no deeper than the buffet onset, full burner, so the speed holds.
                    speed = 1000f; burner = true;
                    maxG = Math.Min(maxG, Math.Max(1f, Autopilot.LiftG(me, EnergyAlpha(me))));
                }
            }
            if (Style.Tactics) aim = AimAhead(w, aim);
            return SimMath.SafeNormalize(aim + me.Right * _aimYaw + me.Up * _aimPitch, aim);
        }

        /// <summary>Is this a tight jet's moment to spend its speed? Going opposite ways round, close, and not already sitting behind them.</summary>
        private bool Cashing(Aircraft me, Matchup edge, float d, Vector3 dir, Aircraft target) =>
            edge.Tight && X.Cash > 0f && _passAt >= 0f && _same < X.CashSame && d < X.CashRange && me.Speed > me.BestTurnSpeed * X.CashFloor && Vector3.Dot(target.Forward, dir) < 0.2f;

        private bool Doctrine(World w, Aircraft me, Aircraft target, Matchup edge, float d, Vector3 dir, float closing, float offNose, Vector3 lead, bool nearShot,
            ref float speed, ref bool burner, ref float maxG, out Vector3 desired)
        {
            desired = me.Forward;
            if (!edge.Rate && !edge.Tight) return false;
            float best = me.BestTurnSpeed;
            Vector3 way = SimMath.SafeNormalize(SimMath.Flat(me.Velocity), me.Forward);
            Vector3 right = Vector3.Cross(Vector3.UnitY, way);
            bool pass = _wasClosing > 0f && closing <= 0f && d < 1500f;
            _wasClosing = closing;
            if (edge.Rate && X.Tally >= 1f || X.Tally >= 2f) { _tally = target; if (me.KnownContacts.Contains(target.Id)) _tallySeen = w.Time; }
            if (pass)
            {
                if (_flow == 0f) { _flow = Vector3.Dot(right, dir) >= 0f ? 1f : -1f; _settleAt = w.Time + _rng.Range(0f, X.Settle); }
                _passAt = w.Time; if (_firstPass < 0f || X.OverAll) _firstPass = w.Time;
                _through = edge.Rate && me.Speed < best * X.ThroughBelow && SimMath.Angle(target.Forward, me.Forward) > X.ThroughCross * SimMath.Deg2Rad;
            }
            if (SetTurn != 0) { _flow = SetTurn; _settleAt = -1f; _through = false; }
            else if (X.Settle > 0f && _settleAt >= 0f && _passAt >= 0f && w.Time >= _settleAt)
            {
                // The first pass: see which way they go and answer with the circle this jet wants, once.
                float theirs = Vector3.Cross(target.Velocity, target.Acceleration).Y;
                if (Math.Abs(theirs) > 200f) { _flow = Math.Sign(theirs) * (edge.Rate ? 1f : -1f); _settleAt = -1f; }
            }
            float round = Vector3.Cross(target.Velocity, target.Acceleration).Y, mine = Vector3.Cross(me.Velocity, me.Acceleration).Y;
            if (Math.Abs(round) > 200f && Math.Abs(mine) > 200f) _same += ((Math.Sign(round) == Math.Sign(mine) ? 1f : -1f) - _same) * SimConfig.Dt / X.SameT;
            _over = edge.Tight && X.Over > 0f && _firstPass >= 0f && w.Time - _firstPass < X.Over && _same < X.OverSame;
            if (edge.Rate && X.Trap > 0f)
            {
                // Caught slow in one small circle with their nose coming round behind us: that turn is theirs. Leave it upward, on thrust they lack.
                bool caught = d < X.TrapRange && offNose > 1.2f && SimMath.Angle(target.Forward, -dir) < 0.8f && me.Speed < best * 0.9f && target.Speed < me.Speed && me.Speed > best * X.TrapMin && _same > X.TrapSame;
                _trapFor = caught ? _trapFor + SimConfig.Dt : 0f;
                if (_trapFor > X.Trap) { _trapUntil = w.Time + X.TrapTime; _trapFor = 0f; }
                if (w.Time < _trapUntil && d < 1100f)
                {
                    speed = 1000f; burner = true; maxG = me.Body.Fbw.MaxG; Extending = true;
                    desired = SimMath.SafeNormalize(way * (1f - X.TrapUp) + SimMath.Yaw(way, _flow * MathF.PI * 0.5f) * X.TrapTurn + new Vector3(0f, X.TrapUp, 0f), me.Forward);
                    return true;
                }
            }
            if (_through)
            {
                bool shot = nearShot && SimMath.Angle(me.Forward, lead) < SimConfig.BotNearShot * SimMath.Deg2Rad;
                if (shot || me.Speed > best * X.ThroughUntil || d > X.ThroughRange || w.Time - _passAt > 20f || (w.Time - _passAt > 3f && closing > 0f)) _through = false;
                else
                {
                    Extending = true; _lastChance = w.Time;
                    speed = 1000f; burner = !X.Dry; maxG = Math.Min(maxG, 2.5f);
                    bool room = me.Altitude - w.Surface(me.Position) > SimConfig.BotVerticalFloor;
                    desired = SimMath.SafeNormalize(way + new Vector3(0f, room ? X.ThroughPitch : 0.05f, 0f), me.Forward);
                    return true;
                }
            }
            // Early turn: their nose is well off us and ours is on them outside a shot: start round before the pass, so we come out behind.
            if ((edge.Rate && _same > X.SameMin || edge.Tight && _same < -X.TightMin) && _flow != 0f && closing > 0f && !nearShot && d / Math.Max(closing, 1f) < (edge.Tight ? X.TightLead : X.LeadTurn) && offNose < 1f
                && SimMath.Angle(target.Forward, -dir) > X.LeadOff * SimMath.Deg2Rad)
            {
                speed = best * 1.3f; burner = true; maxG = me.Body.Fbw.MaxG;
                desired = SimMath.Yaw(way, _flow * MathF.PI * 0.5f);
                return true;
            }
            return false;
        }

        /// <summary>
        /// A faster jet that turns worse (<see cref="Matchup.Slash"/>) makes one pass and leaves: once it has been inside
        /// <see cref="SimConfig.BotSlashPass"/> and the range starts to open with no shot near, it runs out (the stalemate
        /// extension, at once instead of after its patience) and comes back for a fresh pass. Staying, it would be turning
        /// with a jet that turns better. Not with the enemy's nose on it: running then hands them a shot up the tailpipe.
        /// </summary>
        private bool SlashDone(Aircraft me, Aircraft target, float d, float closing, bool shooting)
        {
            if (d < SimConfig.BotSlashPass) _slashIn = true;
            return _slashIn && closing < 0f && !shooting
                && SimMath.Angle(target.Forward, me.Position - target.Position) > SimConfig.BotSlashAngle * SimMath.Deg2Rad;
        }

        /// <summary>
        /// A slashing jet runs with the enemy behind its wing, where the eyes' blind cone can hide them for a moment; a pilot
        /// who has just passed them knows where they are. For <see cref="SimConfig.BotSlashTally"/> after last seeing them it
        /// keeps fighting them; then they are lost like any other contact.
        /// </summary>
        private Aircraft Tally(World w) =>
            _tally != null && _tally.Alive && w.Time - _tallySeen < SimConfig.BotSlashTally ? _tally : null;

        /// <summary>
        /// Which way a slashing jet runs: not straight away, where the enemy would sit in the blind cone behind the tail and
        /// be lost, but off to the side nearer the nose, keeping them <paramref name="offDeg"/> off the nose
        /// (<see cref="SimConfig.BotSlashRunAngle"/>; a stalemate run may use the same geometry, <see cref="SimConfig.BotExtendRunAngle"/>).
        /// </summary>
        private static Vector3 SlashRun(Aircraft me, Vector3 to, float offDeg)
        {
            Vector3 toward = SimMath.SafeNormalize(SimMath.Flat(to), me.Forward);
            float a = offDeg * SimMath.Deg2Rad;
            Vector3 left = SimMath.Yaw(toward, a), right = SimMath.Yaw(toward, -a);
            return Vector3.Dot(left, me.Forward) >= Vector3.Dot(right, me.Forward) ? left : right;
        }

        /// <summary>
        /// A head-on pass with their gun on us: get out of the line of fire instead of holding the nose steady for our own
        /// shot. Nose to nose there is no deflection to solve, so whoever holds still on the lead first wins: a coin toss.
        /// Their lead predicts the path we were flying; a full pull across the line of sight takes us off it. Toward the side
        /// they pass on, a little up, so the jink is also the lead turn into the fight after. Our gun still fires if the nose
        /// swings across them.
        /// </summary>
        private bool Jink(World w, Aircraft me, Aircraft target, float d, Vector3 dir, out Vector3 away)
        {
            away = me.Forward;
            bool headOn = Vector3.Dot(target.Forward, dir) < -0.9f && Vector3.Dot(me.Forward, dir) > 0.9f;
            if (headOn && d < SimConfig.BotJinkRange
                && SimMath.Angle(target.Forward, Gunnery.Aim(target, me, out _)) < SimConfig.BotJinkCone * SimMath.Deg2Rad)
            {
                if (w.Time >= _jinkUntil) // a new jink: pick its side once, so the pull doesn't flip as the jets pass
                {
                    Vector3 right = SimMath.SafeNormalize(Vector3.Cross(SimMath.Up, dir), me.Right);
                    Vector3 up = Vector3.Cross(dir, right);
                    float side = Vector3.Dot(target.Position - me.Position, right) >= 0f ? 1f : -1f;
                    _jinkSide = SimMath.SafeNormalize(right * side + up * 0.5f, up);
                }
                _jinkUntil = w.Time + SimConfig.BotJinkHold;
            }
            if (w.Time >= _jinkUntil || d > SimConfig.BotJinkRange) return false;
            away = SimMath.SafeNormalize(me.Forward + _jinkSide * 2f, me.Forward); // well off the nose: a full pull
            return true;
        }

        /// <summary>
        /// Point the nose where the aim point is moving to, not where it is. The autopilot pulls in proportion to the nose's
        /// error, so a nose chasing a lead that sweeps round with a turning target settles some degrees behind it and the
        /// gun never comes on: in a turning fight between equal jets that was the whole stalemate. A pilot pulls the pipper
        /// through to where the target will be. A jump (the aim changing mode, or the first tick of a fight) is not motion.
        /// </summary>
        private Vector3 AimAhead(World w, Vector3 aim)
        {
            Vector3 was = _lastAim;
            float since = w.Time - _lastAimTime;
            bool tracking = _lastAimTime >= 0f && since > 0f && since < 0.1f;
            _lastAim = aim; _lastAimTime = w.Time;
            float step = tracking ? SimMath.Angle(was, aim) : 0f;
            if (step < 1e-5f || step > 0.2f) return aim;
            Vector3 axis = Vector3.Normalize(Vector3.Cross(was, aim));
            float ahead = MathF.Atan(step / since * SimConfig.BotAimAhead); // never past a right angle, however fast it sweeps
            return Vector3.Transform(aim, Quaternion.CreateFromAxisAngle(axis, ahead));
        }

        /// <summary>
        /// The other jet's nose is coming round to us inside the fight: a fresh merge, not a chase. Between two jets turning
        /// into each other the fight is a string of these head-on passes, and each goes to whoever gets the nose on first,
        /// so point at them now rather than drop the nose for speed.
        /// </summary>
        private static bool Remerge(Aircraft target, Vector3 dir, float d) =>
            d < SimConfig.BotRemergeRange && SimMath.Angle(target.Forward, -dir) < SimConfig.BotRemergeAngle * SimMath.Deg2Rad;

        /// <summary>
        /// Turning-fight tactics on top of pointing at the lead (<see cref="BotStyle.Tactics"/>). Behind a turning target and
        /// closing fast, fly lag pursuit: the nose on the point their tail has just left, dry power, so the circle stays
        /// outside theirs and there is no overshoot to hand them a reversal. Otherwise the pull rule (<see cref="PullRule"/>)
        /// decides whether this turn sells out (the alpha limit) or manages the energy (<see cref="Managed"/>); with no shot
        /// near, the other jet's nose not coming round to us (<see cref="Remerge"/>) and well below the best turn speed, the
        /// nose goes a little low (the vertical, while there is height) to get the speed back.
        /// </summary>
        private static Vector3 Tactics(World w, Aircraft me, Aircraft target, Vector3 aim, Vector3 lead, float d, float closing,
            PullRule rule, ref float speed, ref bool burner, ref float maxG)
        {
            Vector3 dir = (target.Position - me.Position) / Math.Max(d, 1f);
            float best = me.BestTurnSpeed;
            float tail = Vector3.Dot(target.Forward, dir); // 1: dead astern of them, -1: head on
            float leadOff = SimMath.Angle(me.Forward, lead);
            bool shot = leadOff < SimConfig.BotShotCone * SimMath.Deg2Rad && d < 1600f; // the gun is nearly there: take it

            if (tail > 0.2f && d < SimConfig.BotLagRange)
            {
                Vector3 acc = target.Acceleration;
                float pulling = (acc - target.Forward * Vector3.Dot(acc, target.Forward)).Length() / SimMath.G;
                // 15°: inside that the lead is a nudge away, so chase it.
                if (pulling > SimConfig.BotLagTurnG && closing > SimConfig.BotLagClosure && leadOff > 15f * SimMath.Deg2Rad)
                {
                    Vector3 lag = target.Position - target.Velocity * SimConfig.BotLagTime;
                    aim = SimMath.SafeNormalize(lag - me.Position, dir);
                    burner = false;
                    speed = Math.Min(speed, best);
                }
                return aim;
            }

            // A gun solution already on the nose is tracked at whatever g it takes, whatever the rule: that is shooting, not a
            // choice of how to spend the energy.
            bool tracking = leadOff < SimConfig.BotNearShot * SimMath.Deg2Rad && d < 1100f;
            bool sellOut = rule == PullRule.Limit || tracking || rule == PullRule.Situational && SellOut(me, target, lead, d);
            if (!sellOut) Managed(me, ref speed, ref burner, ref maxG);
            // Pointing first matters more than speed with a gun nearly on or their nose coming round, whatever the rule.
            if (shot || Remerge(target, dir, d) || rule != PullRule.Limit && sellOut) return aim;
            // As before #125: no more g asked than the wing makes at the alpha limit (it shapes how the stick shares roll and pull).
            if (rule == PullRule.Limit) maxG = Math.Min(maxG, Math.Max(1f, Autopilot.LiftG(me, me.Body.Fbw.MaxAlpha)));
            float share = me.Speed / best;
            if (d < 3000f && share < SimConfig.BotSlowShare && me.Altitude - w.Surface(me.Position) > SimConfig.BotVerticalFloor)
                aim = SimMath.SafeNormalize(aim - Vector3.UnitY * SimConfig.BotNoseLow, aim);
            return aim;
        }

        /// <summary>
        /// The managed turn: at or below <see cref="SimConfig.BotManageSpeed"/> times the corner (about the best sustained
        /// speed) the pull stops at <see cref="EnergyAlpha"/>, on full burner, so the engine holds the speed; faster, the pull and
        /// the throttle are as in any fight (the pull free, the speed brought down toward the corner), since speed above that
        /// only widens the circle.
        /// </summary>
        private static void Managed(Aircraft me, ref float speed, ref bool burner, ref float maxG)
        {
            float hold = me.BestTurnSpeed * SimConfig.BotManageSpeed;
            if (me.Speed > hold) return;
            speed = 1000f; burner = true; // all the power there is: the sustained turn is what the engine can hold
            maxG = Math.Min(maxG, Math.Max(1f, Autopilot.LiftG(me, EnergyAlpha(me))));
        }

        /// <summary>
        /// Is a full pull worth its speed now (<see cref="PullRule.Situational"/>)? Yes when our nose can reach the lead, inside
        /// <see cref="SimConfig.BotSellOutRange"/>, within <see cref="SimConfig.BotSellOutTime"/> at the turn rate the limit
        /// gives now, less how fast the lead is running away round the circle; and when their nose is that close to their lead
        /// on us, since a break that spoils their shot is the other half of selling out. Otherwise no shot can be reached soon,
        /// and the jet that keeps its energy wins the fight that follows.
        /// </summary>
        public static bool SellOut(Aircraft me, Aircraft target, Vector3 lead, float d)
        {
            if (d > SimConfig.BotSellOutRange) return false;
            return Reach(me, target, lead) < SimConfig.BotSellOutTime || Reach(target, me, Gunnery.Aim(target, me, out _)) < SimConfig.BotSellOutTime;
        }

        /// <summary>
        /// Seconds for <paramref name="a"/>'s nose to come onto <paramref name="lead"/> at the turn rate its limit gives at its
        /// present speed, the lead moving away round <paramref name="b"/>'s turn at the rate their sightline swings.
        /// </summary>
        private static float Reach(Aircraft a, Aircraft b, Vector3 lead)
        {
            float off = SimMath.Angle(a.Forward, lead);
            float n = Math.Min(a.Body.Fbw.MaxG, Autopilot.LiftG(a, a.Body.Fbw.MaxAlpha));
            float rate = SimMath.G * MathF.Sqrt(Math.Max(n * n - 1f, 0f)) / Math.Max(a.Speed, 40f);
            Vector3 r = b.Position - a.Position;
            float rr = Math.Max(r.LengthSquared(), 1f);
            float sight = Vector3.Cross(r, b.Velocity - a.Velocity).Length() / rr; // rad/s the sightline swings
            float gain = rate - sight;
            return gain > 0.01f ? off / gain : float.MaxValue;
        }

        /// <summary>
        /// The deepest a managed turn pulls: <see cref="SimConfig.BotPullDepth"/> of the way from where the wing starts to lose
        /// its suction (the buffet onset, where the drag rises) to the alpha limit. Deeper only bleeds the speed (#116).
        /// </summary>
        public static float EnergyAlpha(Aircraft me)
        {
            float onset = me.Body.Frame.SuctionLossStart, limit = me.Body.Fbw.MaxAlpha;
            return SimMath.Lerp(Math.Min(onset, limit), limit, SimConfig.BotPullDepth);
        }

        // ---------------------------------------------------------------- team plan

        private static Vector3 Home(int team) => new Vector3(0, 0, team == 0 ? -SimConfig.SpawnDepth : SimConfig.SpawnDepth);

        /// <summary>Where the enemy probably is: a contact, else the freshest map blip moved on along its heading, else their side's start.</summary>
        private static Vector3 EnemyGuess(World w, Aircraft me, Aircraft target)
        {
            if (target != null) return SimMath.Flat(target.Position);
            Vector3 centre = SimMath.Flat(me.Position);
            Vector3 best = Home(1 - me.Team);
            float bestD = float.MaxValue;
            foreach (var blip in w.Sweep[me.Team].Values)
            {
                float age = w.Time - blip.Time;
                Vector3 p = SimMath.Flat(blip.Position + blip.Heading * (Math.Min(age, 12f) * 230f));
                float d = Vector3.Distance(p, centre);
                if (d < bestD) { bestD = d; best = p; }
            }
            return best;
        }

        /// <summary>Which way the enemy is heading: a contact's track, else a map blip's, else from their side toward ours.</summary>
        private static Vector3 EnemyHeading(World w, Aircraft me, Aircraft target)
        {
            if (target != null) return SimMath.SafeNormalize(SimMath.Flat(target.Velocity), SimMath.Flat(target.Forward));
            Vector3 sum = Vector3.Zero;
            foreach (var blip in w.Sweep[me.Team].Values) sum += SimMath.Flat(blip.Heading);
            return SimMath.SafeNormalize(sum, SimMath.SafeNormalize(Home(me.Team) - Home(1 - me.Team), SimMath.Forward));
        }

        /// <summary>
        /// Radar warning: of the radars we hear, the one nearest our nose, as a flat direction. A bearing has no range or height,
        /// so it is only ever a way to face: never a point to fly to or a target to shoot at. False when we hear none.
        /// </summary>
        private static bool HeardBearing(Aircraft me, out Vector3 bearing)
        {
            bearing = Vector3.Zero;
            float best = float.MaxValue;
            foreach (var b in me.Heard)
            {
                float off = SimMath.Angle(me.Forward, b);
                if (off < best) { best = off; bearing = b; }
            }
            return best < float.MaxValue;
        }

        /// <summary>Behind their wing line, or close enough that it no longer matters.</summary>
        private static bool InTheirRear(Aircraft me, Aircraft target)
        {
            Vector3 fromThem = me.Position - target.Position;
            return fromThem.Length() < 3000f || Vector3.Dot(SimMath.SafeNormalize(fromThem, target.Forward), target.Forward) < -0.2f;
        }

        private static Vector3 TeamCentre(World w, Aircraft me, bool includeMe)
        {
            Vector3 sum = Vector3.Zero;
            int n = 0;
            foreach (var a in w.Aircraft)
                if (a.Alive && a.Team == me.Team && (includeMe || a != me)) { sum += SimMath.Flat(a.Position); n++; }
            return n > 0 ? sum / n : SimMath.Flat(me.Position);
        }

        /// <summary>Fly this jet's part of the plan toward the enemy: its offset from the team's line, its height, its place in the order.</summary>
        private Vector3 Approach(World w, Aircraft me, Aircraft target, ref float speed, ref bool burner)
        {
            var r = Role;
            speed = r.Speed;
            burner = r.Burner;
            Vector3 ahead = SimMath.SafeNormalize(SimMath.Flat(me.Forward), SimMath.Forward);

            if (r.Hold)
            {
                // A combat air patrol: circle a point at home, offset by the role, and wait.
                Vector3 post = Home(me.Team) * 0.8f + new Vector3(r.Lateral, 0, 0);
                Vector3 off = SimMath.Flat(post - me.Position);
                float k = off.Length() / 4000f;
                float angle = k >= 1f ? 90f * (1f - SimMath.Clamp01((k - 1f) / 0.6f)) : 90f + 50f * (1f - k);
                Vector3 orbit = SimMath.Yaw(SimMath.SafeNormalize(off, ahead), angle * SimMath.Deg2Rad);
                return Autopilot.HoldAltitude(w, me, orbit, r.Altitude);
            }

            Vector3 goal = EnemyGuess(w, me, target);
            if (r.Behind > 0f) goal -= EnemyHeading(w, me, target) * r.Behind;
            Vector3 axis = SimMath.SafeNormalize(goal - TeamCentre(w, me, true), ahead);
            Vector3 right = SimMath.Yaw(axis, MathF.PI * 0.5f);
            float along = Vector3.Dot(goal - SimMath.Flat(me.Position), axis);
            // Keep the offset until the last few km, then turn in on them.
            // A flank keeps its offset only until it has them in sight; then it cuts for the point behind them.
            float offset = r.Behind > 0f && target != null ? 0f : r.Lateral * SimMath.Clamp01((along - 5000f) / 8000f);
            Vector3 aim = goal + right * offset;
            Vector3 heading = SimMath.SafeNormalize(SimMath.Flat(aim - me.Position), ahead);
            // A radar heard with nobody seen: turn to face it, so our own radar looks that way. A silent or flanking role keeps its route.
            if (target == null && !r.Silent && r.Behind <= 0f && HeardBearing(me, out var heard)) heading = heard;

            if (r.Trail > 0f)
            {
                float front = float.MinValue, mine = Vector3.Dot(SimMath.Flat(me.Position), axis);
                foreach (var a in w.Aircraft)
                    if (a.Alive && a.Team == me.Team && a != me) front = Math.Max(front, Vector3.Dot(SimMath.Flat(a.Position), axis));
                if (front > float.MinValue)
                {
                    float gap = front - mine;
                    if (gap < r.Trail - 500f) speed *= 0.75f;
                    else if (gap > r.Trail + 1500f) speed *= 1.15f;
                }
            }
            return Autopilot.HoldAltitude(w, me, heading, r.Altitude);
        }

        /// <summary>
        /// The bait: once an enemy is close, run back toward the team (dry power, staying cold) until a teammate is near
        /// enough to take the shot. False when there's no one to drag or no one to drag them onto.
        /// </summary>
        private bool Drag(World w, Aircraft me, out Vector3 desired, ref float speed)
        {
            desired = me.Forward;
            Aircraft chaser = null;
            float d = 12000f;
            foreach (var id in me.KnownContacts)
            {
                var e = w.Get(id);
                if (e == null || !e.Alive) continue;
                float de = Vector3.Distance(e.Position, me.Position);
                if (de < d) { d = de; chaser = e; }
            }
            if (chaser == null) return false;
            bool anyMate = false;
            foreach (var a in w.Aircraft)
            {
                if (!a.Alive || a.Team != me.Team || a == me) continue;
                anyMate = true;
                if (Vector3.Distance(a.Position, chaser.Position) < 6000f) return false; // the trap has closed: fight
            }
            if (!anyMate) return false;
            Vector3 toTeam = SimMath.Flat(TeamCentre(w, me, false) - me.Position);
            desired = Autopilot.HoldAltitude(w, me, SimMath.SafeNormalize(toTeam, me.Forward), Role.Altitude);
            speed = 300f; // all the dry power there is
            return true;
        }

        /// <summary>No leader or plan: close on the nearest known enemy or map blip, each bot by its own route until it's near.</summary>
        private Vector3 Advance(World w, Aircraft me, Aircraft target)
        {
            Vector3 goal = Vector3.Zero;
            float best = float.MaxValue;
            if (target != null) { goal = target.Position; best = Vector3.Distance(goal, me.Position); }
            else
                foreach (var blip in w.Sweep[me.Team].Values)
                {
                    float age = w.Time - blip.Time;
                    Vector3 p = blip.Position + blip.Heading * (Math.Min(age, 12f) * 230f);
                    float d = SimMath.Flat(p - me.Position).Length();
                    if (d < best) { best = d; goal = p; }
                }
            if (best == float.MaxValue)
                goal = new Vector3(MathF.Sin(w.Time * 0.02f + _tacticOffset), 0, MathF.Cos(w.Time * 0.02f + _tacticOffset)) * 8000f;

            Vector3 flat = SimMath.Flat(goal - me.Position);
            Vector3 heading = SimMath.SafeNormalize(flat, me.Forward);
            if (flat.Length() > 12000f)
            {
                Vector3 side = SimMath.Yaw(heading, MathF.PI * 0.5f);
                heading = SimMath.SafeNormalize(flat + side * _tacticOffset, heading);
            }
            if (target == null && HeardBearing(me, out var heard)) heading = heard; // face a radar we hear
            float alt = target != null && best < 10000f ? target.Altitude : _tacticAlt;
            return Autopilot.HoldAltitude(w, me, heading, alt);
        }
    }
}

namespace AllTheCircles.Sim
{
    /// <summary>Experiment switches, from the environment.</summary>
    public static class X
    {
        static float F(string n, float d) => float.TryParse(Environment.GetEnvironmentVariable("X_" + n), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var v) ? v : d;
        static long _ticks; public static void OverTicks() => System.Threading.Interlocked.Increment(ref _ticks); // how long the limiter was off, all fights
        static X() { if (F("OVER", 0) > 0) AppDomain.CurrentDomain.ProcessExit += (_, _) => Console.Error.WriteLine($"limiter off {_ticks * SimConfig.Dt:0} s in all"); }
        public static readonly bool Flow = F("FLOW", 1) > 0, FullG = F("FULLG", 0) > 0, Dry = F("DRY", 0) > 0, Only2 = F("ONLY2", 0) > 0, CashBurn = F("CASHBURN", 1) > 0, ArriveAll = F("ARRALL", 0) > 0, OverAll = F("OVERALL", 0) > 0;
        public static readonly float FlowOff = F("FLOWOFF", 45), Settle = F("SETTLE", 1.5f), HoldSpeed = F("HOLD", 0), HoldG = F("HOLDG", 1f), HoldDepth = F("HOLDDEPTH", 0.3f),
            ThroughBelow = F("THRU", 0), ThroughUntil = F("THRUTO", 1.4f), ThroughRange = F("THRURANGE", 3000), ThroughCross = F("THRUCROSS", 90), ThroughPitch = F("THRUPITCH", 0f),
            SameT = F("SAMET", 2), SameMin = F("SAMEMIN", 0.3f), TightMin = F("TIGHTMIN", 0.3f), Tally = F("TALLY", 2), Trap = F("TRAP", 0), TrapRange = F("TRAPRANGE", 450), TrapTime = F("TRAPTIME", 6), TrapUp = F("TRAPUP", 0.8f), TrapMin = F("TRAPMIN", 0f), TrapSame = F("TRAPSAME", -2f), TightFlowOff = F("TFLOWOFF", F("FLOWOFF", 45)), TightLead = F("TLEAD", F("LEAD", 0)), TrapTurn = F("TRAPTURN", 0), Zoom = F("ZOOM", 0), ZoomSpeed = F("ZOOMSPEED", 1.1f), LeadTurn = F("LEAD", 0), Cash = F("CASH", 0), Over = F("OVER", 0), OverFloor = F("OVERFLOOR", 1.02f), OverSame = F("OVERSAME", 0f), Arrive = F("ARR", 0), TightArrive = F("TARR", 0), TightFlowOne = F("TFLOWONE", F("TFLOWOFF", F("FLOWOFF", 45))), FlowOne = F("FLOWONE", F("FLOWOFF", 45)), CashSame = F("CASHSAME", 0f), CashRange = F("CASHRANGE", 2500), CashFloor = F("CASHFLOOR", 0.4f), CashUp = F("CASHUP", 0f), LeadOff = F("LEADOFF", 20);
    }
}
