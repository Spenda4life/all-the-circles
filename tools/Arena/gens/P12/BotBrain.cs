using System;
using System.Numerics;
using AllTheCircles.Sim;
using AllTheCircles.Sim.Flight;

namespace AllTheCircles.Gens.P12
{
    /// <summary>
    /// Which weapons, defences and fight tactics a bot may use. The narrow styles exist for the balance harness; Classic is
    /// the bot from before turning-fight tactics (pure lead pursuit, flat turns), kept as the yardstick for them.
    /// </summary>
    public sealed class BotStyle
    {
        public string Name;
        public bool Missiles, Guns, Defend, Burner, Tactics;
        /// <summary>With tactics: fly the circle this jet is good at (<see cref="Matchup.Rate"/>, <see cref="Matchup.Tight"/>). The harness turns it off to fight the bots from before it.</summary>
        public bool OwnCircle = true;
        /// <summary>With tactics: when to pull to the limit and when to manage the energy (issue #125).</summary>
        public PullRule Pull = PullRule.Limit;
        /// <summary>
        /// Which circle to fight on after a pass, picked once at the pass and held until the nose is back inside
        /// Cfg.Now.BotCircleRelease (harness probe, rate vs radius): 0 the bot as it was, +1 two-circle (turn
        /// the same way round as the other jet), -1 one-circle (the opposite way round, nose to nose on one circle).
        /// </summary>
        public int Circle;
        /// <summary>Harness probe: a rate fighter's plan. Never sells its speed below the corner: unloads and runs to get it back.</summary>
        public bool RateFight;
        /// <summary>Harness probe: a slow jet pointing at us from outside gun range is left on the beam while we climb; we go in once its nose is off.</summary>
        public bool PunishSlow;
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
    ///   1. Survive: the ground, the SAM sites, missiles (off the burner, turn hard across it, flares).
    ///   2. Fight a known enemy that's close: heat-seekers when the seeker has a tone and the shot is in range, lead for guns.
    ///   3. Otherwise keep formation on its leader, fly the plan, or advance on the last map contact.
    /// </summary>
    public sealed partial class BotBrain : IBotPilot, AllTheCircles.Arena.IBot
    {
        // mech trials: the rate jet's speed on OwnMatch's way in (x best turn speed), and on it all the way in
        static readonly float MatchSpeed = float.Parse(Environment.GetEnvironmentVariable("MATCH_SPEED") ?? "1.7", System.Globalization.CultureInfo.InvariantCulture); static readonly bool MatchAll = Environment.GetEnvironmentVariable("MATCH_ALL") == "1";
        public BotStyle Style = BotStyle.Full;
        /// <summary>How good a pilot this bot is: the match's setting (<see cref="AllTheCircles.Sim.Net.MatchStart.Level"/>).</summary>
        public BotLevel Level = BotLevels.All[BotLevels.Default];
        /// <summary>
        /// Harness only (the balance benchmark's set first turn): +1 pulls round to the right, -1 to the left, level, whatever
        /// the fight wants; 0, always in the game, the bot decides. A missile, a collision course and the ground still come first.
        /// </summary>
        public int SetTurn;
        /// <summary>
        /// Harness only (the balance benchmark's set circle): the way round it goes for the whole fight, +1 right, -1 left, so two
        /// of them fly every turn in one kind of fight; 0, always in the game, the bot decides. It still aims, runs and defends.
        /// </summary>
        public int SetWay;
        /// <summary>
        /// Harness only: sees at once and moves the stick at once, into corners no stick has, as every bot did until 2026-12-31. To
        /// find what the limits cost, and to fly the older generations as they were trained.
        /// </summary>
        public bool Superhuman { get; set; }
        /// <summary>This jet's part in the team plan. Null: the old freelance approach, each bot by its own route.</summary>
        public Role Role { get; set; }

        private readonly SimRandom _rng;
        private int _reactingTo = -1;
        private float _noticeAt;      // when the pilot looks round and sees the missile (sim time)
        private bool _evading;        // a seen missile is on us: no burner this tick
        private bool _deep;           // this tick's pull is for a gun nearly on: past FlyByWire.WorkAlpha if need be
        private float _breakSide = 1f;
        private float _fireAt;
        // Pilot quality: how hard they pull, how steady they aim, how quickly they see a missile.
        private readonly float _skill;
        private float Skill => Level.Skill ?? _skill;
        private float _passAt = -100f, _passSide = 1f, _passTurn, _passSoon, _passDraw = -1f, _passUp; // the last way in to a head-on pass, and the side it went
        private float _wideAt = -100f;                // when the enemy was last seen going wide of a head-on pass

        /// <summary>Whether the pass is one to come in wide on: the enemy's nose near us, or with PassMin only once it holds that nose off us itself.</summary>
        private bool Wide(World w, float nose)
        {
            var c = Cfg.Now;
            if (c.PassMin <= 0f) return nose < 0.6f;
            if (nose > c.PassMin * SimMath.Deg2Rad && nose < 1.6f) _wideAt = w.Time;
            return w.Time - _wideAt < 1f;
        }
        private float _gunOn; // s the lead has been on the nose: a slow pilot fires only after BotLevel.GunDelay of it
        private bool _seesFlares = true; // whether this missile's flare cue gets an answer (BotLevel.FlareChance)
        private int _flaringAt = -1; // the missile the flare button is held for
        private readonly GroundWatch _ground = new GroundWatch();
        private float _aimYaw, _aimPitch, _nextWobble;
        private readonly float _tacticAlt, _tacticOffset;
        // Breaking a stalemate: a turning fight that gives no shot for a while is left, at full power, to come back with room.
        private readonly float _patience; // share of Cfg.BotPatience
        private float _lastChance = -1f, _extendUntil;
        // Where the fight's aim point was a tick ago, to see how fast it is moving (BotStyle.Tactics).
        private Vector3 _lastAim;
        private float _lastAimTime = -1f;
        // Spoiling a head-on gun pass (BotStyle.Tactics): which way, out of the line of fire, and until when.
        private Vector3 _jinkSide;
        private float _jinkUntil;
        // Slashing (Matchup.Slash): has this pass come inside the slash range since the last run out?
        private bool _slashIn, _slashRun;
        private bool _rebuild; // RateFight: unloaded, getting the speed back
        private float _prevClosing = 1f, _circleSense; // BotStyle.Circle: closing last tick, and the way round chosen at the last pass (0: none)
        // Flying our jet's own circle (OwnCircle), all about one opponent: the way round we turn (+1 right, 0 before the first
        // pass), when to answer the way they turned, how much the two of us turn the same way round (1: two circles, -1: one),
        // when we first passed, how long we have been in the other jet's kind of fight, and how long a rate fighter has been
        // trapped and until when it runs.
        private int _circleFoe = -1;
        private float _way, _settleAt, _same, _firstPass, _wasClosing, _wrongFor, _trappedFor, _escapeUntil;
        private bool _limiterOff, _over, _brake;
        private float _dark; // how far its own sight has gone, as a player's screen would show
        // The jet a slashing bot is fighting and when it last saw it: running, it keeps the tally a moment out of sight.
        private Aircraft _tally;
        private float _tallySeen = float.MinValue;
        /// <summary>Running out of a stalemated fight to come back with room (for the harness and debugging).</summary>
        public bool Extending { get; private set; }
        /// <summary>Until when the present run out goes on (sim time; at or before now: not running). Defending a missile
        /// on the way does not end it (for the harness).</summary>
        public float ExtendUntil => _extendUntil;
        /// <summary>The patience in use: the style's override, else the drawn one.</summary>
        public float Patience => Style.Patience ?? _patience * Cfg.Now.BotPatience;
        /// <summary>Jinking out of a head-on gun pass (for the harness and debugging).</summary>
        public bool Jinking { get; private set; }

        public BotBrain(int seed) : this(seed, new Cfg()) { }

        public BotBrain(int seed, Cfg cfg)
        {
            Cfg = Cfg.Now = cfg;
            Level = cfg.Level;
            _rng = new SimRandom(seed);
            _skill = _rng.Value();
            float r = _rng.Value();
            _tacticAlt = r < 0.2f ? Cfg.Now.BotAdvanceLow : r < 0.7f ? Cfg.Now.BotAdvanceMid : Cfg.Now.BotAdvanceHigh;
            _tacticOffset = _rng.Range(-6000f, 6000f);
            _patience = _rng.Range(0.7f, 1.3f);
            _eyes = new Eyes(seed);
        }

        // Fair play (Eyes.cs)
        private readonly Eyes _eyes;
        private bool _looks;
        /// <summary>Getting out of another jet's way this tick (for the arena).</summary>
        public bool Dodging { get; private set; }
        /// <summary>A jet as this pilot has it: an enemy may be a picture of it.</summary>
        private Aircraft See(World w, int id)
        {
            var a = w.Get(id);
            return _looks && a != null ? _eyes.Fought(a, Cfg) : a;
        }

        /// <summary>The lead on it. A player's HUD draws the exact one near the nose; anywhere else it is judged.</summary>
        private Vector3 Lead(Aircraft me, Aircraft t, out float time)
        {
            if (_looks && Cfg.EyesPip > 0f && Vector3.DistanceSquared(me.Position, t.Position) < 1800f * 1800f && SimMath.Angle(me.Forward, t.Position - me.Position) < 40f * SimMath.Deg2Rad) t = Eyes.Exact(t);
            return Gunnery.Aim(me, t, out time);
        }

        /// <summary>This bot's own numbers.</summary>
        public Cfg Cfg = new Cfg();
        private Cfg _against; // the numbers for the jet it last fought

        /// <summary>
        /// A free-for-all's jets come back (<paramref name="who"/> just did, in a fresh jet). A fresh fight: with everyone when the jet is our
        /// own, with it when it is theirs, whose flares are full again too.
        /// </summary>
        public void Respawned(Aircraft self, Aircraft who)
        {
            bool mine = who == self;
            if (mine || _tally == who) { _tally = null; _slashIn = _slashRun = false; }
            if (mine || _circleFoe == who.Id) _circleFoe = -1;
            if (mine || _flareFoe == who.Id) _flareFoe = -1;
            if (mine || _cutFoe == who.Id) _cutFoe = -1;
            if (mine || _readFoe == who.Id) _readFoe = -1;
            if (mine || _outFoe == who.Id) _outFoe = -1;
            if (mine || _onto == who.Id) { _onto = -1; _chasedFor = 0f; _backUntil = -1f; _ahead.Forget(); }
            _prospects.Remove(who.Id);
            _eyes.Forget(who.Id);
            if (!mine) return;
            _prospects.Clear();
            _ground.Reset();
            _reactingTo = _flaringAt = -1;
            _lastChance = _lastAimTime = _dodgeUntil = -1f;
            _extendUntil = _jinkUntil = _gunOn = _dark = _circleSense = 0f;
            _rebuild = _limiterOff = _over = _brake = _unloading = _planning = false;
        }

        /// <summary>One enemy left in a team match (and with solo under 2, no teammate either).</summary>
        private static bool Duel(World w, Aircraft me, float solo)
        {
            int foes = 0, mates = 0;
            foreach (var a in w.Aircraft) if (a.Alive && a != me) { if (a.Team == me.Team) mates++; else foes++; }
            return foes == 1 && (mates == 0 || solo >= 2f);
        }

        private bool _apart;
        /// <summary>Every other enemy farther than this, a few seconds from now too: a 1v1 for as long as it lasts.</summary>
        private bool Apart(World w, Aircraft me, Aircraft target, float far)
        {
            far *= _apart ? 0.85f : 1f; _apart = false;
            if (Vector3.Distance(me.Position, target.Position) > far) return false;
            foreach (var id in me.KnownContacts)
            {
                var e = See(w, id); if (e == null || !e.Alive || e.Id == target.Id) continue;
                Vector3 to = e.Position - me.Position;
                if (to.Length() < far || (to + (e.Velocity - me.Velocity) * Cfg.ForTeam[(me.Type == AircraftType.RadiusJet ? 2 : 0) + (target.Type == AircraftType.RadiusJet ? 1 : 0)].SoloAhead).Length() < far * 0.6f) return false;
            }
            return _apart = true;
        }

