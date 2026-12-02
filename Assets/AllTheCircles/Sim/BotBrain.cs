using System;
using System.Numerics;

namespace AllTheCircles.Sim
{
    /// <summary>
    /// Simple role-aware fighter AI. Priority order each tick:
    ///   1. Survive: ground, arena edge, then missile defence (drag or notch for radar missiles, flares and a break turn for IR).
    ///   2. Shoot: radar at range (crank to support the missile), then IR and guns in the merge.
    ///   3. Position: intercept, extend (missile trucks keep their distance), or orbit behind friendlies (AWACS).
    /// Bots only act on what their team can actually see (KnownContacts), plus missiles they'd plausibly know about.
    /// </summary>
    public sealed class BotBrain : IPilot
    {
        private readonly SimRandom _rng;
        private float _reactionDelay;
        private int _reactingTo = -1;
        private float _extendUntil;
        private float _crankSide = 1f;
        private float _nextCountermeasure;
        private float _beamError;             // bots don't fly a perfect beam: some notches fail
        private Vector3 _lastSeenPos;
        private Vector3 _lastSeenVel;
        private float _lastSeenTime = -999f;
        private Vector3 _searchPoint;
        private bool _hasSearchPoint;

        public BotBrain(int seed)
        {
            _rng = new SimRandom(seed);
            _crankSide = _rng.Chance(0.5f) ? 1f : -1f;
        }

        public void Think(World w, Aircraft me, float dt, ref ControlInput input)
        {
            input = new ControlInput { Throttle = 1f }; // start clean: held buttons (gun) must not stick
            Vector3 desired;
            RememberContacts(w, me);

            if (me.Def.DatalinkHub) desired = ThinkAwacs(w, me, ref input);
            else
            {
                var threat = KnownThreat(w, me);
                if (threat != null && ReactionReady(threat, dt)) desired = Defend(w, me, threat, ref input);
                else desired = Fight(w, me, ref input);
            }

            desired = ApplySafety(me, desired);
            Autopilot.SteerToward(me, desired, ref input);
        }

        // ---------------------------------------------------------------- survival

        private bool ReactionReady(Missile threat, float dt)
        {
            if (_reactingTo != threat.Id)
            {
                _reactingTo = threat.Id;
                _reactionDelay = _rng.Range(0.3f, 1.2f);
                _beamError = _rng.Range(-15f, 15f) * SimMath.Deg2Rad;
            }
            _reactionDelay -= dt;
            return _reactionDelay <= 0f;
        }

        /// <summary>The most urgent missile this pilot would know about.</summary>
        private Missile KnownThreat(World w, Aircraft me)
        {
            Missile best = null;
            float bestD = float.MaxValue;
            foreach (var m in w.Missiles)
            {
                if (!m.Alive || !m.Tracking || m.TargetId != me.Id) continue;
                float d = Vector3.Distance(m.Position, me.Position);
                bool known;
                if (m.Kind == MissileKind.IR) known = d < 2200f; // spotted the smoke trail
                else
                {
                    var shooter = w.Get(m.ShooterId);
                    bool spiked = shooter != null && me.LockedBy.Contains(shooter.Id);
                    known = m.Active || (spiked && d < 14000f) || d < SimConfig.VisualRange;
                }
                if (!known && w.TeamTracksMissile(me.Team, m)) known = true; // AWACS called it out
                if (known && d < bestD) { bestD = d; best = m; }
            }
            return best;
        }

        private Vector3 Defend(World w, Aircraft me, Missile m, ref ControlInput input)
        {
            Vector3 toMissile = m.Position - me.Position;
            float d = toMissile.Length();
            Vector3 losFlat = SimMath.SafeNormalize(SimMath.Flat(toMissile), SimMath.Forward);

            if (m.Kind == MissileKind.IR)
            {
                if (d < 2500f && w.Time >= _nextCountermeasure) { input.Flare = true; _nextCountermeasure = w.Time + _rng.Range(0.5f, 0.9f); }
                // Break turn: put the missile on the beam and pull hard (forces the missile to out-turn you).
                return Beam(me, losFlat, -0.1f);
            }

            bool canDrag = me.Def.BotPrefersDrag || me.Speed > 0.85f * me.Def.MaxSpeed;
            if (canDrag && d > 7000f)
            {
                // Drag: turn cold, dive slightly for speed and outrun the missile's coast.
                Vector3 away = -losFlat;
                return Vector3.Normalize(away + new Vector3(0, -0.15f, 0));
            }

            if (d < 3000f && w.Time >= _nextCountermeasure) { input.Chaff = true; _nextCountermeasure = w.Time + _rng.Range(1.2f, 2.0f); }
            // Notch: fly perpendicular to the missile, slightly nose-low (with some pilot error).
            return SimMath.Yaw(Beam(me, losFlat, -0.08f), _beamError);
        }

