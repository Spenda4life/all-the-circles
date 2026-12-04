using System;
using System.Collections.Generic;
using System.Numerics;

namespace AllTheCircles.Sim
{
    public enum MatchState
    {
        Running,
        Over,
    }

    /// <summary>
    /// The whole simulation. Pure C#, no engine types, fixed timestep. The Godot layer (and later
    /// a dedicated server) just calls <see cref="Tick"/> and reads the state back.
    /// </summary>
    public sealed class World
    {
        public readonly List<Aircraft> Aircraft = new List<Aircraft>();
        public readonly List<Missile> Missiles = new List<Missile>();
        public readonly List<Bullet> Bullets = new List<Bullet>();
        public readonly List<SimEvent> Events = new List<SimEvent>();
        public readonly SimRandom Random;

        public float Time;
        public MatchState State = MatchState.Running;
        public int Winner = -1; // -1 = draw / undecided
        public float TimeLimit = SimConfig.TimeLimit;

        /// <summary>Per team: last ground-radar return on each enemy.</summary>
        public readonly Dictionary<int, SweepBlip>[] Sweep = { new Dictionary<int, SweepBlip>(), new Dictionary<int, SweepBlip>() };
        public float NextSweep;

        private int _nextId;

        public World(int seed)
        {
            Random = new SimRandom(seed);
        }

        // ------------------------------------------------------------------ setup

        public Aircraft Spawn(AircraftType type, int team, Vector3 position, Vector3 forward, float speed, IPilot pilot)
        {
            var a = new Aircraft(_nextId++, team, AircraftDefs.Get(type))
            {
                Position = position,
                PrevPosition = position,
                Rotation = SimMath.LookRotation(forward, SimMath.Up),
                Speed = speed,
                Pilot = pilot,
            };
            a.PrevRotation = a.Rotation;
            Aircraft.Add(a);
            return a;
        }

        /// <summary>
        /// Standard match layout: teams start 30 km apart, facing each other.
        /// Every aircraft gets a bot unless a pilot is assigned afterwards.
        /// </summary>
        public static World CreateMatch(IList<AircraftType> team0, IList<AircraftType> team1, int seed)
        {
            var w = new World(seed);
            w.SpawnTeam(team0, 0);
            w.SpawnTeam(team1, 1);
            w.UpdateSweep();
            Sensors.Update(w);
            return w;
        }

        private void SpawnTeam(IList<AircraftType> types, int team)
        {
            float side = team == 0 ? -1f : 1f;
            for (int i = 0; i < types.Count; i++)
            {
                float lateral = (i - (types.Count - 1) * 0.5f) * 800f + Random.Range(-100f, 100f);
                var pos = new Vector3(lateral, SimConfig.SpawnAltitude, side * SimConfig.SpawnDepth);
                var def = AircraftDefs.Get(types[i]);
                Spawn(types[i], team, pos, new Vector3(0, 0, -side), def.CruiseSpeed, new BotBrain(Random.NextUInt().GetHashCode()));
            }
        }

        // ------------------------------------------------------------------ queries

        public Aircraft Get(int id)
        {
            if (id < 0) return null;
            foreach (var a in Aircraft) if (a.Id == id) return a;
            return null;
        }

        public int AliveCount(int team)
        {
            int n = 0;
            foreach (var a in Aircraft) if (a.Alive && a.Team == team) n++;
            return n;
        }

        /// <summary>Why a missile can't be fired right now (null = good to go).</summary>
        public string ShotBlocker(Aircraft a)
        {
            if (a.Missiles <= 0) return "NO MISSILES";
            var t = Get(a.LockTargetId);
            if (t == null || !t.Alive) return "NO LOCK";
            float d = Vector3.Distance(a.Position, t.Position);
            if (d < WeaponDefs.Missile.MinLaunchRange) return "TOO CLOSE: GUNS";
            if (a.LockProgress < 1f) return "LOCKING";
            if (d > WeaponDefs.Missile.MaxLaunchRange) return "OUT OF RANGE";
            return null;
        }

        // ------------------------------------------------------------------ tick

