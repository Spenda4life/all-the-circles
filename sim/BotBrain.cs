using System;
using System.Numerics;

namespace AllTheCircles.Sim
{
    /// <summary>Which verbs a bot may use. The single-verb styles exist for the balance harness.</summary>
    public sealed class BotStyle
    {
        public string Name;
        public bool Missiles, Guns, Break;
        public bool SmartBurner;   // burn when it's worth it
        public bool AlwaysBurn;     // burn all the way in from 6 km, and to hold corner speed in the fight

        public static readonly BotStyle Full = new BotStyle { Name = "Full", Missiles = true, Guns = true, Break = true, SmartBurner = true };
        public static readonly BotStyle MissileOnly = new BotStyle { Name = "Missile", Missiles = true };
        public static readonly BotStyle BoostOnly = new BotStyle { Name = "Boost", Guns = true, AlwaysBurn = true };
        public static readonly BotStyle TurnOnly = new BotStyle { Name = "Turn", Guns = true, Break = true };
    }

    /// <summary>
    /// Fighter AI built on the three verbs. Priority each tick:
    ///   1. Survive: ground, arena edge, missiles (off the burner, break, countermeasure).
    ///   2. Fight a known enemy that's close, or that is locking us: lock and shoot, burn onto slow targets, guns.
    ///   3. Otherwise fly the standing order, or advance on the last map contact.
    /// </summary>
    public sealed class BotBrain : IPilot
    {
        public BotStyle Style = BotStyle.Full;

        private readonly SimRandom _rng;
        private int _reactingTo = -1;
        private float _reaction;
        private float _breakSide = 1f;
        private float _circleUntil, _circleSide;
        private float _fireAt;
        // Pilot quality: how hard they pull, how steady they aim, how often they fumble a countermeasure.
        private readonly float _skill;
        private float _aimYaw, _aimPitch, _nextWobble;
        private readonly bool _spares; // happy to throw a spare missile at a poor shot
        private bool _fumble;
        private readonly float _tacticAlt, _tacticOffset;

        public BotBrain(int seed)
        {
            _rng = new SimRandom(seed);
            _skill = _rng.Value();
            float r = _rng.Value();
            _tacticAlt = r < 0.2f ? SimConfig.AltLow : r < 0.7f ? SimConfig.AltMid : SimConfig.AltHigh;
            _spares = _rng.Chance(0.5f);
            _tacticOffset = _rng.Range(-6000f, 6000f);
        }

        public void Think(World w, Aircraft me, float dt, ref ControlInput input)
        {
            input = new ControlInput(); // start clean: held buttons must not stick
            Vector3 desired;
            var target = PickTarget(w, me);

            if (Style.Break && me.Threat != null && Defend(w, me, ref input, out desired)) { }
            else if (target != null && (Vector3.Distance(me.Position, target.Position) < SimConfig.MergeRange || me.LockedOnMe > 0.1f))
                desired = Fight(w, me, target, ref input);
            else
            {
                if (me.Order.Kind != OrderKind.None)
                {
                    desired = OrderPilot.Fly(w, me, out var engine);
                    input.Engine = engine;
                }
                else desired = Advance(w, me, target);
            }

            if (Style.AlwaysBurn && target != null && Vector3.Distance(me.Position, target.Position) is var range && range < 6000f &&
                (range > 1500f || me.Speed < me.Def.CornerSpeed * 1.1f)) input.Engine = EngineState.Burner;
            Autopilot.SteerToward(me, ApplySafety(me, desired), ref input, SimMath.Lerp(0.82f, 1f, _skill));
        }

        // ---------------------------------------------------------------- survival

        private bool Defend(World w, Aircraft me, ref ControlInput input, out Vector3 desired)
        {
            desired = me.Forward;
            if (_reactingTo != me.Threat.Id)
            {
                _reactingTo = me.Threat.Id;
                _reaction = _rng.Range(0.2f, 0.8f);
                if (_rng.Chance(SimMath.Lerp(0.3f, 0.12f, _skill))) _reaction = _rng.Range(1.5f, 4.2f); // looking the other way
                _fumble = _rng.Chance(SimMath.Lerp(0.4f, 0.12f, _skill));
                _breakSide = Vector3.Dot(me.ThreatDirection, me.Right) > 0f ? 1f : -1f; // turn into it
            }
            // Cool the engine early, start the break so the turn is already hard when the window opens.
            float breakAt = SimConfig.CmWindow + 1.2f - _reaction;
            if (me.ThreatTime > breakAt) return false;

            if (!_fumble && me.ThreatTime < SimConfig.CmWindow - _reaction && me.BreakingHard && me.Countermeasures > 0 &&
                World.ShakeNeeded(me.Threat, me) - me.Threat.Shake > me.ThreatTime * 0.6f && // unless the turn alone will beat it
                 me.CmCooldown <= 0f)
                input.Countermeasure = true;

            // Keep pulling across the missile's nose, slightly downhill to keep some speed.
            Vector3 right = Vector3.Cross(SimMath.Up, me.Forward);
            desired = SimMath.SafeNormalize(right * _breakSide + me.Forward * 0.1f + new Vector3(0, -0.15f, 0), me.Forward);
            return true;
        }