        private static Vector3 Beam(Aircraft me, Vector3 losFlat, float dive)
        {
            Vector3 left = SimMath.Yaw(losFlat, -MathF.PI / 2f);
            Vector3 right = SimMath.Yaw(losFlat, MathF.PI / 2f);
            Vector3 beam = Vector3.Dot(left, me.Forward) > Vector3.Dot(right, me.Forward) ? left : right;
            return Vector3.Normalize(beam + new Vector3(0, dive, 0));
        }

        private static Vector3 ApplySafety(Aircraft me, Vector3 desired)
        {
            desired = SimMath.SafeNormalize(desired, me.Forward);
            // Ground: keep a floor, and pull out early when diving.
            float vy = me.Velocity.Y;
            float timeToImpact = vy < -1f ? me.Altitude / -vy : float.MaxValue;
            if (me.Altitude < 1500f || timeToImpact < 8f)
            {
                float urgency = SimMath.Clamp01(Math.Max((1500f - me.Altitude) / 1000f, (8f - timeToImpact) / 6f));
                Vector3 up = SimMath.SafeNormalize(SimMath.Flat(desired), SimMath.Flat(me.Forward)) * 0.6f + new Vector3(0, 0.8f, 0);
                desired = Vector3.Normalize(Vector3.Lerp(desired, Vector3.Normalize(up), urgency));
            }
            if (desired.Y < 0 && me.Altitude < 2500f) desired = Vector3.Normalize(new Vector3(desired.X, desired.Y * 0.3f, desired.Z));
            // Stay inside the arena.
            float r = SimMath.Flat(me.Position).Length();
            if (r > SimConfig.ArenaRadius * 0.8f)
            {
                Vector3 home = SimMath.SafeNormalize(-SimMath.Flat(me.Position), SimMath.Forward);
                float t = SimMath.InverseLerp(SimConfig.ArenaRadius * 0.8f, SimConfig.ArenaRadius * 0.95f, r);
                desired = Vector3.Normalize(Vector3.Lerp(desired, home, t));
            }
            // Don't climb into thin air.
            if (me.Altitude > SimConfig.ServiceCeiling && desired.Y > 0) desired = Vector3.Normalize(SimMath.Flat(desired) + new Vector3(0, -0.1f, 0));
            return desired;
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
                if (t.Def.DatalinkHub) score *= me.Type == AircraftType.Interceptor || me.Type == AircraftType.Stealth ? 0.5f : 0.9f;
                if (t.Id == me.LockedTargetId) score *= 0.8f; // stickiness
                if (score < bestScore) { bestScore = score; best = t; }
            }
            return best;
        }

        private int MissilesInFlight(World w, Aircraft me, int targetId)
        {
            int n = 0;
            foreach (var m in w.Missiles) if (m.Alive && m.Tracking && m.ShooterId == me.Id && m.TargetId == targetId) n++;
            return n;
        }