        public void Tick(float dt)
        {
            if (State == MatchState.Over) return;
            Time += dt;

            // 1. Pilots decide.
            foreach (var a in Aircraft)
            {
                if (!a.Alive) continue;
                var input = a.Input;
                input.FireMissile = input.Countermeasure = false;
                a.Pilot?.Think(this, a, dt, ref input);
                a.Input = input;
            }

            // 2. Actions, then flight.
            foreach (var a in Aircraft)
            {
                if (!a.Alive) continue;
                HandleActions(a, dt);
                bool hadFuel = a.Fuel > 0f;
                FlightModel.Step(a, a.Input, dt);
                if (hadFuel && a.Fuel <= 0f) Emit(SimEventType.Flameout, a.Id, -1, a.Position, a.Name + " is out of fuel");
            }

            // 3. Weapons.
            StepMissiles(dt);
            StepBullets(dt);

            // 4. Environment: ground, boundary.
            foreach (var a in Aircraft)
            {
                if (!a.Alive) continue;
                if (a.Position.Y <= 0f) Kill(a, null, "crashed");
                float r = SimMath.Flat(a.Position).Length();
                if (r > SimConfig.ArenaRadius)
                {
                    a.OutOfBoundsTime += dt;
                    if (a.OutOfBoundsTime > SimConfig.OutOfBoundsKillTime) Kill(a, null, "left the arena");
                }
                else a.OutOfBoundsTime = 0f;
            }

            if (Time >= NextSweep) UpdateSweep();

            // 5. Locks and sensors for next tick, then win check.
            foreach (var a in Aircraft) UpdateLock(a, dt);
            Sensors.Update(this);
            CheckMatchOver();
        }

        private void HandleActions(Aircraft a, float dt)
        {
            ref ControlInput c = ref a.Input;
            var g = WeaponDefs.Gun;
            a.GunCooldown -= dt;
            a.MissileCooldown -= dt;
            a.CmCooldown -= dt;

            if (c.FireGun && !a.GunOverheated)
            {
                a.GunHeat += dt / g.SecondsToOverheat;
                if (a.GunHeat >= 1f) { a.GunHeat = 1f; a.GunOverheated = true; }
                if (a.GunCooldown <= 0f) FireGun(a);
            }
            else
            {
                a.GunHeat = Math.Max(0f, a.GunHeat - dt / g.SecondsToCool);
                if (a.GunHeat <= g.ResumeHeat) a.GunOverheated = false;
            }

            if (c.FireMissile) TryFireMissile(a);
            if (c.Countermeasure && a.CmCooldown <= 0f) PopCountermeasure(a);
        }

        /// <summary>How fast a lock on this target fills, in fractions per second.</summary>
        public static float LockRate(Aircraft a, Aircraft t)
        {
            Vector3 to = t.Position - a.Position;
            float angle = SimMath.Angle(a.Forward, to) / (SimConfig.LockHalfAngle * SimMath.Deg2Rad);
            float rear = (Vector3.Dot(t.Forward, SimMath.SafeNormalize(to, a.Forward)) + 1f) * 0.5f;
            float heat = t.Fuel <= 0f || t.Engine == EngineState.Brake ? SimConfig.LockHeatCold
                       : t.Engine == EngineState.Burner ? SimConfig.LockHeatBurner : 1f;
            return heat * SimMath.Lerp(SimConfig.LockAspectFront, SimConfig.LockAspectRear, rear)
                   * SimMath.Lerp(SimConfig.LockAngleCentre, SimConfig.LockAngleEdge, angle) / SimConfig.LockTime;
        }

        /// <summary>
        /// How good a shot from a at t is, 0..1. A long or head-on shot is shaken by a hard turn
        /// (so it costs the target energy and scatters a formation), a close one from behind needs a countermeasure.
        /// </summary>
        public static float ShotQuality(Aircraft a, Aircraft t)
        {
            Vector3 to = t.Position - a.Position;
            float dot = Vector3.Dot(t.Forward, SimMath.SafeNormalize(to, a.Forward)); // -1 head-on, 0 side, 1 from behind
            float aspect = dot < 0f ? SimMath.Lerp(SimConfig.ShotSide, SimConfig.ShotFront, -dot) : SimMath.Lerp(SimConfig.ShotSide, 1f, dot);
            float far = SimMath.InverseLerp(SimConfig.ShotCloseRange, Math.Max(SimConfig.ShotLongRange, SimConfig.ShotCloseRange + 1f), to.Length());
            float above = SimMath.Clamp(-to.Y / Math.Max(SimConfig.ShotFullHeight, 1f), -1f, 1f);
            return SimMath.Clamp01((aspect + SimConfig.ShotHeight * above) * SimMath.Lerp(1f, SimConfig.ShotLong, SimMath.Clamp01(far)));
        }