        public void Think(World w, Aircraft me, float dt, ref ControlInput input)
        {
            Cfg.Now = Cfg; Eyes.From = me.Position;
            input = new ControlInput(); // start clean: held buttons must not stick
            Extending = Jinking = _diving = false;
            Vector3 desired;
            float speed = SimConfig.CruiseSpeed, maxG = SimMath.Lerp(7.5f, 9f, Skill);
            bool burner = false;
            TeamStart(w, me);
            CountFlares(w, me);
            _eyes.Delay = Superhuman ? 0f : Level.Reaction; // read afresh, so its F1 slider counts at once
            _looks = _eyes.Delay > 0f || Eyes.On(Cfg) && w.Airfield == null;
            if (_looks) _eyes.Update(w, me, _dark, Cfg, w.Airfield != null);
            if (Cfg.AimHelpOff > 0f) { me.GunLock = 0f; me.GunLockId = -1; } // before this tick's rounds; the game starts it again from nothing
            var target = PickTarget(w, me) ?? Tally(w);
            if (_team && target != null && w.Airfield == null) target = Chaser(w, me, target) ?? target;
            if (target != null && w.Airfield == null) target = Attacker(w, me, target) ?? target;
            if (_team && target != null && w.Airfield == null) target = Support(w, me, target) ?? target;
            if (_team && w.Airfield == null) WatchChase(w, me, target);
            if (w.Airfield == null && target != null && (_against ?? Cfg).BreakAt > 0f) target = BreakInto(w, me, target, _against ?? Cfg) ?? target;
            _onto = target?.Id ?? -1;
            if (Other != null && (!_team || RunTeam != 0f) && target != null) ReadRun(w, me, target);
            if (Cfg.For != null && target != null)
            {
                int pair = (me.Def.Type == AircraftType.RadiusJet ? 2 : 0) + (target.Def.Type == AircraftType.RadiusJet ? 1 : 0);
                _against = (_team ? Cfg.ForTeam : Cfg.For)[pair];
                if (_team && _against.SoloLast > 0f && (Duel(w, me, _against.SoloLast) || _against.SoloFar > 0f && Apart(w, me, target, _against.SoloFar))) _against = Cfg.For[pair];
            }
            Cfg.Now = _against ?? Cfg;
            bool fast = Cfg.Now.Fast != null && target != null && FastFoe(w, me, target, dt);
            if (Cfg.Now.Bare != null && me.Missiles <= 0 && target != null) Cfg.Now = Cfg.Now.Bare;
            else if (Cfg.Now.Tail != null && (OnTail(me, target) || Cfg.Now.TailAny > 0f && _team && AnyOnTail(w, me))) Cfg.Now = Cfg.Now.Tail;
            else if (_team && Cfg.Now.Open != null && OpenFoe(w, me, target, Cfg.Now)) Cfg.Now = Cfg.Now.Open;
            else if (_team && (Cfg.Now.Pin != null || Cfg.Now.Free != null) && Paired(w, me, target) is int part && part != 0 && (part > 0 ? Cfg.Now.Pin : Cfg.Now.Free) is Cfg mine) Cfg.Now = mine;
            else if (Cfg.Now.Ahead != null && !(Cfg.Now.AheadUntil > 0f && w.Time > Cfg.Now.AheadUntil) && Behind(me, target)) Cfg.Now = Cfg.Now.Ahead;
            else if (fast) Cfg.Now = Cfg.Now.Fast;
            else if (_team) Cfg.Now = Role2(w, me, Cfg.Now);
            if (me.Missiles <= 0 && (_against ?? Cfg).Empty is Cfg empty) Cfg.Now = empty;
            Level = Cfg.Now.Level;
            bool strikes = false, cruising = false;
            if (w.Airfield != null)
            {
                target = AirfieldTarget(w, me, target);
                strikes = target == null && Attacking(w, me) && Strikes(w, me);
            }
            if (target != null) input.Designated = target.Id + 1;

            bool planned = Role != null && me.LeaderId < 0 && w.Airfield == null;
            float commit = planned ? Role.CommitRange : Cfg.Now.MergeRange;
            // A silent role flies with its radar off, on eyes and the team's datalink, until it is near where the enemy should be.
            if (SimConfig.RadarWarning)
                me.RadarOn = !(planned && Role.Silent) || SimMath.Flat(EnemyGuess(w, me, target) - me.Position).Length() < Cfg.Now.SilentUntil;

            _evading = _deep = false;
            if (target != null) WatchFlares(w, me, target);
            if (me.Incoming == null) { _reactingTo = -1; _preHeld = Style.Defend && me.Flares > 0 && PreFlare(w, me); if (_preHeld) input.Flares = true; }
            if (Cfg.Now.PreBreakLock > 0f && target != null && PreBreak(w, me, target, out Vector3 early))
            {
                if (me.Incoming != null) Defend(w, me, ref input, out _, ref speed); // the flares
                desired = early; speed = 1000f; maxG = me.Body.Fbw.MaxG; _deep = true; _over = me.Speed > me.BestTurnSpeed * Cfg.Now.PreBreakOver;
            }
            else if (Style.Defend && me.Incoming != null && Defend(w, me, ref input, out desired, ref speed)) maxG = 9f;
            else if (Style.Defend && My(me).EarlyLock > 0f && me.Incoming == null && EarlyBreak(w, me, target, out Vector3 sooner)) { desired = sooner; speed = me.BestTurnSpeed * My(me).BreakSpeed; maxG = 9f; _evading = true; if (me.Speed > me.BestTurnSpeed * My(me).FlareOverSpeed && My(me).EarlyOver > 0f) _over = true; }
            else if (planned && Role.Bait && Drag(w, me, out desired, ref speed)) maxG = 6f;
            else if (_team && w.Airfield == null && Leaves(w, me, target, out Vector3 toHelp)) { desired = toHelp; speed = 1000f; burner = true; maxG = 7f; }
            else if (target != null && Vector3.Distance(me.Position, target.Position) < commit && (!planned || !Role.CommitFromBehind || InTheirRear(me, target)))
            {
                desired = Fight(w, me, target, ref input, ref speed, ref burner, ref maxG);
                if (w.Airfield != null && !Attacking(w, me)) RunDown(w, me, target, ref desired, ref speed, ref burner, ref maxG);
                _gunOn = input.FireGun ? _gunOn + dt : 0f;
                if (_gunOn < Level.GunDelay) input.FireGun = false;
            }
            else if (strikes) desired = Strike(w, me, dt, ref input, ref speed, ref burner, ref maxG);
            else
            {
                _lastChance = -1f; _extendUntil = 0f; cruising = true;
                maxG = 4f;
                if (me.LeaderId >= 0) desired = Formation.Fly(w, me, out speed);
                else if (planned) desired = Approach(w, me, target, ref speed, ref burner);
                else if (w.Airfield != null) desired = Guard(w, me, target, ref speed, ref burner);
                else desired = Advance(w, me, target);
                if (me.LeaderId >= 0) burner = true;
            }

            TeamShoot(w, me, target, ref input);
            maxG = Math.Min(maxG, Level.MaxG); // before the safety below: near the ground every bot pulls all it has
            if (SetTurn != 0 && me.Incoming == null)
            {
                desired = SimMath.Yaw(SimMath.SafeNormalize(SimMath.Flat(me.Velocity), me.Forward), SetTurn * MathF.PI * 0.5f);
                maxG = 9f;
            }
            if (Dodging = AvoidCollision(w, me, ref desired)) { maxG = 9f; _brake = false; if (Cfg.Now.DodgeOver) _over = !me.Body.InStall; }
            if (!_diving) desired = Autopilot.ApplySafety(w, me, desired, ref maxG, KeepsShot(w, me, target) ? Cfg.Now.BotShotSlow : Cfg.Now.SlowLevelShare);
            bool grounding = _diving;
            if (!_diving && _ground.Check(w, me, ref desired, maxG)) { grounding = true; speed = 1000f; burner = true; maxG = me.Body.Fbw.MaxG; _deep = _limiterOff = _brake = false; _over = Cfg.Now.GroundOver || Cfg.Now.GroundSpare && me.Speed > me.BestTurnSpeed * Cfg.Now.GroundSpareSpeed; }
            // Past WorkAlpha only to bring the gun on, and only with speed to spend.
            Autopilot.Steer(me, desired, ref input, maxG, _deep && me.Speed > me.BestTurnSpeed * Cfg.Now.BotDeepFloor, _fine && Cfg.Now.ShotGain > 0f);
            _fine = false;
            // A radius fighter's first one-circle turn: full stick with the limiter off, while there is speed to spend.
            if (_limiterOff && !me.Body.InStall && input.Pitch > 0.7f && me.Speed > me.BestTurnSpeed * Cfg.Now.BotLimiterFloor)
            {
                input.OverPull = true;
                input.Pitch = 1f;
            }
            _limiterOff = false;
            // Cashing in, as a player does: limiter off once the gun is nearly on, with this much speed left.
            if (Gates && !Dodging && !grounding && Cfg.Now.CashRange > 0f && me.Speed > me.BestTurnSpeed * Cfg.Now.CashFloor && target != null && GunNearlyOn(me, target)) _over = true;
            if (_over && !me.Body.InStall && input.Pitch > 0.85f)
            {
                // Limiter off, no deeper than a little short of the alpha limit: past it the wing lets go.
                float centred = me.Body.HoldG(), most = Autopilot.LiftG(me, me.Body.Fbw.MaxAlpha * JetSense.OverShare);
                input.OverPull = true;
                input.Pitch = MathF.Pow(SimMath.Clamp((most - centred) / Math.Max(me.Body.Fbw.MaxG - centred, 0.5f), 0.05f, 1f), 1f / Math.Max(me.Body.Fbw.StickExpo, 0.1f));
            }
            _over = false;
            if (Cfg.DarkPays > 0f && _dark >= Cfg.DarkStop) input.OverPull = false;
            // A player's full pull, caught at a gate; the limiter off goes past it and leads to the radius gate. Getting out of the way of the ground or a jet stays the hardest pull.
            if (Gates) input.HoldTurn = !Dodging && !grounding && !me.Body.InStall;
            bool brake = _brake || !_diving && me.Incoming == null && Arriving(me, target); _brake = false;
            _dark = Blackout.Step(_dark, me.LoadFactor, me.Body.Fbw, dt);
            // In a SAM site's reach, or about to be, run for the room that is left: on the burner until a missile is on the way.
            if (Autopilot.SamPush(w, me, out _) >= 1f || me.SamTime > 0f && SamSites.Haven(w, w.Time + SimConfig.SamWarn, out _))
                Autopilot.HoldSpeed(me, Math.Max(speed, SimConfig.CruiseSpeed * 1.5f), ref input, !_evading);
            else
            {
                bool power = Autopilot.NeedsPower(w, me);
                bool hot = Hot(me, target), cold = _evading && !(hot && Cfg.Now.HotEvade > 0f); // RateFight.cs
                if (hot) { burner = true; speed = Math.Max(speed, me.BestTurnSpeed * Cfg.Now.HotSpeed); }
                if (cold) burner = false; // whatever the fight, the plan or the formation wanted
                if (power) { burner = true; speed = Math.Max(speed, me.BestTurnSpeed); }
                // Cruise power is still too much to keep station or hold a cruise with, and nothing but the speed brake is less: tap it.
                if ((brake || cruising && me.Speed > speed + SimConfig.BotBrakeOver) && !power && !_evading) input.Throttle = AllTheCircles.Sim.Flight.PilotInput.SlowDown;
                else Autopilot.HoldSpeed(me, speed, ref input, burner && Style.Burner && !(My(me).ColdMerge > 0f && ColdPass(w, me)) && !(Style.Tactics && !hot && (target != null && LiningUp(target, me) || _team && Cfg.Now.TeamCool && AnyLiningUp(w, me))));
                if (Gates && !power && Cfg.Now.GateCool > 0f && input.HoldTurn && !input.OverPull && input.Pitch >= 0.95f && me.Speed > me.Body.GateTurn.Speed * Cfg.Now.GateCool) input.Throttle = Math.Min(input.Throttle, 0f);
                // Straight to dry power the engine takes 1.6 s to put the flame out; right off the throttle, half a second.
                if (cold && !power && me.Body.Burner) input.Throttle = Math.Min(input.Throttle, 0f);
            }
        }

        // ---------------------------------------------------------------- survival

        /// <summary>BOT_GATES=1: full pulls are caught at a player's gates (PullGate), in the look ahead too, and the limiter comes off for a shot by the Cash numbers.</summary>
        public static readonly bool Gates = Environment.GetEnvironmentVariable("BOT_GATES") == "1";
        private bool GunNearlyOn(Aircraft me, Aircraft target) =>
            Vector3.Distance(me.Position, target.Position) < Cfg.Now.CashRange && SimMath.Angle(me.Forward, Lead(me, target, out _)) < Cfg.Now.CashAngle * SimMath.Deg2Rad;