        private Vector3 Fight(World w, Aircraft me, ref ControlInput input)
        {
            bool outOfWeapons = me.RadarMissiles == 0 && me.IrMissiles == 0 && me.GunRounds == 0;
            var target = PickTarget(w, me);
            if (target == null || outOfWeapons) return Patrol(w, me, outOfWeapons);

            if (target.Id != me.LockedTargetId) { input.HasTargetRequest = true; input.TargetRequest = target.Id; }

            Vector3 to = target.Position - me.Position;
            float d = to.Length();
            Vector3 dirTo = to / Math.Max(d, 1f);
            float closing = Vector3.Dot(me.Velocity - target.Velocity, dirTo);

            // Radar missile.
            int inFlight = MissilesInFlight(w, me, target.Id);
            bool locked = me.LockedTargetId == target.Id;
            float shootRange = WeaponDefs.Radar.MaxLaunchRange * me.Def.BotRadarShootFraction;
            if (closing < 0) shootRange *= 0.6f; // they're running: shorten the shot
            if (locked && me.RadarMissiles > 0 && d < shootRange && inFlight < me.Def.BotMaxMissilesInFlight &&
                d > 2500f && w.RadarShotBlocker(me, target) == null)
            {
                input.FireMissile = true;
                if (me.SelectedMissile != MissileKind.Radar) input.CycleMissile = true;
            }

            // Supporting a radar missile in flight: crank ~45° off to slow the closure while keeping it in the radar cone.
            bool supporting = false;
            foreach (var m in w.Missiles)
                if (m.Alive && m.Tracking && m.ShooterId == me.Id && m.Kind == MissileKind.Radar && !m.Active) { supporting = true; break; }
            bool hubSupports = false;
            foreach (var a in w.Aircraft)
                if (a.Alive && a.Team == me.Team && a.Def.DatalinkHub && a.RadarContacts.Contains(target.Id)) { hubSupports = true; break; }

            // Close in: IR and guns.
            if (d < 3500f)
            {
                if (me.IrMissiles > 0 && w.IrCanTrack(me, target) && me.MissileCooldown <= 0f && MissilesInFlight(w, me, target.Id) == 0)
                {
                    if (me.SelectedMissile != MissileKind.IR) input.CycleMissile = true;
                    else input.FireMissile = true;
                }
                // Bullets inherit our velocity, so lead in our own frame of reference.
                Vector3 lead = SimMath.LeadPoint(me.Position, me.Velocity, target, WeaponDefs.Gun.MuzzleSpeed);
                Vector3 leadDir = SimMath.SafeNormalize(lead - me.Position, dirTo);
                if (d < 1200f && me.GunRounds > 0 && SimMath.Angle(me.Forward, leadDir) < 2f * SimMath.Deg2Rad) input.FireGun = true;

                // Missile trucks and AWACS-likes don't want to be here.
                if (me.Def.BotKeepsDistance && d < 2500f && me.RadarMissiles > 0) return Extend(w, me, dirTo, 8f);

                // Fly near corner speed in the merge, and don't overshoot a slower target we're behind.
                if (me.Speed > me.Def.CornerSpeed * 1.15f) input.Throttle = 0.4f;
                bool behind = Vector3.Dot(target.Forward, dirTo) > 0.5f;
                if (behind && d < 2000f && closing > 40f) input.Throttle = 0f;
                if (behind && d < 450f && closing > 0f) input.Throttle = 0f; // too close to track: drop back to gun range
                if (me.Speed < me.Def.CornerSpeed * 0.85f) input.Throttle = 1f; // never bleed below corner
                return d < 1500f ? leadDir : dirTo;
            }

            if (supporting && !hubSupports && d > 4000f)
            {
                Vector3 crank = SimMath.Yaw(SimMath.Flat(dirTo), _crankSide * 45f * SimMath.Deg2Rad);
                return Vector3.Normalize(SimMath.SafeNormalize(crank, me.Forward) + new Vector3(0, dirTo.Y, 0));
            }

            // Missile trucks keep their distance once they've got shots away.
            if (me.Def.BotKeepsDistance)
            {
                if (w.Time < _extendUntil) return Extend(w, me, dirTo, 0f);
                if (d < 8000f && closing > 50f && me.RadarMissiles > 0 && inFlight == 0) return Extend(w, me, dirTo, 12f);
            }

            // Intercept with a bit of altitude advantage.
            Vector3 aim = target.Position + target.Velocity * Math.Min(d / 600f, 10f) + new Vector3(0, 600f, 0);
            return SimMath.SafeNormalize(aim - me.Position, dirTo);
        }

        private Vector3 Extend(World w, Aircraft me, Vector3 dirTo, float seconds)
        {
            if (seconds > 0f) _extendUntil = Math.Max(_extendUntil, w.Time + seconds);
            return Vector3.Normalize(-SimMath.SafeNormalize(SimMath.Flat(dirTo), SimMath.Forward) + new Vector3(0, -0.05f, 0));
        }