        /// <summary>The quality a missile has right now: the launch's, or better while the target is on the burner.</summary>
        public static float HotQuality(float launchQuality, Aircraft t) =>
            t.Engine == EngineState.Burner ? Math.Max(launchQuality, SimConfig.ShotBurner) : launchQuality;

        /// <summary>Seconds of hard turning that shake this missile off, or infinity if it takes a countermeasure.</summary>
        public static float ShakeNeeded(Missile m, Aircraft t)
        {
            float q = HotQuality(m.Quality, t);
            return q >= SimConfig.ShotSolid ? float.PositiveInfinity
                : SimMath.Lerp(SimConfig.ShakeMin, SimConfig.ShakeMax, SimMath.Clamp01(q / SimConfig.ShotSolid));
        }

        private static bool InLockCone(Aircraft a, Aircraft t)
        {
            Vector3 to = t.Position - a.Position;
            return to.Length() <= WeaponDefs.Missile.MaxLaunchRange &&
                   SimMath.Angle(a.Forward, to) <= SimConfig.LockHalfAngle * SimMath.Deg2Rad;
        }

        /// <summary>Auto-lock: picks the enemy nearest the nose and sticks with it until the meter has drained.</summary>
        private void UpdateLock(Aircraft a, float dt)
        {
            if (!a.Alive) { a.LockTargetId = -1; a.LockProgress = 0f; return; }
            var t = Get(a.LockTargetId);
            if (t == null || !t.Alive) { t = null; a.LockTargetId = -1; a.LockProgress = 0f; }

            if (t != null && InLockCone(a, t)) { a.LockProgress = Math.Min(1f, a.LockProgress + LockRate(a, t) * dt); return; }

            a.LockProgress = Math.Max(0f, a.LockProgress - dt / SimConfig.LockDrainTime);
            if (a.LockProgress > 0f) return;
            a.LockTargetId = -1;
            float best = float.MaxValue;
            foreach (var b in Aircraft)
            {
                if (!b.Alive || b.Team == a.Team || !InLockCone(a, b)) continue;
                float angle = SimMath.Angle(a.Forward, b.Position - a.Position);
                if (angle < best) { best = angle; a.LockTargetId = b.Id; }
            }
        }

        public bool TryFireMissile(Aircraft a)
        {
            if (a.MissileCooldown > 0f || ShotBlocker(a) != null) return false;
            var target = Get(a.LockTargetId);
            a.Missiles--;
            a.LockProgress = SimConfig.LockAfterShot;
            a.MissileCooldown = SimConfig.MissileLaunchCooldown;
            var m = new Missile
            {
                Id = _nextId++,
                Def = WeaponDefs.Missile,
                ShooterId = a.Id,
                Team = a.Team,
                TargetId = target.Id,
                Position = a.Position + a.Forward * 15f - a.Up * 3f,
                Direction = a.Forward,
                Speed = a.Speed,
                Quality = ShotQuality(a, target),
            };
            m.PrevPosition = m.Position;
            Missiles.Add(m);
            Emit(SimEventType.MissileLaunched, a.Id, target.Id, m.Position, $"{a.Name} fired at {target.Name}");
            return true;
        }

        private void FireGun(Aircraft a)
        {
            var g = WeaponDefs.Gun;
            a.GunCooldown = 1f / g.RoundsPerSecond;
            Vector3 dir = a.Forward;
            dir += a.Right * Random.Range(-g.SpreadRadians, g.SpreadRadians) + a.Up * Random.Range(-g.SpreadRadians, g.SpreadRadians);
            dir = Vector3.Normalize(dir);
            var pos = a.Position + a.Forward * 12f;
            Bullets.Add(new Bullet
            {
                Position = pos,
                PrevPosition = pos,
                Velocity = a.Velocity + dir * g.MuzzleSpeed,
                OwnerId = a.Id,
                Team = a.Team,
            });
        }