        /// <summary>
        /// The gun is nearly on and there is height to fall through: worth going slower for than the levelling off allows, which
        /// else rolls the nose off a shot a second or two away (owner, 2026-12-30).
        /// </summary>
        private bool KeepsShot(World w, Aircraft me, Aircraft target) =>
            Style.Tactics && target != null && Vector3.Distance(me.Position, target.Position) < Cfg.Now.BotShotSlowRange
            && SimMath.Angle(me.Forward, Lead(me, target, out _)) < Cfg.Now.BotShotSlowCone * SimMath.Deg2Rad
            && Autopilot.Room(w, me) > Cfg.Now.BotVerticalFloor;

        /// <summary>
        /// An enemy with a missile left is behind us with its nose nearly on us: the burner now is heat, and heat is a faster lock for it
        /// (a few seconds of it are a lock tone by themselves), so a pilot who sees it stays on dry power.
        /// </summary>
        private bool LiningUp(Aircraft enemy, Aircraft me)
        {
            Vector3 to = me.Position - enemy.Position;
            if (My(me).ColdAll > 0f) return (enemy.Missiles > 0 || Cfg.StoresSecret > 0f) && to.Length() < My(me).ColdRange && SimMath.Angle(enemy.Forward, to) < My(me).ColdCone * SimMath.Deg2Rad
                && SimMath.Angle(enemy.Forward, me.Forward) < (WeaponDefs.Lock.NoAspect + My(me).ColdAll) * SimMath.Deg2Rad;
            return (enemy.Missiles > 0 || Cfg.StoresSecret > 0f) && (to.Length() < My(me).ColdRange || me.LockOnMe > My(me).ColdLock) && Vector3.Dot(me.Forward, to) > 0f
                && SimMath.Angle(enemy.Forward, to) < My(me).ColdCone * SimMath.Deg2Rad;
        }

        /// <summary>Nose to nose with an enemy on the way in to a pass, and fast enough: cold, its seeker has no tone by the time it is there.</summary>
        private bool ColdPass(World w, Aircraft me)
        {
            var my = My(me);
            if (me.Speed < me.BestTurnSpeed * my.ColdMergeSpeed) return false;
            foreach (var id in me.KnownContacts)
            {
                var e = See(w, id);
                if (e == null || !e.Alive) continue;
                Vector3 to = e.Position - me.Position;
                if (to.Length() < my.ColdMerge && SimMath.Angle(me.Forward, to) < 0.6f && SimMath.Angle(e.Forward, -to) < 0.6f) return true;
            }
            return false;
        }