        public static Vector3 ApplySafety(Aircraft me, Vector3 desired)
        {
            desired = SimMath.SafeNormalize(desired, me.Forward);
            // Ground: pull out early when diving, and keep a floor.
            float vy = me.Velocity.Y;
            float timeToImpact = vy < -1f ? me.Altitude / -vy : float.MaxValue;
            if (me.Altitude < 500f || timeToImpact < 8f)
            {
                float urgency = SimMath.Clamp01(Math.Max((500f - me.Altitude) / 300f, (8f - timeToImpact) / 5f));
                Vector3 up = SimMath.SafeNormalize(SimMath.Flat(desired), SimMath.Flat(me.Forward)) * 0.6f + new Vector3(0, 0.8f, 0);
                desired = SimMath.SafeNormalize(Vector3.Lerp(desired, Vector3.Normalize(up), urgency), up);
            }
            // Stay inside the arena.
            float r = SimMath.Flat(me.Position).Length();
            if (r > SimConfig.ArenaRadius * 0.85f)
            {
                Vector3 home = SimMath.SafeNormalize(-SimMath.Flat(me.Position), SimMath.Forward);
                float t = SimMath.InverseLerp(SimConfig.ArenaRadius * 0.85f, SimConfig.ArenaRadius * 0.97f, r);
                desired = SimMath.SafeNormalize(Vector3.Lerp(desired, home, t), home);
            }
            if (me.Altitude > SimConfig.ServiceCeiling && desired.Y > 0) desired = Vector3.Normalize(SimMath.Flat(desired) + new Vector3(0, -0.1f, 0));
            // Too slow to climb: level off before the stall.
            if (me.Speed < me.Def.StallSpeed * 1.3f && desired.Y > 0f && me.Altitude > 300f)
                desired = SimMath.SafeNormalize(SimMath.Flat(desired), me.Forward) + new Vector3(0, -0.15f, 0);
            return SimMath.SafeNormalize(desired, me.Forward);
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
                if (t.Speed < t.Def.CornerSpeed * 0.8f) score *= 0.8f; // easy meat
                if (id == me.LockTargetId) score *= 0.75f;
                if (score < bestScore) { bestScore = score; best = t; }
            }
            return best;
        }

        private static int MissilesOn(World w, Aircraft me, Aircraft t)
        {
            int n = 0;
            foreach (var m in w.Missiles) if (m.Alive && m.Tracking && m.ShooterId == me.Id && m.TargetId == t.Id) n++;
            return n;
        }

        /// <summary>Save missiles for good shots, but a jet carrying plenty spends the odd one early to make them scatter.</summary>
        private bool WorthIt(Aircraft me, Aircraft t)
        {
            if (World.HotQuality(World.ShotQuality(me, t), t) >= 0.4f) return true;
            return me.Missiles > me.Def.Missiles / 2 + 1 && me.Def.Missiles >= 4 && me.Missiles > 2 && _spares;
        }