        /// <summary>
        /// Flares and chaff together. No dice: it beats every missile inside the window if you are breaking hard
        /// off the burner, and is wasted otherwise.
        /// </summary>
        private void PopCountermeasure(Aircraft a)
        {
            a.CmCooldown = SimConfig.CmCooldown;
            if (a.Countermeasures <= 0) { Emit(SimEventType.CountermeasureEmpty, a.Id, -1, a.Position, null); return; }
            a.Countermeasures--;

            bool incoming = false, beaten = false;
            foreach (var m in Missiles)
            {
                if (!m.Alive || !m.Tracking || m.TargetId != a.Id) continue;
                incoming = true;
                if (!a.BreakingHard || m.TimeToImpact(a) > SimConfig.CmWindow) continue;
                Defeat(m, "fooled by countermeasures");
                beaten = true;
            }
            bool wasted = incoming && !beaten;
            string why = a.Engine == EngineState.Burner ? "BURNER ON" : !a.BreakingHard ? "TURN HARDER" : "TOO EARLY";
            Emit(wasted ? SimEventType.CountermeasureWasted : SimEventType.Countermeasure, a.Id, -1, a.Position, wasted ? why : null);
        }

        private void UpdateSweep()
        {
            NextSweep = Time + SimConfig.SweepPeriod;
            foreach (var a in Aircraft)
            {
                var blips = Sweep[1 - a.Team];
                if (!a.Alive) blips.Remove(a.Id);
                else if (a.Altitude >= SimConfig.SweepFloor)
                    blips[a.Id] = new SweepBlip
                    {
                        Position = SimMath.Flat(a.Position),
                        Heading = SimMath.SafeNormalize(SimMath.Flat(a.Forward), SimMath.Forward),
                        Time = Time,
                    };
                else if (blips.TryGetValue(a.Id, out var old) && Time - old.Time > SimConfig.SweepMemory) blips.Remove(a.Id);
            }
            Emit(SimEventType.Sweep, -1, -1, Vector3.Zero, null);
        }

        private void StepMissiles(float dt)
        {
            foreach (var m in Missiles)
            {
                if (!m.Alive) continue;
                m.PrevPosition = m.Position;
                m.Age += dt;
                var target = Get(m.TargetId);
                var shooter = Get(m.ShooterId);
                if (target == null || !target.Alive) m.Tracking = false;

                Vector3 accelCmd = Vector3.Zero; // lateral acceleration demand (m/s²)
                if (m.Tracking)
                {
                    Vector3 to = target.Position - m.Position;
                    bool inCone = SimMath.Angle(m.Direction, to) <= m.Def.SeekerHalfAngle * SimMath.Deg2Rad;
                    if (inCone) m.OutOfConeTime = 0f;
                    else if ((m.OutOfConeTime += dt) > m.Def.SeekerMemory) Defeat(m, "overshot");

                    if (m.Tracking && target.BreakingHard && m.TimeToImpact(target) <= SimConfig.ShakeWindow &&
                        (m.Shake += dt) >= ShakeNeeded(m, target)) Defeat(m, "shaken by the turn");

                    if (m.Tracking)
                    {
                        // Proportional navigation (zero-effort-miss form): steer so the line of sight stops rotating.
                        Vector3 rel = to;
                        Vector3 relVel = target.Velocity - m.Velocity;
                        Vector3 losDir = SimMath.SafeNormalize(rel, m.Direction);
                        float closing = Math.Max(50f, -Vector3.Dot(relVel, losDir));
                        float tgo = SimMath.Clamp(rel.Length() / closing, 0.05f, 30f);
                        Vector3 zem = rel + relVel * tgo;
                        Vector3 zemPerp = zem - Vector3.Dot(zem, losDir) * losDir;
                        accelCmd = zemPerp * (m.Def.NavConstant / (tgo * tgo));
                    }
                }

                // Steering: lateral acceleration limited by max g; pulling bleeds energy.
                Vector3 aPerp = accelCmd - Vector3.Dot(accelCmd, m.Direction) * m.Direction;
                float maxA = m.Def.MaxG * SimMath.G;
                float aMag = Math.Min(aPerp.Length(), maxA);
                if (aMag > 1e-3f)
                {
                    float turn = aMag / Math.Max(m.Speed, 50f) * dt;
                    m.Direction = SimMath.RotateTowards(m.Direction, Vector3.Normalize(aPerp), turn);
                }
                float pull = aMag / maxA;

                float thrust = m.Age < m.Def.BoostTime ? m.Def.BoostAccel : 0f;
                float accel = thrust - m.Def.DragK * m.Speed * m.Speed - m.Def.TurnBleed * pull * pull - SimMath.G * m.Direction.Y;
                float newSpeed = Math.Max(0f, m.Speed + accel * dt);
                m.Position += m.Direction * ((m.Speed + newSpeed) * 0.5f * dt);
                m.Speed = newSpeed;

                // Fuse.
                if (target != null && target.Alive && m.Tracking &&
                    SimMath.ClosestApproach(m.PrevPosition, m.Position, target.PrevPosition, target.Position) <= m.Def.FuseRadius)
                {
                    m.Alive = false;
                    Emit(SimEventType.MissileHit, m.ShooterId, target.Id, m.Position, $"{m.Def.Name} hit {target.Name}");
                    Damage(target, m.Def.Damage, shooter, m.Def.Name);
                    continue;
                }

                if (m.Position.Y <= 0f) { m.Alive = false; Emit(SimEventType.MissileDefeated, m.ShooterId, m.TargetId, m.Position, "hit the ground"); }
                else if (m.Age > m.Def.MaxAge) { m.Alive = false; Emit(SimEventType.MissileDefeated, m.ShooterId, m.TargetId, m.Position, "timed out"); }
                else if (m.Age > m.Def.BoostTime && m.Speed < m.Def.MinSpeed) { m.Alive = false; Emit(SimEventType.MissileDefeated, m.ShooterId, m.TargetId, m.Position, "ran out of energy"); }
            }
            Missiles.RemoveAll(m => !m.Alive);
        }