        /// <summary>
        /// Aim to miss: a jet on a collision course in the next <see cref="SimConfig.BotAvoidTime"/> (passing closer than
        /// <see cref="SimConfig.BotAvoidMiss"/> at the closest point) gets a full pull toward the side it would miss on,
        /// whatever else the bot wanted. Mid-airs kill both jets, so pressing a head-on gun pass to the last is a loss.
        /// </summary>
        private bool AvoidCollision(World w, Aircraft me, ref Vector3 desired)
        {
            if (SimConfig.CollisionScale <= 0f) return false;
            float soonest = Cfg.Now.BotAvoidTime;
            Vector3 push = Vector3.Zero;
            bool late = Cfg.Now.DodgeMiss > 0f;
            float room = w.FreeForAll ? Math.Max(Cfg.Now.DodgeMiss, Cfg.Now.AloneDodgeMiss) : Cfg.Now.DodgeMiss;
            float unsure = SimConfig.BotDodgeLate * _eyes.Delay, hand = Superhuman ? 0f : SimConfig.BotDodgeHand;
            room += unsure;
            foreach (var jet in w.Aircraft)
            {
                if (jet == me || !jet.Alive) continue;
                var o = _looks && Cfg.EyesDodge > 0f ? _eyes.Of(jet) : jet;
                if (o.Team == me.Team && Cfg.Now.TeamDodgeMiss > 0f && Dodge(me, o, Cfg.Now.TeamDodgeMiss, hand, ref soonest, out Vector3 way)) { push = way; continue; }
                if (late && o.Team != me.Team) { if (Dodge(me, o, room, hand, ref soonest, out Vector3 to)) push = to; continue; }
                Vector3 p = o.Position - me.Position, v = o.Velocity - me.Velocity;
                float vv = v.LengthSquared();
                if (vv < 1f || p.LengthSquared() > 1500f * 1500f) continue;
                float t = -Vector3.Dot(p, v) / vv; // seconds to the closest point
                bool ours = o.Team == me.Team;
                if (t <= 0f || t >= (ours && soonest == Cfg.Now.BotAvoidTime ? Cfg.Now.TeamAvoidTime : soonest)) continue;
                Vector3 miss = p + v * t; // where they'll be from us then
                if (miss.Length() > (ours ? Cfg.Now.TeamAvoidMiss : Cfg.Now.BotAvoidMiss + unsure)) continue;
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
        /// Whether to dodge an enemy now, and which way: both paths flown on with the turn each is in, and only if they really meet,
        /// at the last moment that still makes <paramref name="want"/> metres of room. Of pulling harder, letting go and rolling to
        /// pull away from it, the one that makes the most room.
        /// </summary>
        private static bool Dodge(Aircraft me, Aircraft o, float want, float hand, ref float soonest, out Vector3 to)
        {
            to = default;
            Vector3 p = o.Position - me.Position, v = o.Velocity - me.Velocity;
            if (p.LengthSquared() > 1500f * 1500f) return false;
            Vector3 mine = me.Acceleration, theirs = o.Acceleration;
            float room = Room(p, v, theirs - mine, 0f, default, out float when);
            if (room >= want || when >= soonest && soonest < Cfg.Now.BotAvoidTime) return false;
            const float RollLag = 0.35f, PullLag = 0.12f;
            float pull = Math.Min(Autopilot.LiftG(me, Cfg.Now.DodgeOver ? me.Body.Fbw.MaxAlpha * JetSense.OverShare : me.Body.WorkAlpha), me.Body.Fbw.MaxG) * SimMath.G;
            Vector3 lift = mine + new Vector3(0, SimMath.G, 0), away = -(p + v * when + (theirs - mine) * (0.5f * when * when));
            away -= Vector3.Dot(away, me.Forward) * me.Forward;
            away = away.LengthSquared() > 4f ? Vector3.Normalize(away) : SimMath.SafeNormalize(Vector3.Cross(SimMath.Up, me.Forward), me.Right);
            // What each way out does to our acceleration, and how long it takes to start.
            Vector3 harder = me.Up * pull - lift, letGo = -lift + new Vector3(0, SimMath.G, 0), roll = away * pull - lift;
            float early = Cfg.Now.DodgeEarly + hand; // could it still wait this long?
            // Only ways out on our side of it: theirs is the other one, and two jets that dodge the same way still meet.
            float Gets(Vector3 extra, float lag) => Vector3.Dot(extra, away) > 0f ? Room(p, v, theirs - mine, lag + early, extra, out _) : 0f;
            float a = Gets(harder, PullLag), b = Gets(letGo, PullLag), c = Gets(roll, RollLag);
            float best = Math.Max(a, Math.Max(b, c));
            if (best >= want) return false; // time yet
            soonest = when;
            if (best < room + 1f) best = c; // nothing helps by much: at least roll for it
            to = best == a ? me.Up : best == b ? new Vector3(0, 0.001f, 0) : away;
            return true;
        }

        /// <summary>The closest two jets come in the next seconds, theirs from ours, with an extra acceleration of ours from <paramref name="lag"/> on.</summary>
        private static float Room(Vector3 p, Vector3 v, Vector3 a, float lag, Vector3 extra, out float when)
        {
            float least = float.MaxValue; when = 0f;
            float close = -Vector3.Dot(p, v), end = close > 0f ? Math.Min(2f, close / Math.Max(v.LengthSquared(), 1f) * 1.5f + 0.1f) : 0.6f;
            const int Steps = 24;
            for (int i = 0; i <= Steps; i++)
            {
                float t = end * i / Steps, u = Math.Max(0f, t - lag);
                float d = (p + v * t + a * (0.5f * t * t) - extra * (0.5f * u * u)).LengthSquared();
                if (d < least) { least = d; when = t; }
            }
            return MathF.Sqrt(least);
        }

        /// <summary>
        /// The moment the pilot sees a missile, the burner goes off: heat feeds the missile's lock. It turns hard across it
        /// from <see cref="SimConfig.BotDefendTime"/> out, with a held burst of flares late. A Hard bot
        /// (<see cref="BotLevel.DefendsEarly"/>) turns from <see cref="SimConfig.BotBreakTime"/> or
        /// <see cref="SimConfig.BotBreakRange"/>, and holds the flares from when the missile's lock needs them
        /// (<see cref="FlaresDue"/>) until it is beaten. Between seeing it and turning, the bot fights on. If an enemy is close, the turn goes toward it, not away.
        /// </summary>
        private bool Defend(World w, Aircraft me, ref ControlInput input, out Vector3 desired, ref float speed)
        {
            desired = me.Forward;
            var my = My(me);
            var m = me.Incoming;
            if (_reactingTo != m.Id)
            {
                bool alert = _reactingTo >= 0; // already looking at another one
                _reactingTo = m.Id;
                _seesFlares = Level.FlareChance >= 1f || _rng.Chance(Level.FlareChance);
                bool ready = me.LockOnMe >= my.AlertLock; // the bar on the HUD is up: finger on the button, eyes on them
                float reaction = ready ? _rng.Range(0.25f, 0.5f) : _rng.Range(0.2f, 0.8f);
                if (_rng.Chance(SimMath.Lerp(0.35f, 0.1f, Skill) * Level.LooksAway) && !ready) reaction = _rng.Range(1.5f, 4f); // looking the other way
                if (!alert) _noticeAt = w.Time + reaction;
                Vector3 bearing = SimMath.SafeNormalize(SimMath.Flat(m.Position - me.Position), me.Forward);
                _breakSide = Vector3.Dot(SimMath.Yaw(bearing, MathF.PI * 0.5f), me.Forward) > 0f ? 1f : -1f; // the beam nearer the nose
                var near = PickTarget(w, me);
                if (near != null && Vector3.Distance(near.Position, me.Position) < 3000f)
                    _breakSide = Vector3.Dot(SimMath.Yaw(bearing, MathF.PI * 0.5f), near.Position - me.Position) > 0f ? 1f : -1f; // the beam toward them
            }
            // The flare button. Hard: from when the missile's lock needs it, once the bot has looked. The others: held through a
            // short window late in the shot, as the warning shows it, with no reaction delay, since the HUD calls it.
            var fl = WeaponDefs.Flare;
            bool seen = w.Time >= _noticeAt;
            bool press = Level.DefendsEarly ? seen && FlaresDue(me) : me.IncomingTime < fl.BotFirst && me.IncomingTime > fl.BotLast;
            input.Flares = _seesFlares && press && me.Flares > 0;
            if (!seen && _preHeld && my.PreHold > 0f && me.Flares > 0) input.Flares = true; // the finger was on it
            if (!seen) return false;
            _evading = true; _preHeld = false;
            float t = me.IncomingTime;
            Vector3 toMissile = m.Position - me.Position;
            // Just launched, a missile hardly closes and its time reads far too long: near enough, it counts as on its way.
            bool breaks = Level.DefendsEarly && (t <= my.BreakTime || toMissile.Length() <= my.BreakRange);
            if (t > my.DefendTime && !breaks) return false;
            // Flares enough for this one, and a turn already hard across it: the fight goes on.
            float fightOn = my.FightOnSam >= 0f && m.ShooterId == SamSites.ShooterId ? my.FightOnSam : my.FightOn;
            if (fightOn > 0f && Eyes.Read(m.Lock, m.Id, 1, Cfg.Now) * fightOn < FlareDrain(t, toMissile.Length(), me.Flares / 2) * Math.Min(World.FlarePull(me), 1f)) return false; // at the pull it has now

            speed = me.BestTurnSpeed * my.BreakSpeed; // the best turn, on dry power
            Vector3 from = SimMath.SafeNormalize(SimMath.Flat(toMissile), me.Forward);
            Vector3 beam = SimMath.Yaw(from, _breakSide * MathF.PI * 0.5f);
            Vector3 way = t < my.LateTime ? SimMath.SafeNormalize(from * my.LateNose + beam, beam) : my.BreakNose == 0f ? beam : SimMath.SafeNormalize(from * my.BreakNose + beam, beam); // at the end, break across its nose
            desired = SimMath.SafeNormalize(way + new Vector3(0, my.BreakUp, 0), me.Forward);
            if (input.Flares && Level.DefendsEarly && my.FlareOver > 0f)
            {
                // Flares do little on a jet that has rolled out on the beam: it keeps turning, and pulls all it has at the end.
                if (SimMath.Angle(me.Forward, desired) < 1f) desired = SimMath.SafeNormalize(SimMath.Yaw(SimMath.SafeNormalize(SimMath.Flat(me.Forward), me.Forward), _breakSide * 1.4f) + new Vector3(0, my.BreakUp, 0), me.Forward);
                if (t < my.FlareOver && me.Speed > me.BestTurnSpeed * my.FlareOverSpeed) _over = true;
            }
            if (t < my.QuickTime)
            {
                // No time to roll: pull now, the way the wings already lie, so far as that is across its path to us.
                Vector3 sight = SimMath.SafeNormalize(toMissile, me.Forward);
                Vector3 across = me.Up - Vector3.Dot(me.Up, sight) * sight;
                if (across.Length() > 0.5f) desired = SimMath.SafeNormalize(me.Forward + me.Up * 2f, me.Forward);
            }
            if (Style.Guns) // a snap shot if the break swings the nose across someone
            {
                var tg = PickTarget(w, me);
                if (tg != null && Vector3.Distance(tg.Position, me.Position) < Math.Min(Cfg.Now.SnapRange, WeaponDefs.Gun.FarRange)
                    && SimMath.Angle(me.Forward, Lead(me, tg, out _)) < my.SnapCone * SimMath.Deg2Rad) input.FireGun = true;
            }
            return true;
        }

        /// <summary>
        /// Hard bots: time to hold the flare button: a missile's lock (the bar a player sees) is nearly as much as the flares can still
        /// take off it, with a margin (Arms.FlareMargin) to spare, or it is <see cref="FlareDef.BotFirst"/> away. Then
        /// until that missile is beaten or gone.
        /// </summary>
        private bool FlaresDue(Aircraft me)
        {
            foreach (var m in me.AllIncoming)
                if (m.Id == _flaringAt && (Vector3.Distance(m.Position, me.Position) < My(me).FlareHold || m.TimeToImpact(me) < 90f)) return true;
            _flaringAt = -1;
            var my = My(me);
            foreach (var m in me.AllIncoming)
            {
                float t = Eyes.Read(m.TimeToImpact(me), m.Id, 0, Cfg.Now), d = Vector3.Distance(m.Position, me.Position), bar = Eyes.Read(m.Lock, m.Id, 1, Cfg.Now);
                bool due = t < my.FlareFirst || d < my.FlareClose && m.Age < 1.5f;
                if (!due && d < my.FlareFar)
                {
                    float fed = WeaponDefs.Lock.HeatFeed * (me.Heat - 1f) * t; // what our heat adds on the way
                    due = FlareDrain(t, d, 1000, (int)m.Burst) < (bar + fed) * my.FlareMargin * my.FlareSooner;
                }
                if (due) { _flaringAt = m.Id; return true; }
            }
            return false;
        }

        /// <summary>The lock a held flare button takes off a missile this many seconds and metres away, by the time it arrives.</summary>
        private static float FlareDrain(float time, float distance, int pairs = 1000, int burning = 0)
        {
            var k = WeaponDefs.Lock;
            float every = WeaponDefs.Flare.Interval + SimConfig.Dt; // the button's pairs come a tick late
            float sum = 0f, stack = MathF.Pow(k.FlareBurst, burning);
            for (float t = time; t > 0f && pairs-- > 0; t -= every)
            {
                sum += World.FlareChunk(distance * t / time, stack);
                stack *= k.FlareBurst;
            }
            return sum;
        }

        // ---------------------------------------------------------------- missiles

        /// <summary>This jet's own missile and defence numbers.</summary>
        private static Arms My(Aircraft me) => me.Type == AircraftType.RateJet ? Cfg.Now.Rate : Cfg.Now.Radius;

        private int _seenFlare = -1, _flareFoe = -1, _flaresUsed;
        private float _lastShot = -100f;

        /// <summary>
        /// Counts the flares the enemy burns in sight of us, as a player can: they start with a known load. What it dropped unseen
        /// it is still believed to have.
        /// </summary>
        private void WatchFlares(World w, Aircraft me, Aircraft t)
        {
            if (_flareFoe != t.Id) { _flareFoe = t.Id; _flaresUsed = 0; }
            int newest = _seenFlare;
            bool seen = me.KnownContacts.Contains(t.Id);
            foreach (var f in w.Flares)
            {
                if (f.OwnerId != t.Id) continue;
                if (seen && f.Id > _seenFlare) { _flaresUsed++; newest = Math.Max(newest, f.Id); }
            }
            _seenFlare = newest;
        }

        /// <summary>
        /// Whether a missile now is worth one of the four: lock enough, near enough, room after the last one, and more lock than
        /// its target can flare off in the time it takes to get there; or so much lock that it must defend for a while whatever happens.
        /// </summary>
        private bool Worth(World w, Aircraft me, Aircraft t)
        {
            var my = My(me);
            float d = Vector3.Distance(me.Position, t.Position);
            if (me.Missiles <= Cfg.Now.EndCount && w.Time - _lastShot < Cfg.Now.EndLate) return LastShot(w, me, t, d);
            if (d < Cfg.Now.FireNear || SimMath.Angle(me.Forward, t.Position - me.Position) > Cfg.Now.FireNose * SimMath.Deg2Rad || t.Speed > t.BestTurnSpeed * Cfg.Now.FireFast) return false;
            if (Cfg.Now.FirePull > 0f && World.FlarePull(t) > Cfg.Now.FirePull) return false;
            if (Cfg.Now.ArmWait > 0f)
            {   // a missile that gets there before its fuse is live (MissileDef.ArmTime) flies past
                float vca = Vector3.Dot(me.Velocity - t.Velocity, t.Position - me.Position) / Math.Max(d, 1f);
                if ((-vca + MathF.Sqrt(Math.Max(vca * vca + 2f * MotorPush * d, 0f))) / MotorPush < Cfg.Now.ArmWait * WeaponDefs.Missile.ArmTime) return false;
            }
            if (Cfg.Now.FireTime > 0f)
            {
                float vcc = Vector3.Dot(me.Velocity - t.Velocity, t.Position - me.Position) / Math.Max(d, 1f), flies = (-vcc + MathF.Sqrt(Math.Max(vcc * vcc + 2f * MotorPush * d, 0f))) / MotorPush;
                if (flies > (Cfg.Now.FireTimeDry > 0f && t.Def.Flares - _flaresUsed <= Cfg.Now.FireTimeAt ? Cfg.Now.FireTimeDry : Cfg.Now.FireTime)) return false;
            }
            if (Cfg.Now.TurnShare > 0f && me.Lock < Cfg.Now.TurnShare * TurnedOff(me, t, d)) return false;
            if (d < my.PointBlank && me.Lock >= my.PointLock && SimMath.Angle(t.Forward, me.Position - t.Position) < my.PointNose * SimMath.Deg2Rad) return true;
            // Late, the SAM sites close in and flares are what keeps a jet alive among them: any missile that makes them burn some is worth it.
            bool loose = me.Missiles > my.Reserve || w.Time > my.LooseAfter;
            if (my.DryAt > 0f)
            {
                if (Dry(me, t)) return me.Lock >= my.DryLock && d <= my.FireFar;
                if (me.Missiles <= my.DryKeep) return false;
            }
            if (_pointing && Cfg.Now.PointFire > 0f && me.Lock >= Cfg.Now.PointFire) return true;
            if (_team && Cfg.Now.CoverLock > 0f && me.Lock >= Cfg.Now.CoverLock && NearMate(w, me) is { } covered && After(t, covered, Cfg.Now)) return true;
            float pile = _team && Cfg.Now.TeamPile != 1f && TeamMissilesOn(w, me, t) > MissilesOn(w, me, t) ? Cfg.Now.TeamPile : 1f;
            if (_team && Cfg.Now.VictimLock != 1f && !Duel(w, me, 2f) && Victim(w, me) != t.Id) pile *= Cfg.Now.VictimLock;
            if (Eyes.Read(me.Lock, t.Id, me.Missiles, Cfg.ShotBlur) < pile * (loose ? my.LooseLock : my.FireLock) || d > my.FireFar) return false;
            Vector3 dir = (t.Position - me.Position) / Math.Max(d, 1f);
            if (SimMath.Angle(t.Forward, dir) > my.FireAspect * SimMath.Deg2Rad) return false;
            if (my.SureShare <= 0f || loose) return true;
            // About how long it flies: the closing speed there is and what the motor adds.
            float vc = Vector3.Dot(me.Velocity - t.Velocity, dir);
            float time = (-vc + MathF.Sqrt(Math.Max(vc * vc + 2f * MotorPush * d, 0f))) / MotorPush;
            bool secret = Cfg.StoresSecret > 0f;
            int left = Math.Max(0, t.Def.Flares - (secret ? 0 : _flaresUsed));
            float off = FlareDrain(Math.Max(time - my.SureReact, 0f), d, left / 2);
            return me.Lock > off * my.SureShare || me.Lock >= my.DrawLock || SimMath.Angle(t.Forward, -dir) < my.DrawNose * SimMath.Deg2Rad;
        }

        /// <summary>The lock a missile at them would lose to their turn before it is there (World.PullTaken): only the g across its way counts.</summary>
        private static float TurnedOff(Aircraft me, Aircraft t, float d)
        {
            Vector3 dir = (t.Position - me.Position) / Math.Max(d, 1f), lift = t.Acceleration + new Vector3(0f, SimMath.G, 0f);
            float vc = Vector3.Dot(me.Velocity - t.Velocity, dir), time = (-vc + MathF.Sqrt(Math.Max(vc * vc + 2f * MotorPush * d, 0f))) / MotorPush;
            float now = (lift - dir * Vector3.Dot(lift, dir)).Length() / SimMath.G, most = Math.Min(10f, 10f * t.Speed * t.Speed / (t.BestTurnSpeed * t.BestTurnSpeed));
            return World.PullTaken(WeaponDefs.Lock.PullShare * SimMath.Lerp(now, Math.Max(now, most), Cfg.Now.TurnReady), t.Position.Y) * time;
        }

        /// <summary>Not too many in the air at it already, nor too soon after the last.</summary>
        private bool RoomFor(World w, Aircraft me, Aircraft t, bool ripple)
        {
            int flying = MissilesOn(w, me, t);
            return flying < Math.Max(ripple ? 2 : 1, My(me).InFlight + (Dry(me, t) ? (int)My(me).DryMore : 0)) && (flying == 0 || w.Time - _lastShot >= My(me).SalvoGap);
        }

        private const float MotorPush = 75f; // m/s², a missile's push less its drag while it burns

        private bool _preHeld; // the flare button was down for a launch to come
        /// <summary>The HUD shows an armed enemy's lock on us: near enough, a few flares are in the air before its missile is.</summary>
        private bool PreFlare(World w, Aircraft me)
        {
            var my = My(me);
            if (me.LockOnMe < my.PreLock || me.Incoming != null) return false;
            bool On(Aircraft t) { if (t == null || !t.Alive) return false; Vector3 to = me.Position - t.Position; return to.Length() <= my.PreRange && SimMath.Angle(t.Forward, to) <= my.PreCone * SimMath.Deg2Rad && (my.PreNose >= 180f || SimMath.Angle(me.Forward, -to) <= my.PreNose * SimMath.Deg2Rad); }
            bool on = On(PickTarget(w, me));
            if (!on && my.PreAny > 0f) foreach (var id in me.KnownContacts) if (On(See(w, id))) { on = true; break; }
            if (!on) return false;
            int burning = 0;
            foreach (var f in w.Flares) if (f.OwnerId == me.Id) burning++;
            return burning < 2f * my.PreKeep;
        }

        // ---------------------------------------------------------------- fighting

        private Aircraft PickTarget(World w, Aircraft me)
        {
            Aircraft best = null;
            float bestScore = float.MaxValue;
            foreach (var id in me.KnownContacts)
            {
                var t = See(w, id);
                if (t == null || !t.Alive) continue;
                float score = Vector3.Distance(me.Position, t.Position);
                score *= 1f + 0.5f * SimMath.Angle(me.Forward, t.Position - me.Position) / MathF.PI;
                if (t.Speed < t.BestTurnSpeed * 0.8f) score *= 0.8f; // easy meat
                if (id == me.LockTargetId) score *= 0.75f;
                if (_team) score *= TeamWorth(w, me, t);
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

        /// <summary>The height to come in at: theirs at the pass, as they climb or dive now (OwnMatchLead of it), and OwnMatchOver over that (OwnMatchOverDive at one that dives, by PassDive).</summary>
        private static float MatchHeight(Aircraft foe, float d, float closing) => foe.Altitude + (Cfg.Now.PassDive != 0f && foe.Velocity.Y < -Cfg.Now.PassDive ? Cfg.Now.OwnMatchOverDive : Cfg.Now.OwnMatchOver) + Cfg.Now.OwnMatchLead * foe.Velocity.Y * d / Math.Max(closing, 1f);

        private Vector3 Fight(World w, Aircraft me, Aircraft target, ref ControlInput input, ref float speed, ref bool burner, ref float maxG)
        {
            Vector3 to = target.Position - me.Position;
            float d = to.Length();
            Vector3 dir = to / Math.Max(d, 1f);
            float closing = Vector3.Dot(me.Velocity - target.Velocity, dir);
            float offNose = SimMath.Angle(me.Forward, to);
            bool behind = Vector3.Dot(target.Forward, dir) > 0.4f;
            float best = me.BestTurnSpeed;
            if (Cfg.Now.HoldOut > 0f && HoldsOut(w, me, target, d, dir, ref speed, ref burner, ref maxG, out Vector3 outside)) return outside;
            if (_breaking && target.Id == _breakFoe) return BreakWay(me, dir, ref speed, ref burner, ref maxG);
            // What this jet has over that one (tactics only; the classic yardstick fights every jet the same).
            var edge = Style.Tactics ? Matchup.Of(me, target) : Matchup.Even;
            if (Style.Slash) edge = new Matchup(edge.Turn, edge.Speed, true, edge.Ripple);

            // Missile: a tone, a shot that can get there, and a moment's thought. With missiles to spare and the worse
            // turn, no thought and a second shot with the first still flying: spend them before the turning fight.
            var locked = See(w, me.LockTargetId);
            if (Style.Missiles && locked != null && w.ShotBlocker(me) == null && (me.LockInRange || Cfg.ShotHidden > 0f) && me.LockProgress >= Cfg.Now.FireTone && Worth(w, me, locked))
            {
                if (_fireAt <= 0f) { float think = _rng.Range(0.2f, 1f) * Level.MissileThink; _fireAt = w.Time + Math.Max(edge.Ripple ? 0f : think, Cfg.ShotLate); }
                if (w.Time >= _fireAt && !(_team && TeamMissilesOn(w, me, locked) >= Cfg.Now.TeamShots + (Dry(me, locked) ? (int)My(me).DryMore : 0)) && RoomFor(w, me, locked, edge.Ripple) && !MateJustShot(w, me, locked)) { input.FireMissile = true; _fireAt = 0f; _lastShot = w.Time; }
            }
            else _fireAt = 0f;

            // Guns: point the nose at the lead and fire when it's there.
            Vector3 lead = Lead(me, target, out float tof);
            if (Style.Guns && d < Math.Min(Cfg.Now.GunRange, WeaponDefs.Gun.FarRange) && SimMath.Angle(me.Forward, lead) < Level.GunCone * SimMath.Lerp(1.6f, 0.9f, Skill) * SimMath.Deg2Rad
                && !(Cfg.Now.BotNoHeadOn > 0f && SimMath.Angle(target.Forward, -dir) < Cfg.Now.BotNoHeadOn * SimMath.Deg2Rad))
                input.FireGun = true;

            // Stalemate: no shot for a while in a turning fight. With missiles left, run out at full power to get room and
            // speed back, then turn in again: a chasing enemy shows its nose, one that stays shows a fresh merge. With tactics
            // a bot with only its gun does it too (a fresh merge is a fresh gun pass; circling ends only when the SAM sites
            // close in), but not while the enemy's nose is anywhere near it: running then hands them a shot up the tailpipe.
            // Only if the stalemate drags on well past its patience does it go anyway.
            // With tactics, a fight where either jet nearly has its gun on the other is still going somewhere.
            bool nearShot = Style.Tactics && d < Cfg.Now.SnapRange && (SimMath.Angle(me.Forward, lead) < Cfg.Now.BotNearShot * SimMath.Deg2Rad
                || SimMath.Angle(target.Forward, Gunnery.Aim(target, me, out _)) < Cfg.Now.BotNearShot * SimMath.Deg2Rad);
            if (_lastChance < 0f || nearShot || input.FireGun || input.FireMissile || (me.LockProgress >= 1f && me.LockInRange)) _lastChance = w.Time;
            bool slashOut = edge.Slash && SlashDone(me, target, d, closing, nearShot || input.FireGun || input.FireMissile);
            if (edge.Slash && me.KnownContacts.Contains(target.Id)) { _tally = target; _tallySeen = w.Time; }
            if (!Cfg.Now.PlanLeaves) _extendUntil = 0f;
            if (_extendUntil > w.Time)
            {
                // A slashing run is over at its range, or once it stops opening the range: chased, it only shows them its tail.
                bool runDone = _slashRun && w.Time - (_extendUntil - Cfg.Now.ExtendTime) > Cfg.Now.BotSlashRunMin && closing > 0f;
                if (runDone || d > (_slashRun ? Cfg.Now.ExtendRange : Cfg.Now.BotExtendRunRange)) _extendUntil = 0f;
                else
                {
                    _lastChance = w.Time; Extending = true;
                    speed = 1000f; burner = !Style.DryRun; maxG = Math.Min(maxG, _slashRun ? 4f : Cfg.Now.BotExtendG);
                    bool low = Autopilot.Room(w, me) < 1500f;
                    float climb = low ? 0.25f : 0.08f; // low: get away from the ground too
                    Vector3 run;
                    if (_slashRun)
                    {
                        run = SlashRun(me, to, Cfg.Now.BotSlashRunAngle);
                        climb = Math.Max(climb, Cfg.Now.BotSlashClimb); // a zoom: the speed goes into height, kept for the next pass
                    }
                    else
                    {
                        // A stalemate run (#155). Straight away and level it is the run as it always was: the heading m long,
                        // so the climb share above is next to nothing. Otherwise a unit heading, with the run's own climb or dive.
                        if (Cfg.Now.BotExtendRunAngle >= 180f && Cfg.Now.BotExtendPitch == 0f) run = SimMath.Flat(-to);
                        else
                        {
                            run = Cfg.Now.BotExtendRunAngle >= 180f ? SimMath.SafeNormalize(SimMath.Flat(-to), -me.Forward) : SlashRun(me, to, Cfg.Now.BotExtendRunAngle);
                            climb = low ? Math.Max(Cfg.Now.BotExtendPitch, 0.25f) : Cfg.Now.BotExtendPitch;
                        }
                        if (d < Cfg.Now.BotExtendDryRange) burner = false; // no plume for their seeker until out of its reach
                    }
                    return SimMath.SafeNormalize(run + new Vector3(0, climb, 0), me.Forward);
                }
            }
            else if (slashOut || (Style.Missiles && me.Missiles > 0 || Style.Tactics && Style.Guns) && w.Time - _lastChance > Patience && d < Cfg.Now.ExtendRange * 0.6f
                     && (!Style.Tactics || w.Time - _lastChance > Patience * Cfg.Now.BotExtendWait
                         || SimMath.Angle(target.Forward, -to) > Cfg.Now.BotExtendAngle * SimMath.Deg2Rad))
            {
                _extendUntil = w.Time + Cfg.Now.ExtendTime;
                _slashRun = slashOut;
                _slashIn = false;
            }

            if (DodgeOther(w, me, target, lead, out Vector3 duck)) { maxG = me.Body.Fbw.MaxG; speed = best; burner = me.Speed < best; return duck; }
            if (_facing && target.Id == _faceFoe)
            {
                speed = 1000f; burner = true; maxG = me.Body.Fbw.MaxG; _deep = true; _over = me.Speed > best * Cfg.Now.FaceOver && _dark < Cfg.Now.DarkMost;
                Vector3 fwd = SimMath.SafeNormalize(me.Velocity, me.Forward), over = dir - fwd * Vector3.Dot(dir, fwd);
                over = SimMath.SafeNormalize(over.Length() < 0.1f ? me.Up - fwd * Vector3.Dot(me.Up, fwd) : over, me.Up);
                return SimMath.Angle(me.Forward, dir) > 1.2f ? SimMath.SafeNormalize(over + fwd * 0.3f, over) : dir;
            }
            if (_weaves && _mate != null)
            {
                speed = 1000f; burner = true; maxG = me.Body.Fbw.MaxG; _deep = true;
                return SimMath.SafeNormalize(_mate.Position + _mate.Velocity * Math.Min(Vector3.Distance(_mate.Position, me.Position) / 400f, 3f) - me.Position, me.Forward);
            }
            if (Cfg.Now.WingBack > 0f && Wing(w, me, target, out Vector3 wing, out float keep)) { speed = keep; burner = me.Speed < keep; maxG = me.Body.Fbw.MaxG; return wing; }
            if (Cfg.Now.FaceLock > 0f && Unlock(me, target, lead, d, dir))
            {
                speed = 1000f; burner = me.Speed < best; maxG = me.Body.Fbw.MaxG; _deep = true; _over = me.Speed > best * Cfg.Now.FaceLockOver && _dark < Cfg.Now.DarkMost;
                Vector3 fwd = SimMath.SafeNormalize(me.Velocity, me.Forward), swing = -target.Forward - fwd * Vector3.Dot(-target.Forward, fwd); // the shortest way to nose against nose
                swing = SimMath.SafeNormalize(swing.Length() < 0.1f ? dir - fwd * Vector3.Dot(dir, fwd) : swing, me.Up);
                return SimMath.SafeNormalize(swing + fwd * 0.3f, swing);
            }
            if (PairMove(w, me, target, d, dir, out Vector3 paired, out bool soft, out bool cold)) { speed = 1000f; burner = !cold; maxG = soft ? 5f : me.Body.Fbw.MaxG; return paired; }
            if (TurnBack(w, me, target, d, dir, closing, offNose, ref speed, ref burner, ref maxG, out Vector3 back)) return back;
            if (Cfg.Now.SideRange > 0f && SideBreak(w, me, target, lead, out Vector3 broke)) { speed = best * Cfg.Now.SideSpeed; burner = me.Speed < speed; maxG = me.Body.Fbw.MaxG; return broke; }
            if (Cfg.Now.OutSlow > 0f && Out(w, me, target, d, dir, out Vector3 leave)) { speed = 1000f; burner = true; maxG = 2.5f; return leave; }
            if (Cfg.Now.RunFast > 0f && RunOut(w, me, target, d, dir, out Vector3 run1)) { speed = 1000f; burner = true; maxG = Cfg.Now.RunPull; return run1; }
            if (Cfg.Now.SlipFrom > 0f || Cfg.Now.ZoomAt > 0f || Cfg.Now.DenyOff > 0f)
            {
                float most = 1f;
                if (RateFight(w, me, target, d, dir, ref most, out Vector3 own1)) { speed = 1000f; burner = true; maxG = most; return own1; }
            }
            if (Cfg.Now.InWide > 0f && Aside(me, target, d, dir, out Vector3 aside)) { speed = 1000f; burner = me.Speed < best; maxG = me.Body.Fbw.MaxG; return aside; }
            if (Cfg.Now.PointFrom > 0f && Point(w, me, target, lead, d, dir, out Vector3 point))
            {
                speed = 1000f; burner = true; maxG = me.Body.Fbw.MaxG; _over = SimMath.Angle(me.Forward, point) > 0.03f; _deep = true;
                return point;
            }
            if (Cfg.Now.WheelBack > 0f && Wheel(w, me, target, d, dir, out Vector3 round))
            {
                speed = best * Cfg.Now.WheelSpeed; burner = me.Speed < speed; maxG = me.Body.Fbw.MaxG;
                return round;
            }
            if (Cfg.Now.CutFrom > 0f && Cut(w, me, target, d, dir, out Vector3 across))
            {
                speed = 1000f; burner = true; maxG = me.Body.Fbw.MaxG;
                if (Cfg.Now.CutOver > 0f && me.Speed > best * Cfg.Now.CutFloor && _dark < Cfg.Now.DarkMost && SimMath.Angle(me.Forward, across) > Cfg.Now.CutOver * SimMath.Deg2Rad) _over = true;
                return across;
            }
            if (Cfg.Now.NoseFor > 0f && NoseOn(w, me, target, d, dir, closing, best, out Vector3 first))
            {
                speed = 1000f; burner = true; maxG = me.Body.Fbw.MaxG; _deep = true; _over = Cfg.Now.NoseOver > 0f && me.Speed > best * Cfg.Now.NoseFloor && _dark < Cfg.Now.DarkMost;
                return first;
            }
            if (Cfg.Now.LeadTime > 0f && LeadTurn(w, me, target, d, dir, closing, out Vector3 led))
            {
                speed = 1000f; burner = true; maxG = me.Body.Fbw.MaxG;
                if (_leadTurnAt >= 0f && Cfg.Now.LeadOver > 0f && me.Speed > best * Cfg.Now.LeadOver && _dark < Cfg.Now.DarkMost) _over = true;
                return led;
            }
            if (Cfg.Now.OwnMatch > 0f && !_team && me.Type != target.Type && d < Cfg.Now.OwnMatch && d > Cfg.Now.PassFrom && closing > me.Speed && MathF.Abs(MatchHeight(target, d, closing) - me.Altitude) > 200f)
            {
                speed = best * Cfg.Now.OwnMatchSpeed; burner = me.Speed < speed; maxG = 7f;
                return Autopilot.HoldAltitude(w, me, dir, MatchHeight(target, d, closing));
            }
            if (Cfg.Now.OwnMatchTeam > 0f && _team && me.Type != target.Type && d < Cfg.Now.OwnMatchTeam && d > Cfg.Now.PassFrom && closing > me.Speed)
            {
                float height = target.Altitude + Cfg.Now.OwnMatchTeamOver + (NearMate(w, me) is { } first1 && first1.Id < me.Id ? Cfg.Now.OwnMatchTeamStep : 0f);
                if (MathF.Abs(height - me.Altitude) > 200f) { speed = best * 1.7f; burner = me.Speed < speed; maxG = 7f; return Autopilot.HoldAltitude(w, me, dir, height); }
            }
            if (Cfg.Now.MergeFrom > 0f && _ahead.Merge(w, me, target, Cfg.Now, out Vector3 turn, out bool pulls, out bool holds))
            {
                if (Cfg.Now.MergeOver > 0f && pulls && _ahead.OneCircle && me.Speed > best * Cfg.Now.MergeOver)
                {
                    speed = 1000f; burner = true; maxG = me.Body.Fbw.MaxG; _over = _deep = true;
                    Vector3 on = SimMath.SafeNormalize(me.Velocity, me.Forward);
                    return SimMath.SafeNormalize(turn + on * 0.3f, turn);
                }
                bool slow = Cfg.Now.MergeArrive > 0f && !_ahead.Turning && me.Speed > best * Cfg.Now.MergeArrive;
                if (Cfg.Now.MergeSoft > 0f)
                {
                    _ahead.Guide = turn; Vector3 way = Foreseen(w, me, target, lead, d, dir, ref input, ref speed, ref burner, ref maxG);
                    if (slow) { burner = false; _brake = true; }
                    return way;
                }
                if (slow) _brake = true;
                burner = holds || me.Speed < best * Cfg.Now.BurnBelow; speed = burner ? 1000f : best * 1.05f;
                maxG = holds ? Math.Max(1.2f, Autopilot.LiftG(me, EnergyAlpha(me))) : me.Body.Fbw.MaxG;
                Vector3 path = SimMath.SafeNormalize(me.Velocity, me.Forward);
                return pulls ? SimMath.SafeNormalize(turn + path * 0.3f, turn) : turn;
            }
            if (Cfg.Now.PassFromVary > 0f && _passAt < 0f && _passSoon == 0f) _passSoon = _rng.Range(-Cfg.Now.PassFromVary, Cfg.Now.PassFromVary); // the first pass
            if (Cfg.Now.PassShare < 1f && _passDraw < 0f) _passDraw = _rng.Value(); // wide or straight in, drawn once a fight
            if (Cfg.Now.PassAngle > 0f && _passDraw < Cfg.Now.PassShare && me.Speed > best * Cfg.Now.PassFast && closing > Cfg.Now.PassClose && d < Cfg.Now.PassFrom + _passSoon && (Cfg.Now.PassToTime > 0f ? d > closing * Cfg.Now.PassToTime : d > Cfg.Now.PassTo) && Wide(w, SimMath.Angle(target.Forward, -dir)))
            {
                if (Cfg.Now.PassSpeed > 0f) { speed = best * Cfg.Now.PassSpeed; burner = me.Speed < speed; }
                maxG = me.Body.Fbw.MaxG;
                Vector3 side = SimMath.SafeNormalize(Vector3.Cross(Vector3.UnitY, dir), me.Right);
                bool fresh = w.Time - _passAt > 5f;
                if (Cfg.Now.PassFromVary > 0f && w.Time - _passAt > 5f) _passSoon = _rng.Range(-Cfg.Now.PassFromVary, Cfg.Now.PassFromVary); // the next pass starts from another distance
                if (Cfg.Now.PassVary > 0f && w.Time - _passAt > 5f) _passTurn = _rng.Range(-Cfg.Now.PassVary, Cfg.Now.PassVary); // another angle each pass
                if (w.Time - _passAt > 5f) _passSide = Vector3.Dot(me.Velocity - target.Velocity, side) >= 0f ? 1f : -1f; // the side it is drifting to already
                if (Cfg.Now.PassOut != 0f && w.Time - _passAt > 5f && _team && OtherEnemy(w, me, target) is Aircraft second)
                    _passSide = (Vector3.Dot(second.Position - target.Position, side) >= 0f ? -1f : 1f) * MathF.Sign(Cfg.Now.PassOut);
                _passAt = w.Time;
                if (fresh) _passUp = Cfg.Now.PassDive != 0f && target.Velocity.Y < -Cfg.Now.PassDive ? Cfg.Now.PassUpDive : Cfg.Now.PassUp;
                Vector3 off = SimMath.SafeNormalize(side * _passSide + Vector3.UnitY * _passUp, side);
                float a = (Cfg.Now.PassAngle + _passTurn) * SimMath.Deg2Rad;
                return SimMath.SafeNormalize(dir * MathF.Cos(a) + off * MathF.Sin(a), dir);
            }
            if (Cfg.Now.GunsDPlan > 0f && GunsDefence(w, me, target, d, dir, lead, out Vector3 slip)) { maxG = me.Body.Fbw.MaxG; speed = best; burner = me.Speed < best * 0.8f; return slip; }
            if (d < Cfg.Now.PlanBehind && offNose < 1.57f && SimMath.Angle(target.Forward, -dir) > 1.57f || d < Cfg.Now.PlanRange && PlansNow(me, target, dir, offNose)) return Foreseen(w, me, target, lead, d, dir, ref input, ref speed, ref burner, ref maxG);

            bool ownCircle = Style.Tactics && Style.OwnCircle && (edge.Rate || edge.Tight);
            if (ownCircle && OwnCircle(w, me, target, edge, d, dir, closing, offNose, nearShot, ref speed, ref burner, ref maxG, out Vector3 own)) return own;

            // Energy: fight near the best turn speed. Burn to get there, or to run someone down.
            speed = best * 1.05f;
            burner = me.Speed < best * 0.95f || (behind && d > 1500f && closing < 40f);
            if (edge.Slash) { speed = best * Cfg.Now.BotSlashSpeed; burner = me.Speed < speed; } // keep the speed it fights with
            if (ownCircle && _firstPass < 0f && closing > 0f && offNose < 0.6f)
            {
                // On the way in: the speed of this jet's best 180, to spend in the first turn.
                speed = best * (edge.Tight ? Cfg.Now.BotTightArrive : Cfg.Now.BotRateArrive);
                burner = me.Speed < speed;
            }
            if (behind && d < 900f && closing > 60f) speed = target.Speed; // don't overshoot
            // Slow: the classic bot eases off, since a full pull only bleeds more. A tactics bot doesn't while it has the
            // height to dive for speed (Tactics may ease it by BotPullDepth, by default not at all): an eased pull loses the
            // race to point at the next merge. Low, a full pull at the stall can sink it into the ground.
            if (me.Speed < best * 0.8f && (!Style.Tactics || Autopilot.Room(w, me) < Cfg.Now.BotVerticalFloor))
                maxG = Math.Min(maxG, 5f);
            bool rateTurn = ownCircle && edge.Rate && _same > Cfg.Now.BotCircleSure && !nearShot;
            if (rateTurn)
            {
                // Two circles: the long turn goes to whoever keeps the speed.
                speed = best * Cfg.Now.BotRateHold;
                burner = me.Speed < speed;
                if (me.Speed < best * Cfg.Now.BotRateEase) maxG = Math.Min(maxG, Math.Max(1f, Autopilot.LiftG(me, EnergyAlpha(me))));
            }
            if (ownCircle && edge.Rate && me.Speed > best * 0.9f) maxG = me.Body.Fbw.MaxG;

            if (Style.Tactics && !(SimMath.Angle(me.Forward, lead) < Level.PressOn * SimMath.Deg2Rad) && Jink(w, me, target, d, dir, out Vector3 away)) { Jinking = true; maxG = Math.Max(maxG, 9f); return away; }

            var man = Situation(me, target, d, dir, lead, offNose);
            if (GunsDefence(w, me, target, d, dir, lead, out Vector3 dodge)) { maxG = me.Body.Fbw.MaxG; speed = best; burner = me.Speed < best * 0.8f; return dodge; }
            if (Unload(w, me, target, d, dir, man, ref speed, ref burner, ref maxG, out Vector3 dive)) return dive;

            Wobble(w);
            Vector3 aim = Style.Guns && d < 1600f ? lead : SimMath.SafeNormalize(to + target.Velocity * Math.Min(d / 600f, 4f), dir);
            // Keep height in the bank until it's time to spend it.
            float above = -to.Y, ground = SimMath.Flat(to).Length();
            if (above > 600f && ground > Math.Max(1800f, above)) aim = SimMath.SafeNormalize(SimMath.Flat(to), dir);
            else if (ownCircle && edge.Tight && _firstPass >= 0f && _same < 0f && d < 2500f && me.Speed > best * 0.4f && Vector3.Dot(target.Forward, dir) < 0.2f)
            {
                // One circle: spend the speed on angle. All the pull there is, and no nose low to win the speed back.
                speed = best;
                burner = me.Speed < speed;
                maxG = me.Body.Fbw.MaxG;
            }
            else if (Style.Tactics) aim = Tactics(w, me, target, aim, lead, d, closing, Style.Pull, ref speed, ref burner, ref maxG, ref _deep);
            // Too fast to turn inside them: trade speed for height while turning (a high yo-yo).
            else if (d < 3000f && offNose > 0.5f && me.Speed > best * 1.4f)
                aim = SimMath.SafeNormalize(dir + new Vector3(0, 0.8f, 0), dir);
            if (Style.PunishSlow && !nearShot && d > 1100f && target.Speed < Cfg.Now.BotPunishSlow * target.BestTurnSpeed
                && SimMath.Angle(target.Forward, -dir) < Cfg.Now.BotPunishCone * SimMath.Deg2Rad)
            {
                // It has sold its speed to point at us: don't meet that nose. Keep it on the beam, climb, keep our speed;
                // it has to dive to fly again, and then its nose is off us.
                Vector3 beam = SimMath.Flat(Vector3.Cross(Vector3.UnitY, dir));
                if (Vector3.Dot(beam, me.Forward) < 0f) beam = -beam;
                speed = 1000f; burner = true;
                return SimMath.SafeNormalize(SimMath.SafeNormalize(beam, me.Forward) + new Vector3(0f, Cfg.Now.BotPunishClimb, 0f), me.Forward);
            }
            if (Style.Circle != 0)
            {
                // At the pass (closing turns to opening, close in), choose once: two-circle turns toward the side the other
                // jet passed on (toward its tail), one-circle away from it. Held only until the nose is back within 90 deg.
                if (_prevClosing > 0f && closing <= 0f && d < 2000f) _circleSense = (Vector3.Dot(me.Right, dir) >= 0f ? 1f : -1f) * Style.Circle;
                _prevClosing = closing;
                if (_circleSense != 0f && (offNose < Cfg.Now.BotCircleRelease * SimMath.Deg2Rad || d > Cfg.Now.BotCircleRange)) _circleSense = 0f;
                if (_circleSense != 0f && !nearShot)
                {
                    float natural = Vector3.Dot(me.Right, aim) >= 0f ? 1f : -1f;
                    if (_circleSense != natural)
                        aim = SimMath.SafeNormalize(SimMath.Flat(me.Right) * _circleSense + new Vector3(0f, Math.Clamp(aim.Y, -0.5f, 0.5f), 0f), me.Forward);
                }
            }
            bool scissors = Scissors(target, d, closing, man, ref speed, ref burner);
            if (man != Man.None) aim = Maneuver(w, me, target, d, dir, aim, man, scissors || rateTurn, ref speed, ref burner, ref maxG);
            if (ownCircle && _way != 0f && Cfg.Now.HoldWay > 0.5f && !scissors && !nearShot && d < Cfg.Now.BotCircleRange && offNose > Cfg.Now.BotCircleHold * SimMath.Deg2Rad)
            {
                // Keep turning the way we are going round: a reversal costs the roll, the speed and the sight of them.
                Vector3 path = SimMath.SafeNormalize(SimMath.Flat(me.Velocity), me.Forward);
                Vector3 right = SimMath.SafeNormalize(SimMath.Flat(Vector3.Cross(Vector3.UnitY, me.Velocity)), me.Right);
                if ((Vector3.Dot(right, aim) >= 0f ? 1f : -1f) != _way)
                    aim = SimMath.SafeNormalize(SimMath.Yaw(path, _way * MathF.PI * 0.5f) + new Vector3(0f, Math.Clamp(aim.Y, -0.5f, 0.5f), 0f), me.Forward);
            }
            // Speed to spare: tilt the turn upward, where the slower jet can't follow.
            if (rateTurn && offNose > 1f && me.Speed > best * Cfg.Now.BotRateEase)
                aim = SimMath.SafeNormalize(aim + new Vector3(0f, Cfg.Now.BotRateZoom, 0f), aim);
            if (Style.RateFight)
            {
                bool shotNow = d < Cfg.Now.SnapRange && SimMath.Angle(me.Forward, lead) < Cfg.Now.BotShotCone * SimMath.Deg2Rad;
                if (me.Speed < best * Cfg.Now.BotRateFloor) _rebuild = true;
                else if (me.Speed > best * Cfg.Now.BotRateResume) _rebuild = false;
                if (_rebuild && !shotNow)
                {
                    // Out of speed: unload and run, a little nose low, on the burner, until it is back. Turning slow is their fight.
                    speed = 1000f; burner = true; maxG = Math.Min(maxG, 2.5f);
                    Vector3 run = SimMath.Flat(me.Forward) - Vector3.UnitY * (Autopilot.Room(w, me) > Cfg.Now.BotVerticalFloor ? 0.2f : 0f);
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

        private readonly Foresight _ahead = new Foresight();
        /// <summary>The move flown and when, for the Arena's counts (MoveCount.cs).</summary>
        public Foresight.Move Flown { get; private set; }
        public float FlownAt { get; private set; } = -1f;

        /// <summary>Flies the move that looks best a few seconds on (<see cref="Foresight"/>); with the gun nearly on, it only aims.</summary>
        private Vector3 Foreseen(World w, Aircraft me, Aircraft target, Vector3 lead, float d, Vector3 dir, ref ControlInput input, ref float speed, ref bool burner, ref float maxG)
        {
            Vector3 want = Chosen(w, me, target, lead, d, dir, ref input, ref speed, ref burner, ref maxG);
            var c = Cfg.Now;
            if (c.HighTime > 0f && d > c.HighNear && d < c.HighFar && SimMath.Angle(target.Forward, -dir) > 1.57f && SimMath.Angle(me.Forward, dir) < 1.57f
                && Vector3.Dot(me.Velocity - target.Velocity, dir) > Math.Max(c.CloseLeast, (d - c.HighAt) / c.HighTime))
            {
                _brake = me.Speed > me.BestTurnSpeed * c.HighSlow; burner = false; speed = me.BestTurnSpeed * c.HighSlow;
                return SimMath.SafeNormalize(want + new Vector3(0f, c.HighUp, 0f), want);
            }
            if (c.CloseTime <= 0f || d > c.CloseFar || me.Speed < me.BestTurnSpeed * c.CloseSlow || SimMath.Angle(target.Forward, -dir) < 1.57f || SimMath.Angle(me.Forward, dir) > 1.57f) return want;
            if (c.CloseAlong < 180f && SimMath.Angle(me.Velocity, target.Velocity) > c.CloseAlong * SimMath.Deg2Rad) return want;
            float closing = Vector3.Dot(me.Velocity - target.Velocity, dir);
            if (closing < Math.Max(c.CloseLeast, (d - c.CloseAt) / c.CloseTime)) return want;
            _brake = true; burner = false; speed = me.BestTurnSpeed * c.CloseSlow;
            return c.CloseUp == 0f || d < 250f ? want : SimMath.SafeNormalize(want + new Vector3(0f, c.CloseUp, 0f), want);
        }

        private Vector3 Chosen(World w, Aircraft me, Aircraft target, Vector3 lead, float d, Vector3 dir, ref ControlInput input, ref float speed, ref bool burner, ref float maxG)
        {
            var c = Cfg.Now;
            SeeOthers(w, me, target); _ahead.FoeFlares = Math.Max(0, target.Def.Flares - (Cfg.StoresSecret > 0f ? 0 : _flaresUsed));
            var mv = _ahead.Pick(w, me, target, c, _dark < c.DarkMost && !me.Body.InStall && Autopilot.Room(w, me) > c.OverRoom);
            if (c.PlanForce >= 0f && SimMath.Angle(target.Forward, -dir) > 1.57f) mv = (Foresight.Move)(int)c.PlanForce;
            Flown = mv; FlownAt = w.Time;
            Vector3 f = SimMath.SafeNormalize(me.Velocity, me.Forward);
            Foresight.Direct(mv, me.Position, me.Velocity, f, me.Speed, me.BestTurnSpeed, me.LoadFactor, target.Position, target.Velocity, target.Acceleration, target.Position - me.Position, c, me.Body.Fbw.MaxG,
                out Vector3 want, out bool pull, out float g, out burner);
            speed = burner ? 1000f : me.BestTurnSpeed * 1.05f;
            maxG = g < 0f ? Math.Max(1.2f, Autopilot.LiftG(me, EnergyAlpha(me))) : g;
            _over = Foresight.IsOver(mv); _brake = Foresight.Brakes(mv);
            bool shot = d < c.ShotRange && SimMath.Angle(me.Forward, lead) < c.PlanShot * SimMath.Deg2Rad
                && !(c.BotNoHeadOn > 0f && SimMath.Angle(target.Forward, -dir) < c.BotNoHeadOn * SimMath.Deg2Rad); // no shot there, so no aiming down their gun for it
            if (mv is Foresight.Move.Lead or Foresight.Move.OverLead or Foresight.Move.BrakeLead || shot)
            {
                Wobble(w);
                _deep = _fine = shot;
                Vector3 aim = d < 1600f ? AimAhead(w, lead, shot && c.ShotGain > 0f ? c.ShotAhead : -1f) : want;
                return SimMath.SafeNormalize(aim + me.Right * _aimYaw + me.Up * _aimPitch, aim);
            }
            if (Foresight.Spin(mv) != 0) want = Foresight.Rolled(me.Up, f, Foresight.Spin(mv), c);
            return pull ? SimMath.SafeNormalize(want + f * 0.3f, want) : want;
        }

        /// <summary>The wander of a pilot's aim, picked anew about once a second.</summary>
        private void Wobble(World w)
        {
            if (w.Time < _nextWobble) return;
            float wobble = Level.Wobble * SimMath.Lerp(3f, 0.5f, Skill) * SimMath.Deg2Rad;
            _nextWobble = w.Time + _rng.Range(0.4f, 1.2f);
            _aimYaw = _rng.Range(-wobble, wobble);
            _aimPitch = _rng.Range(-wobble, wobble);
        }

        /// <summary>
        /// Flying the circle this jet is good at (<see cref="BotStyle.OwnCircle"/>). It keeps track of the way round both jets
        /// turn, and after every pass answers the other jet's turn with its own circle: a rate fighter the same way round
        /// (two circles), a radius fighter the opposite way (one). Caught in the other kind between passes, it reverses once
        /// their nose is well off it. True when it flies the jet itself this tick, along
        /// <paramref name="desired"/>: a trapped rate fighter climbing out, or an early turn into the next pass.
        /// </summary>
        private bool OwnCircle(World w, Aircraft me, Aircraft target, Matchup edge, float d, Vector3 dir, float closing, float offNose, bool nearShot,
            ref float speed, ref bool burner, ref float maxG, out Vector3 desired)
        {
            desired = me.Forward;
            if (_circleFoe != target.Id)
            {
                // Someone else: a new fight, with its own first pass.
                _circleFoe = target.Id;
                _way = _same = _wrongFor = _trappedFor = 0f;
                _settleAt = _firstPass = _escapeUntil = -1f;
                _wasClosing = 1f;
            }
            float best = me.BestTurnSpeed;
            Vector3 path = SimMath.SafeNormalize(SimMath.Flat(me.Velocity), me.Forward);
            // A pilot who has just passed a jet knows where it is (as when slashing).
            _tally = target;
            if (me.KnownContacts.Contains(target.Id)) _tallySeen = w.Time;

            float theirs = Vector3.Cross(target.Velocity, target.Acceleration).Y, ours = Vector3.Cross(me.Velocity, me.Acceleration).Y; // > 0: turning right, seen from above
            const float Turning = 200f; // m²/s³: about 1 m/s² across the path, less is no turn to read
            if (_firstPass < 0f && _wasClosing > 0f && closing <= 0f && d < 1500f)
            {
                _firstPass = w.Time;
                _way = Vector3.Dot(Vector3.Cross(Vector3.UnitY, path), dir) >= 0f ? 1f : -1f;
                _settleAt = w.Time + _rng.Range(0f, Cfg.Now.BotCircleSettle);
            }
            else if (_firstPass >= 0f && _settleAt < 0f && _wasClosing > 0f && closing <= 0f && d < 1500f && w.Time - _firstPass > Cfg.Now.BotCircleAgain)
                _settleAt = w.Time + _rng.Range(0f, Cfg.Now.BotCircleSettle); // a later pass: both can choose again
            _wasClosing = closing;
            // In their kind of fight for a while, and their nose too far round to punish the roll: reverse into ours.
            bool wrong = _firstPass >= 0f && w.Time - _firstPass > Cfg.Now.BotCircleAgain && _same * (edge.Rate ? 1f : -1f) < -Cfg.Now.BotCircleSure;
            _wrongFor = wrong ? _wrongFor + SimConfig.Dt : 0f;
            if (_wrongFor > Cfg.Now.BotCircleSwitch && !nearShot && Math.Abs(theirs) > Turning
                && SimMath.Angle(target.Forward, -dir) > Cfg.Now.BotCircleSwitchNose * SimMath.Deg2Rad)
            {
                _way = Math.Sign(theirs) * (edge.Rate ? 1f : -1f);
                _wrongFor = 0f;
            }
            if (SetWay != 0 || SetTurn != 0) { _way = SetWay != 0 ? SetWay : SetTurn; _settleAt = -1f; }
            else if (_settleAt >= 0f && w.Time >= _settleAt && Math.Abs(theirs) > Turning)
            {
                _way = Math.Sign(theirs) * (edge.Rate ? 1f : -1f);
                _settleAt = -1f;
            }
            if (Math.Abs(theirs) > Turning && Math.Abs(ours) > Turning)
                _same += ((Math.Sign(theirs) == Math.Sign(ours) ? 1f : -1f) - _same) * SimConfig.Dt / Cfg.Now.BotCircleSense;
            _limiterOff = Level.LimiterOff && edge.Tight && _firstPass >= 0f && w.Time - _firstPass < Cfg.Now.BotLimiterOff && _same < 0f;

            if (edge.Rate)
            {
                // Slow in one small circle with their nose coming round behind us: that turn is theirs. Leave it upward, on thrust they lack.
                bool trapped = d < Cfg.Now.BotTrapRange && offNose > 1.2f && SimMath.Angle(target.Forward, -dir) < 0.8f
                    && me.Speed < best * 0.9f && target.Speed < me.Speed && _same > 2f * Cfg.Now.BotCircleSure;
                _trappedFor = trapped ? _trappedFor + SimConfig.Dt : 0f;
                if (_trappedFor > Cfg.Now.BotTrapTime) { _escapeUntil = w.Time + Cfg.Now.BotTrapRun; _trappedFor = 0f; }
                if (w.Time < _escapeUntil && d < 1100f)
                {
                    speed = 1000f; burner = true; maxG = me.Body.Fbw.MaxG; Extending = true;
                    desired = SimMath.SafeNormalize(path * (1f - Cfg.Now.BotTrapClimb) + new Vector3(0f, Cfg.Now.BotTrapClimb, 0f), me.Forward);
                    return true;
                }
            }

            // Our circle, our nose on them, theirs well off us and no shot yet: start round before the pass, to come out behind.
            bool suits = edge.Rate ? _same > Cfg.Now.BotCircleSure : _same < -Cfg.Now.BotCircleSure;
            float early = edge.Rate ? Cfg.Now.BotRateLeadTurn : Cfg.Now.BotTightLeadTurn;
            if (suits && _way != 0f && closing > 0f && !nearShot && offNose < 1f && d / Math.Max(closing, 1f) < early
                && SimMath.Angle(target.Forward, -dir) > Cfg.Now.BotLeadTurnOff * SimMath.Deg2Rad)
            {
                speed = best * 1.3f; burner = true; maxG = me.Body.Fbw.MaxG;
                desired = SimMath.Yaw(path, _way * MathF.PI * 0.5f);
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
            if (d < Cfg.Now.BotSlashPass) _slashIn = true;
            return _slashIn && closing < 0f && !shooting
                && SimMath.Angle(target.Forward, me.Position - target.Position) > Cfg.Now.BotSlashAngle * SimMath.Deg2Rad;
        }

        /// <summary>
        /// A slashing jet runs with the enemy behind its wing, where the eyes' blind cone can hide them for a moment; a pilot
        /// who has just passed them knows where they are. For <see cref="SimConfig.BotSlashTally"/> after last seeing them it
        /// keeps fighting them; then they are lost like any other contact.
        /// </summary>
        private Aircraft Tally(World w) =>
            _tally != null && _tally.Alive && w.Time - _tallySeen < Cfg.Now.BotSlashTally ? _tally : null;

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
            if (headOn && d < Cfg.Now.BotJinkRange
                && SimMath.Angle(target.Forward, Gunnery.Aim(target, me, out _)) < Cfg.Now.BotJinkCone * SimMath.Deg2Rad)
            {
                if (w.Time >= _jinkUntil) // a new jink: pick its side once, so the pull doesn't flip as the jets pass
                {
                    Vector3 right = SimMath.SafeNormalize(Vector3.Cross(SimMath.Up, dir), me.Right);
                    Vector3 up = Vector3.Cross(dir, right);
                    float side = Vector3.Dot(target.Position - me.Position, right) >= 0f ? 1f : -1f;
                    _jinkSide = SimMath.SafeNormalize(right * side + up * 0.5f, up);
                }
                _jinkUntil = w.Time + Cfg.Now.BotJinkHold;
            }
            if (w.Time >= _jinkUntil || d > Cfg.Now.BotJinkRange) return false;
            away = SimMath.SafeNormalize(me.Forward + _jinkSide * 2f, me.Forward); // well off the nose: a full pull
            return true;
        }

        /// <summary>
        /// Point the nose where the aim point is moving to, not where it is. The autopilot pulls in proportion to the nose's
        /// error, so a nose chasing a lead that sweeps round with a turning target settles some degrees behind it and the
        /// gun never comes on: in a turning fight between equal jets that was the whole stalemate. A pilot pulls the pipper
        /// through to where the target will be. A jump (the aim changing mode, or the first tick of a fight) is not motion.
        /// </summary>
        private bool _fine; // the gun is nearly on: the hands fly by the Shot numbers
        private Vector3 AimAhead(World w, Vector3 aim, float s = -1f)
        {
            Vector3 was = _lastAim;
            float since = w.Time - _lastAimTime;
            bool tracking = _lastAimTime >= 0f && since > 0f && since < 0.1f;
            _lastAim = aim; _lastAimTime = w.Time;
            float step = tracking ? SimMath.Angle(was, aim) : 0f;
            if (step < 1e-5f || step > 0.2f) return aim;
            Vector3 axis = Vector3.Normalize(Vector3.Cross(was, aim));
            float ahead = MathF.Atan(s >= 0f ? step / since * s : step / since * Cfg.Now.BotAimAhead * Level.AimAhead); // never past a right angle, however fast it sweeps
            return Vector3.Transform(aim, Quaternion.CreateFromAxisAngle(axis, ahead));
        }

        /// <summary>
        /// The other jet's nose is coming round to us inside the fight: a fresh merge, not a chase. Between two jets turning
        /// into each other the fight is a string of these head-on passes, and each goes to whoever gets the nose on first,
        /// so point at them now rather than drop the nose for speed.
        /// </summary>
        private static bool Remerge(Aircraft target, Vector3 dir, float d) =>
            d < Cfg.Now.BotRemergeRange && SimMath.Angle(target.Forward, -dir) < Cfg.Now.BotRemergeAngle * SimMath.Deg2Rad;

        /// <summary>
        /// Turning-fight tactics on top of pointing at the lead (<see cref="BotStyle.Tactics"/>). Behind a turning target and
        /// closing fast, fly lag pursuit: the nose on the point their tail has just left, dry power, so the circle stays
        /// outside theirs and there is no overshoot to hand them a reversal. Otherwise the pull rule (<see cref="PullRule"/>)
        /// decides whether this turn sells out (the alpha limit) or manages the energy (<see cref="Managed"/>); with no shot
        /// near, the other jet's nose not coming round to us (<see cref="Remerge"/>) and well below the best turn speed, the
        /// nose goes a little low (the vertical, while there is height) to get the speed back.
        /// </summary>
        private static Vector3 Tactics(World w, Aircraft me, Aircraft target, Vector3 aim, Vector3 lead, float d, float closing,
            PullRule rule, ref float speed, ref bool burner, ref float maxG, ref bool deep)
        {
            Vector3 dir = (target.Position - me.Position) / Math.Max(d, 1f);
            float best = me.BestTurnSpeed;
            float tail = Vector3.Dot(target.Forward, dir); // 1: dead astern of them, -1: head on
            float leadOff = SimMath.Angle(me.Forward, lead);
            bool shot = leadOff < Cfg.Now.BotShotCone * SimMath.Deg2Rad && d < 1600f; // the gun is nearly there: take it
            deep = shot;

            if (tail > 0.2f && d < Cfg.Now.BotLagRange)
            {
                Vector3 acc = target.Acceleration;
                float pulling = (acc - target.Forward * Vector3.Dot(acc, target.Forward)).Length() / SimMath.G;
                // 15°: inside that the lead is a nudge away, so chase it.
                if (pulling > Cfg.Now.BotLagTurnG && closing > Cfg.Now.BotLagClosure && leadOff > 15f * SimMath.Deg2Rad)
                {
                    Vector3 lag = target.Position - target.Velocity * Cfg.Now.BotLagTime;
                    aim = SimMath.SafeNormalize(lag - me.Position, dir);
                    burner = false;
                    speed = Math.Min(speed, best);
                }
                return aim;
            }

            // A gun solution already on the nose is tracked at whatever g it takes, whatever the rule: that is shooting, not a
            // choice of how to spend the energy.
            bool tracking = leadOff < Cfg.Now.BotNearShot * SimMath.Deg2Rad && d < Cfg.Now.SnapRange;
            bool sellOut = rule == PullRule.Limit || tracking || rule == PullRule.Situational && SellOut(me, target, lead, d);
            if (!sellOut) Managed(me, ref speed, ref burner, ref maxG);
            // Pointing first matters more than speed with a gun nearly on or their nose coming round, whatever the rule.
            if (shot || Remerge(target, dir, d) || rule != PullRule.Limit && sellOut) return aim;
            // As before #125: no more g asked than the wing makes at the alpha limit (it shapes how the stick shares roll and pull).
            if (rule == PullRule.Limit) maxG = Math.Min(maxG, Math.Max(1f, Autopilot.LiftG(me, me.Body.WorkAlpha)));
            float share = me.Speed / best;
            if (d < 3000f && share < Cfg.Now.BotSlowShare && Autopilot.Room(w, me) > Cfg.Now.BotVerticalFloor)
                aim = SimMath.SafeNormalize(aim - Vector3.UnitY * Cfg.Now.BotNoseLow, aim);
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
            float hold = me.BestTurnSpeed * Cfg.Now.BotManageSpeed;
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
            if (d > Cfg.Now.BotSellOutRange) return false;
            return Reach(me, target, lead) < Cfg.Now.BotSellOutTime || Reach(target, me, Gunnery.Aim(target, me, out _)) < Cfg.Now.BotSellOutTime;
        }

        /// <summary>
        /// Seconds for <paramref name="a"/>'s nose to come onto <paramref name="lead"/> at the turn rate its limit gives at its
        /// present speed, the lead moving away round <paramref name="b"/>'s turn at the rate their sightline swings.
        /// </summary>
        private static float Reach(Aircraft a, Aircraft b, Vector3 lead)
        {
            float off = SimMath.Angle(a.Forward, lead);
            float n = Math.Min(a.Body.Fbw.MaxG, Autopilot.LiftG(a, a.Body.WorkAlpha));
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
            float onset = me.Body.Frame.LeadingEdgeStart, limit = me.Body.WorkAlpha;
            return SimMath.Lerp(Math.Min(onset, limit), limit, Cfg.Now.BotPullDepth);
        }

        // ---------------------------------------------------------------- team plan

        private static Vector3 Home(World w, int team) => SimMath.Yaw(new Vector3(0, 0, team == 0 ? -SimConfig.SpawnDepth : SimConfig.SpawnDepth), w.StartHeading);

        /// <summary>Where the enemy probably is: a contact, else the freshest map blip moved on along its heading, else their side's start.</summary>
        private static Vector3 EnemyGuess(World w, Aircraft me, Aircraft target)
        {
            if (target != null) return SimMath.Flat(target.Position);
            Vector3 centre = SimMath.Flat(me.Position);
            Vector3 best = Home(w, 1 - me.Team);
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
            return SimMath.SafeNormalize(sum, SimMath.SafeNormalize(Home(w, me.Team) - Home(w, 1 - me.Team), SimMath.Forward));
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

        /// <summary>Round and round a post, about 4 km from it, at a height over the ground.</summary>
        private static Vector3 Circle(World w, Aircraft me, Vector3 post, float height)
        {
            Vector3 off = SimMath.Flat(post - me.Position);
            float k = off.Length() / 4000f;
            float angle = k >= 1f ? 90f * (1f - SimMath.Clamp01((k - 1f) / 0.6f)) : 90f + 50f * (1f - k);
            Vector3 orbit = SimMath.Yaw(SimMath.SafeNormalize(off, SimMath.SafeNormalize(SimMath.Flat(me.Forward), SimMath.Forward)), angle * SimMath.Deg2Rad);
            return Autopilot.HoldHeight(w, me, orbit, height);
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
                Vector3 home = Home(w, me.Team);
                Vector3 ownRight = SimMath.Yaw(SimMath.SafeNormalize(-home, ahead), MathF.PI * 0.5f); // the team's own right as it faces the enemy, like its start
                return Circle(w, me, home * 0.8f + ownRight * r.Lateral, r.Altitude);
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
            return Autopilot.HoldHeight(w, me, heading, r.Altitude);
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
                var e = See(w, id);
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
            desired = Autopilot.HoldHeight(w, me, SimMath.SafeNormalize(toTeam, me.Forward), Role.Altitude);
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
            return target != null && best < 10000f ? Autopilot.HoldAltitude(w, me, heading, target.Altitude) // level with them, wherever the ground is
                                                   : Autopilot.HoldHeight(w, me, heading, _tacticAlt);
        }
    }
}