        private void RememberContacts(World w, Aircraft me)
        {
            float best = float.MaxValue;
            foreach (var id in me.KnownContacts)
            {
                var t = w.Get(id);
                if (t == null || !t.Alive) continue;
                float d = Vector3.Distance(me.Position, t.Position);
                if (d < best)
                {
                    best = d;
                    _lastSeenPos = t.Position;
                    _lastSeenVel = t.Velocity;
                    _lastSeenTime = w.Time;
                    _hasSearchPoint = false;
                }
            }
        }

        /// <summary>Nothing in sight: go where the enemy was last seen, otherwise sweep the middle of the arena.</summary>
        private Vector3 Patrol(World w, Aircraft me, bool runHome)
        {
            float enemySide = me.Team == 0 ? 1f : -1f;
            Vector3 goal;
            float since = w.Time - _lastSeenTime;
            if (runHome) goal = new Vector3(0, 6000f, -enemySide * 20000f);
            else if (since < 40f) goal = _lastSeenPos + _lastSeenVel * Math.Min(since, 15f);
            else
            {
                if (!_hasSearchPoint || Vector3.Distance(SimMath.Flat(_searchPoint), SimMath.Flat(me.Position)) < 3000f)
                {
                    // First sweep toward the enemy's half, then random points around the middle.
                    _searchPoint = w.Time < 60f
                        ? new Vector3(me.Position.X * 0.5f, 6000f, enemySide * 6000f)
                        : new Vector3(_rng.Range(-14000f, 14000f), _rng.Range(4000f, 8000f), _rng.Range(-14000f, 14000f));
                    _hasSearchPoint = true;
                }
                goal = _searchPoint;
            }
            goal.Y = SimMath.Clamp(goal.Y, 3000f, 9000f);
            Vector3 dir = goal - me.Position;
            dir.Y *= 3f; // climb/descend to the patrol altitude more eagerly
            return SimMath.SafeNormalize(dir, me.Forward);
        }

        // ---------------------------------------------------------------- AWACS

        private Vector3 ThinkAwacs(World w, Aircraft me, ref ControlInput input)
        {
            Aircraft nearest = null;
            float nearestD = float.MaxValue;
            foreach (var id in me.KnownContacts)
            {
                var t = w.Get(id);
                if (t == null || !t.Alive) continue;
                float d = Vector3.Distance(me.Position, t.Position);
                if (d < nearestD) { nearestD = d; nearest = t; }
            }

            if (nearest != null && nearestD < 25000f) input.Ability = true;

            var threat = KnownThreat(w, me);
            if (threat != null)
            {
                float d = Vector3.Distance(threat.Position, me.Position);
                if (threat.Kind == MissileKind.IR && d < 2500f && w.Time >= _nextCountermeasure) { input.Flare = true; _nextCountermeasure = w.Time + 0.6f; }
                if (threat.Kind == MissileKind.Radar && d < 5000f && w.Time >= _nextCountermeasure) { input.Chaff = true; _nextCountermeasure = w.Time + 1.2f; }
                return Beam(me, SimMath.SafeNormalize(SimMath.Flat(threat.Position - me.Position), SimMath.Forward), 0f);
            }

            if (nearest != null && nearestD < 18000f)
            {
                // Run away from the closest known enemy, back toward our own side.
                Vector3 away = SimMath.SafeNormalize(SimMath.Flat(me.Position - nearest.Position), SimMath.Forward);
                Vector3 home = new Vector3(0, 0, me.Team == 0 ? -1f : 1f);
                return Vector3.Normalize(away * 0.7f + home * 0.3f);
            }

            // Orbit a station 15 km behind the middle of the team.
            float ownSide = me.Team == 0 ? -1f : 1f;
            Vector3 station = new Vector3(0, 8000f, ownSide * 18000f);
            Vector3 toStation = station - me.Position;
            if (SimMath.Flat(toStation).Length() < 4000f)
                return SimMath.Yaw(SimMath.SafeNormalize(SimMath.Flat(toStation), SimMath.Forward), MathF.PI / 2f) + new Vector3(0, toStation.Y * 0.0005f, 0);
            toStation.Y *= 2f;
            return SimMath.SafeNormalize(toStation, me.Forward);
        }
    }
}
