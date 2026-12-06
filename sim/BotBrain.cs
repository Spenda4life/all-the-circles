using System;
using System.Numerics;

namespace AllTheCircles.Sim
{
    /// <summary>Which weapons and defences a bot may use. The narrow styles exist for the balance harness.</summary>
    public sealed class BotStyle
    {
        public string Name;
        public bool Missiles, Guns, Defend, Burner;

        public static readonly BotStyle Full = new BotStyle { Name = "Full", Missiles = true, Guns = true, Defend = true, Burner = true };
        public static readonly BotStyle MissileOnly = new BotStyle { Name = "Missile", Missiles = true, Defend = true, Burner = true };
        public static readonly BotStyle GunsOnly = new BotStyle { Name = "Guns", Guns = true, Defend = true, Burner = true };
        public static readonly BotStyle NoDefence = new BotStyle { Name = "No defence", Missiles = true, Guns = true, Burner = true };
    }

    /// <summary>
    /// Fighter AI on the real flight model. It flies with the same stick and throttle as a player. Priority each tick:
    ///   1. Survive: the ground, the arena edge, missiles (cut the burner, put the missile on the wing, flares, break late).
    ///   2. Fight a known enemy that's close: heat-seekers when the seeker has a tone and the shot is in range, lead for guns.
    ///   3. Otherwise fly the standing order, or advance on the last map contact.
    /// </summary>
    public sealed class BotBrain : IPilot
    {
        public BotStyle Style = BotStyle.Full;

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
        /// <summary>Running out of a stalemated fight to come back with room (for the harness and debugging).</summary>
        public bool Extending { get; private set; }

        public BotBrain(int seed)
        {
            _rng = new SimRandom(seed);
            _skill = _rng.Value();
            float r = _rng.Value();
            _tacticAlt = r < 0.2f ? SimConfig.AltLow + 700f : r < 0.7f ? SimConfig.AltMid : SimConfig.AltHigh;
            _tacticOffset = _rng.Range(-6000f, 6000f);
            _patience = _rng.Range(SimConfig.BotPatience * 0.7f, SimConfig.BotPatience * 1.3f);
        }

        public void Think(World w, Aircraft me, float dt, ref ControlInput input)
        {
            input = new ControlInput(); // start clean: held buttons must not stick
            Extending = false;
            Vector3 desired;
            float speed = SimConfig.CruiseSpeed, maxG = SimMath.Lerp(7.5f, 9f, _skill);
            bool burner = false;
            var target = PickTarget(w, me);

            if (Style.Defend && me.Threat != null && Defend(w, me, ref input, out desired, ref speed)) maxG = 9f;
            else if (target != null && Vector3.Distance(me.Position, target.Position) < SimConfig.MergeRange)
                desired = Fight(w, me, target, ref input, ref speed, ref burner, ref maxG);
            else
            {
                _lastChance = -1f; _extendUntil = 0f;
                maxG = 4f;
                desired = me.Order.Kind != OrderKind.None ? OrderPilot.Fly(w, me, out speed) : Advance(w, me, target);
                burner = me.Order.Kind == OrderKind.Follow && me.FuelFraction > 0.4f;
            }

            desired = Autopilot.ApplySafety(w, me, desired, ref maxG);
            Autopilot.Steer(me, desired, ref input, maxG);
            Autopilot.HoldSpeed(me, speed, ref input, burner && Style.Burner && me.FuelFraction > SimConfig.BingoFraction);
        }

        // ---------------------------------------------------------------- survival

        /// <summary>
        /// A heat seeker is beaten by being cold and hard to follow: off the burner, missile on the wing so the flares separate
        /// across its view, flares as it closes, and a hard break at the end so it overshoots.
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
            }
            float t = me.ThreatTime - _reaction;
            if (t > 9f) return false;

            speed = me.BestTurnSpeed * 0.9f; // and no burner: HoldSpeed is called without it
            Vector3 from = SimMath.SafeNormalize(SimMath.Flat(m.Position - me.Position), me.Forward);
            Vector3 beam = SimMath.Yaw(from, _breakSide * MathF.PI * 0.5f);
            Vector3 way = t < 1.3f ? SimMath.SafeNormalize(from * 0.7f + beam, beam) : beam; // at the end, break across its nose
            desired = SimMath.SafeNormalize(way + new Vector3(0, -0.12f, 0), me.Forward);
            input.Flares = t < 2.5f && t > 0.3f && me.Flares > 0;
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

            // Missile: a tone, a shot that can get there, and a moment's thought.
            var locked = w.Get(me.LockTargetId);
            if (Style.Missiles && locked != null && w.ShotBlocker(me) == null && me.LockInRange)
            {
                if (_fireAt <= 0f) _fireAt = w.Time + _rng.Range(0.2f, 1f);
                if (w.Time >= _fireAt && MissilesOn(w, me, locked) == 0) { input.FireMissile = true; _fireAt = 0f; }
            }
            else _fireAt = 0f;

            // Guns: point the nose at the lead and fire when it's there.
            Vector3 lead = Gunnery.Aim(me, target, out float tof);
            if (Style.Guns && d < 1100f && SimMath.Angle(me.Forward, lead) < SimMath.Lerp(1.6f, 0.9f, _skill) * SimMath.Deg2Rad)
                input.FireGun = true;

            // Stalemate: no shot for a while in a turning fight. With missiles left, run out at full power to get room and
            // speed back, then turn in again: a chasing enemy shows its nose, one that stays shows a fresh merge.
            if (_lastChance < 0f || input.FireGun || input.FireMissile || (me.LockProgress >= 1f && me.LockInRange)) _lastChance = w.Time;
            if (_extendUntil > w.Time)
            {
                if (d > SimConfig.ExtendRange) _extendUntil = 0f;
                else
                {
                    _lastChance = w.Time; Extending = true;
                    speed = 1000f; burner = true; maxG = Math.Min(maxG, 4f);
                    float climb = me.Altitude - w.Surface(me.Position) < 1500f ? 0.25f : 0.08f; // low: get away from the ground too
                    return SimMath.SafeNormalize(SimMath.Flat(-to) + new Vector3(0, climb, 0), me.Forward);
                }
            }
            else if (Style.Missiles && me.Missiles > 0 && w.Time - _lastChance > _patience && d < SimConfig.ExtendRange * 0.6f)
                _extendUntil = w.Time + SimConfig.ExtendTime;

            // Energy: fight near the best turn speed. Burn to get there, or to run someone down.
            speed = best * 1.05f;
            burner = me.Speed < best * 0.95f || (behind && d > 1500f && closing < 40f);
            if (behind && d < 900f && closing > 60f) speed = target.Speed; // don't overshoot
            if (me.Speed < best * 0.8f) maxG = Math.Min(maxG, 5f);        // slow: ease off, a full pull would only bleed more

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
            // Too fast to turn inside them: trade speed for height while turning (a high yo-yo).
            else if (d < 3000f && offNose > 0.5f && me.Speed > best * 1.4f)
                aim = SimMath.SafeNormalize(dir + new Vector3(0, 0.8f, 0), dir);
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
            return OrderPilot.HoldAltitude(w, me, heading, alt);
        }
    }
}