        private void Defeat(Missile m, string reason)
        {
            if (!m.Tracking) return;
            m.Tracking = false;
            Emit(SimEventType.MissileDefeated, m.ShooterId, m.TargetId, m.Position, reason);
        }

        private void StepBullets(float dt)
        {
            var g = WeaponDefs.Gun;
            for (int i = Bullets.Count - 1; i >= 0; i--)
            {
                var b = Bullets[i];
                b.PrevPosition = b.Position;
                b.Velocity += new Vector3(0, -SimMath.G * dt, 0);
                b.Position += b.Velocity * dt;
                b.Age += dt;
                bool remove = b.Age > g.Lifetime || b.Position.Y < 0;
                if (!remove)
                {
                    foreach (var a in Aircraft)
                    {
                        if (!a.Alive || a.Team == b.Team) continue;
                        if (SimMath.ClosestApproach(b.PrevPosition, b.Position, a.PrevPosition, a.Position) <= g.HitRadius)
                        {
                            remove = true;
                            Emit(SimEventType.GunHit, b.OwnerId, a.Id, b.Position, null);
                            float rear = (Vector3.Dot(a.Forward, SimMath.SafeNormalize(b.Velocity, a.Forward)) + 1f) * 0.5f;
                            Damage(a, g.Damage * SimMath.Lerp(g.HeadOnDamage, 1f, rear * 4f), Get(b.OwnerId), "guns");
                            break;
                        }
                    }
                }
                if (remove) Bullets.RemoveAt(i);
                else Bullets[i] = b;
            }
        }

        private void Damage(Aircraft target, float amount, Aircraft source, string weapon)
        {
            if (!target.Alive) return;
            target.Health -= amount;
            if (target.Health <= 0f) Kill(target, source, weapon);
        }

        private void Kill(Aircraft a, Aircraft killer, string cause)
        {
            if (!a.Alive) return;
            a.Alive = false;
            a.Health = 0f;
            a.DeathCause = killer != null ? $"{killer.Name} ({cause})" : cause;
            if (killer != null && killer.Team != a.Team) killer.Kills++;
            string text = killer != null ? $"{killer.Name} [{TeamName(killer.Team)}] killed {a.Name} [{TeamName(a.Team)}] with {cause}"
                                         : $"{a.Name} [{TeamName(a.Team)}] {cause}";
            Emit(SimEventType.Kill, killer?.Id ?? -1, a.Id, a.Position, text);
        }

        private void CheckMatchOver()
        {
            int a0 = AliveCount(0), a1 = AliveCount(1);
            bool over = a0 == 0 || a1 == 0 || Time >= TimeLimit;
            if (!over) return;
            State = MatchState.Over;
            Winner = a0 > a1 ? 0 : (a1 > a0 ? 1 : -1);
            Emit(SimEventType.MatchOver, -1, -1, Vector3.Zero, Winner < 0 ? "Draw" : $"{TeamName(Winner)} team wins");
        }

        public static string TeamName(int team) => team == 0 ? "Blue" : "Red";

        private void Emit(SimEventType type, int actor, int target, Vector3 pos, string text)
        {
            Events.Add(new SimEvent { Type = type, Time = Time, ActorId = actor, TargetId = target, Position = pos, Text = text });
        }
    }
}