        private Vector3 Fight(World w, Aircraft me, Aircraft target, ref ControlInput input)
        {
            Vector3 to = target.Position - me.Position;
            float d = to.Length();
            Vector3 dir = to / Math.Max(d, 1f);
            float closing = Vector3.Dot(me.Velocity - target.Velocity, dir);
            float offNose = SimMath.Angle(me.Forward, to);
            bool behind = Vector3.Dot(target.Forward, dir) > 0.4f;
            bool haveMissiles = Style.Missiles && me.Missiles > 0;

            // Missile: take the shot after a moment's thought.
            if (haveMissiles && w.ShotBlocker(me) == null)
            {
                var locked = w.Get(me.LockTargetId);
                if (_fireAt <= 0f) _fireAt = w.Time + _rng.Range(0.1f, 0.8f);
                if (w.Time >= _fireAt && MissilesOn(w, me, locked) < (me.Missiles > 4 ? 2 : 1) && WorthIt(me, locked)) { input.FireMissile = true; _fireAt = 0f; }
            }
            else _fireAt = 0f;

            // Guns. Bullets inherit our velocity, so lead in our own frame of reference.
            Vector3 lead = SimMath.LeadPoint(me.Position, me.Velocity, target, WeaponDefs.Gun.MuzzleSpeed);
            Vector3 leadDir = SimMath.SafeNormalize(lead - me.Position, dir);
            bool headOn = Vector3.Dot(target.Forward, dir) < -0.85f;
            if (Style.Guns && d < 1400f && !headOn && SimMath.Angle(me.Forward, leadDir) < 3f * SimMath.Deg2Rad) input.FireGun = true;

            // Energy: burn onto someone slow or running, unless it would hand them a lock.
            bool fuelOk = me.FuelFraction > SimConfig.BingoFraction;
            bool targetSpent = target.Speed < target.Def.CornerSpeed * 1.05f;
            // Inside missile minimum range the burner is safe from this target.
            bool hot = (d > WeaponDefs.Missile.MinLaunchRange && me.LockedOnMe > 0.15f) || (me.Threat != null && me.ThreatTime < 8f);
            if (Style.SmartBurner && fuelOk && !hot)
            {
                bool runDown = behind && closing < 60f && d > 600f && offNose < 0.8f;
                bool pounce = targetSpent && d > 700f && d < 4000f && offNose < 0.6f;
                bool recover = me.Speed < me.Def.CornerSpeed * 0.75f && !input.FireGun;
                if (runDown || pounce || recover) input.Engine = EngineState.Burner;
            }
            if (Style.SmartBurner && behind && d < 1000f && closing > 60f && me.Speed > me.Def.CornerSpeed * 1.1f) input.Engine = EngineState.Brake; // don't overshoot

            // The merge: noses have passed. Pick a circle and pull. Turning the way they turn makes one circle (tightest
            // radius wins), turning the other way makes two (best rate wins).
            bool passed = d < 700f && offNose > 1.2f && Vector3.Dot(target.Forward, me.Forward) < -0.3f;
            if (passed && w.Time > _circleUntil + 3f)
            {
                float theirs = Vector3.Dot(target.Up, SimMath.SafeNormalize(SimMath.Flat(me.Right), me.Right));
                if (MathF.Abs(theirs) < 0.3f) theirs = Vector3.Dot(to, me.Right); // not turning yet: go after them
                bool oneCircle = me.Def.TurnRadius < target.Def.TurnRadius || (me.Def.TurnRadius == target.Def.TurnRadius && _rng.Chance(0.5f));
                _circleSide = theirs > 0f == oneCircle ? 1f : -1f;
                _circleUntil = w.Time + 1.5f;
            }
            if (w.Time < _circleUntil && Style.Guns && offNose > 0.7f)
            {
                Vector3 side = SimMath.SafeNormalize(Vector3.Cross(SimMath.Up, me.Forward), me.Right) * _circleSide;
                return Vector3.Normalize(side + me.Forward * 0.1f);
            }
            if (w.Time >= _nextWobble)
            {
                float wobble = SimMath.Lerp(7f, 1.5f, _skill) * SimMath.Deg2Rad;
                _nextWobble = w.Time + _rng.Range(0.4f, 1.2f);
                _aimYaw = _rng.Range(-wobble, wobble);
                _aimPitch = _rng.Range(-wobble, wobble);
            }
            Vector3 aim = Style.Guns && d < 1500f ? leadDir : dir;
            // Keep height in the bank until it's time to spend it, then spend it as a steep attack.
            float above = -to.Y, ground = SimMath.Flat(to).Length();
            if (above > 600f && ground > Math.Max(1800f, above)) aim = SimMath.SafeNormalize(SimMath.Flat(to), dir);
            // Too fast to turn inside them: trade speed for height while turning, then drop back in (a high yo-yo).
            else if (d < 3000f && offNose > 0.5f && me.Speed > me.Def.CornerSpeed * 1.35f)
                aim = SimMath.SafeNormalize(dir + new Vector3(0, 1.2f * SimMath.Clamp01((me.Speed / me.Def.CornerSpeed - 1.35f) * 1.5f + 0.3f), 0), dir);
            return SimMath.SafeNormalize(aim + me.Right * _aimYaw + me.Up * _aimPitch, aim);
        }

        /// <summary>No order: close on the nearest known enemy or map blip, each bot by its own route until it's near.</summary>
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
            float alt = target != null && best < 10000f ? target.Altitude : _tacticAlt;
            return OrderPilot.HoldAltitude(me, heading, alt);
        }
    }
}
