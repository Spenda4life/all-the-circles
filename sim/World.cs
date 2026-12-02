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
            a.Input.Throttle = 0.85f;
            Aircraft.Add(a);
            return a;
        }

        /// <summary>
        /// Standard match layout: teams start 24 km apart facing each other at 5–6 km altitude.
        /// AWACS start further back and higher. Every aircraft gets a bot unless a pilot is assigned afterwards.
        /// </summary>
        public static World CreateMatch(IList<AircraftType> team0, IList<AircraftType> team1, int seed)
        {
            var w = new World(seed);
            w.SpawnTeam(team0, 0);
            w.SpawnTeam(team1, 1);
            Sensors.Update(w);
            return w;
        }

        private void SpawnTeam(IList<AircraftType> types, int team)
        {
            float side = team == 0 ? -1f : 1f;
            Vector3 forward = new Vector3(0, 0, -side);
            int fighterIndex = 0;
            for (int i = 0; i < types.Count; i++)
            {
                var type = types[i];
                float lateral, depth, alt;
                if (type == AircraftType.Awacs)
                {
                    lateral = Random.Range(-1500f, 1500f);
                    depth = 20000f;
                    alt = 8000f;
                }
                else
                {
                    int slot = fighterIndex++;
                    lateral = (slot - (types.Count - 1) * 0.5f) * 1500f + Random.Range(-300f, 300f);
                    depth = 12000f + Random.Range(-500f, 500f);
                    alt = 5000f + Random.Range(0f, 1000f);
                }
                var pos = new Vector3(lateral, alt, side * depth);
                var def = AircraftDefs.Get(type);
                float speed = Math.Min(def.MaxSpeed * 0.8f, def.CornerSpeed * 1.3f);
                Spawn(type, team, pos, forward, speed, new BotBrain(Random.NextUInt().GetHashCode()));
            }
        }

        // ------------------------------------------------------------------ queries

        public Aircraft Get(int id)
        {
            if (id < 0) return null;
            foreach (var a in Aircraft) if (a.Id == id) return a;
            return null;
        }

        public bool HasLiveDatalinkHub(int team)
        {
            foreach (var a in Aircraft) if (a.Alive && a.Team == team && a.Def.DatalinkHub) return true;
            return false;
        }

        /// <summary>True if this team's AWACS is alive and close enough to see the missile.</summary>
        public bool TeamTracksMissile(int team, Missile m)
        {
            foreach (var a in Aircraft)
                if (a.Alive && a.Team == team && a.Def.DatalinkHub &&
                    Vector3.Distance(a.Position, m.Position) <= a.Def.RadarRange * SimConfig.AwacsMissileTrackFraction)
                    return true;
            return false;
        }

        public int AliveCount(int team)
        {
            int n = 0;
            foreach (var a in Aircraft) if (a.Alive && a.Team == team) n++;
            return n;
        }

        /// <summary>Why a radar shot isn't possible right now (null = good to go).</summary>
        public string RadarShotBlocker(Aircraft a, Aircraft target)
        {
            if (a.RadarMissiles <= 0) return "NO RADAR MISSILES";
            if (target == null || !target.Alive) return "NO LOCK";
            if (!a.KnownContacts.Contains(target.Id)) return "NO LOCK";
            if (!Sensors.CanSupport(this, a, target)) return "NO RADAR TRACK";
            float d = Vector3.Distance(a.Position, target.Position);
            if (d > WeaponDefs.Radar.MaxLaunchRange) return "OUT OF RANGE";
            if (d < WeaponDefs.Radar.MinLaunchRange) return "TOO CLOSE";
            return null;
        }

        /// <summary>
        /// Max IR launch range against a target from this aspect. Shots from behind (into the
        /// engines) reach full range, and head-on shots about half of it.
        /// </summary>
        public static float IrRangeFor(Aircraft shooter, Aircraft target)
        {
            Vector3 los = SimMath.SafeNormalize(target.Position - shooter.Position, SimMath.Forward);
            float rearAspect = (Vector3.Dot(target.Forward, los) + 1f) * 0.5f; // 1 = directly behind
            return WeaponDefs.IR.MaxLaunchRange * (0.5f + 0.5f * rearAspect);
        }

        public bool IrCanTrack(Aircraft a, Aircraft target)
        {
            if (target == null || !target.Alive || target.Team == a.Team) return false;
            Vector3 to = target.Position - a.Position;
            float d = to.Length();
            if (d < WeaponDefs.IR.MinLaunchRange || d > IrRangeFor(a, target)) return false;
            return SimMath.Angle(a.Forward, to) <= 20f * SimMath.Deg2Rad;
        }

        /// <summary>The IR missile seeker's pick: the locked target if trackable, else the closest enemy in the cone.</summary>
        public Aircraft IrTarget(Aircraft a)
        {
            var locked = Get(a.LockedTargetId);
            if (IrCanTrack(a, locked)) return locked;
            Aircraft best = null;
            float bestD = float.MaxValue;
            foreach (var b in Aircraft)
            {
                if (!IrCanTrack(a, b)) continue;
                float d = Vector3.Distance(a.Position, b.Position);
                if (d < bestD) { bestD = d; best = b; }
            }
            return best;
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
                input.FireMissile = input.CycleMissile = input.CycleTarget = false;
                input.HasTargetRequest = input.Flare = input.Chaff = input.Ability = false;
                a.Pilot?.Think(this, a, dt, ref input);
                a.Input = input;
            }

            // 2. Actions, then flight.
            foreach (var a in Aircraft)
            {
                if (!a.Alive) continue;
                HandleActions(a, dt);
                FlightModel.Step(a, a.Input, dt);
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

            // 5. Sensors for next tick, then win check.
            Sensors.Update(this);
            CheckMatchOver();
        }

        private void HandleActions(Aircraft a, float dt)
        {
            ref ControlInput c = ref a.Input;
            a.GunCooldown -= dt;
            a.MissileCooldown -= dt;
            a.CountermeasureCooldown -= dt;
            a.BayOpenTimer -= dt;
            a.JamTimer -= dt;
            a.JamCooldown -= dt;

            if (c.HasTargetRequest)
                a.LockedTargetId = c.TargetRequest >= 0 && a.KnownContacts.Contains(c.TargetRequest) ? c.TargetRequest : -1;
            if (c.CycleTarget) CycleTarget(a);

            if (c.CycleMissile)
            {
                var other = a.SelectedMissile == MissileKind.Radar ? MissileKind.IR : MissileKind.Radar;
                if (a.MissilesOf(other) > 0) a.SelectedMissile = other;
            }
            if (a.MissilesOf(a.SelectedMissile) <= 0)
            {
                var other = a.SelectedMissile == MissileKind.Radar ? MissileKind.IR : MissileKind.Radar;
                if (a.MissilesOf(other) > 0) a.SelectedMissile = other;
            }

            if (c.FireMissile && a.MissileCooldown <= 0f) TryFireMissile(a, a.SelectedMissile);
            if (c.FireGun && a.GunRounds > 0 && a.GunCooldown <= 0f) FireGun(a);

            if (c.Flare && a.Flares > 0 && a.CountermeasureCooldown <= 0f) DeployFlare(a);
            if (c.Chaff && a.Chaff > 0 && a.CountermeasureCooldown <= 0f) DeployChaff(a);

            if (c.Ability && a.Def.CanJam && a.JamCooldown <= 0f)
            {
                a.JamTimer = SimConfig.JamDuration;
                a.JamCooldown = SimConfig.JamCooldown;
                Emit(SimEventType.Jam, a.Id, -1, a.Position, a.Name + " is jamming");
            }
        }

        private void CycleTarget(Aircraft a)
        {
            var list = new List<Aircraft>();
            foreach (var id in a.KnownContacts) { var t = Get(id); if (t != null && t.Alive) list.Add(t); }
            if (list.Count == 0) { a.LockedTargetId = -1; return; }
            list.Sort((x, y) => Vector3.DistanceSquared(a.Position, x.Position).CompareTo(Vector3.DistanceSquared(a.Position, y.Position)));
            int idx = list.FindIndex(t => t.Id == a.LockedTargetId);
            a.LockedTargetId = list[(idx + 1) % list.Count].Id;
        }

        public bool TryFireMissile(Aircraft a, MissileKind kind)
        {
            Aircraft target;
            if (kind == MissileKind.Radar)
            {
                target = Get(a.LockedTargetId);
                if (RadarShotBlocker(a, target) != null) return false;
                a.RadarMissiles--;
            }
            else
            {
                if (a.IrMissiles <= 0) return false;
                target = IrTarget(a);
                if (target == null) return false;
                a.IrMissiles--;
            }

            var def = WeaponDefs.For(kind);
            var m = new Missile
            {
                Id = _nextId++,
                Def = def,
                ShooterId = a.Id,
                Team = a.Team,
                TargetId = target.Id,
                Position = a.Position + a.Forward * 15f - a.Up * 3f,
                Direction = a.Forward,
                Speed = a.Speed,
                LastKnownPos = target.Position,
                LastKnownVel = target.Velocity,
                LastKnownTime = Time,
                Supported = kind == MissileKind.Radar,
            };
            m.PrevPosition = m.Position;
            Missiles.Add(m);
            a.MissileCooldown = SimConfig.MissileLaunchCooldown;
            if (a.Def.Signature < 1f) a.BayOpenTimer = SimConfig.BayOpenTime;
            Emit(SimEventType.MissileLaunched, a.Id, target.Id, m.Position, $"{a.Name} fired {def.Name} at {target.Name}");
            return true;
        }

        private void FireGun(Aircraft a)
        {
            var g = WeaponDefs.Gun;
            a.GunCooldown = 1f / g.RoundsPerSecond;
            a.GunRounds--;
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

        private void DeployFlare(Aircraft a)
        {
            a.Flares--;
            a.CountermeasureCooldown = SimConfig.CountermeasureCooldown;
            Emit(SimEventType.Flare, a.Id, -1, a.Position, null);
            foreach (var m in Missiles)
            {
                if (!m.Alive || !m.Tracking || m.TargetId != a.Id || m.Kind != MissileKind.IR) continue;
                if (Vector3.Distance(m.Position, a.Position) > 4000f) continue;
                // Flares work best against head-on shots; a seeker staring up the tailpipe holds on.
                Vector3 los = SimMath.SafeNormalize(a.Position - m.Position, SimMath.Forward);
                float frontAspect = (1f - Vector3.Dot(a.Forward, los)) * 0.5f; // 1 = missile coming at our nose
                float chance = m.Def.DecoyChance * 0.6f + 0.45f * frontAspect;
                if (Random.Chance(chance)) Defeat(m, "decoyed by flare");
            }
        }

        private void DeployChaff(Aircraft a)
        {
            a.Chaff--;
            a.CountermeasureCooldown = SimConfig.CountermeasureCooldown;
            Emit(SimEventType.Chaff, a.Id, -1, a.Position, null);
            foreach (var m in Missiles)
            {
                if (!m.Alive || !m.Tracking || m.TargetId != a.Id || m.Kind != MissileKind.Radar) continue;
                // Chaff is a stationary cloud. It's convincing when the jet is beaming (also stationary in doppler).
                bool beaming = Sensors.IsNotched(m.Position, a, m.Def.NotchSpeed * 2.5f);
                float chance = beaming ? 0.15f : m.Def.DecoyChance;
                if (Random.Chance(chance)) Defeat(m, "decoyed by chaff");
            }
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
                    float dist = to.Length();
                    bool inCone = SimMath.Angle(m.Direction, to) <= m.Def.SeekerHalfAngle * SimMath.Deg2Rad;
                    bool fresh = false;

                    if (m.Kind == MissileKind.IR)
                    {
                        if (inCone && dist < SimConfig.IrMaxSeekerRange) { fresh = true; m.OutOfConeTime = 0f; }
                        else if ((m.OutOfConeTime += dt) > SimConfig.SeekerMemory) Defeat(m, "lost the heat signature");
                    }
                    else
                    {
                        if (!m.Active && dist <= m.Def.ActiveRange && inCone) m.Active = true;
                        if (m.Active)
                        {
                            bool notched = Sensors.IsNotched(m.Position, target, m.Def.NotchSpeed);
                            if (!inCone)
                            {
                                if ((m.OutOfConeTime += dt) > SimConfig.SeekerMemory) Defeat(m, "target left the seeker");
                            }
                            else if (notched)
                            {
                                m.NotchTime += dt;
                                if (m.NotchTime >= m.Def.NotchTimeToBreak) Defeat(m, "notched");
                            }
                            else
                            {
                                m.NotchTime = 0f;
                                m.OutOfConeTime = 0f;
                                fresh = true;
                            }
                        }
                        else
                        {
                            m.Supported = Sensors.CanSupport(this, shooter ?? FindTeamHub(m.Team), target);
                            fresh = m.Supported;
                        }
                    }

                    if (fresh)
                    {
                        m.LastKnownPos = target.Position;
                        m.LastKnownVel = target.Velocity;
                        m.LastKnownTime = Time;
                    }

                    if (m.Tracking)
                    {
                        // Proportional navigation (zero-effort-miss form): steer so the line of sight stops rotating.
                        Vector3 estPos = m.LastKnownPos + m.LastKnownVel * (Time - m.LastKnownTime);
                        Vector3 rel = estPos - m.Position;
                        Vector3 relVel = m.LastKnownVel - m.Velocity;
                        Vector3 losDir = SimMath.SafeNormalize(rel, m.Direction);
                        float closing = Math.Max(50f, -Vector3.Dot(relVel, losDir));
                        float tgo = SimMath.Clamp(rel.Length() / closing, 0.05f, 30f);
                        Vector3 zem = rel + relVel * tgo;
                        Vector3 zemPerp = zem - Vector3.Dot(zem, losDir) * losDir;
                        accelCmd = zemPerp * (SimConfig.NavConstant / (tgo * tgo));

                        // Unsupported radar missile reaching the predicted area: turn the seeker on.
                        if (m.Kind == MissileKind.Radar && !m.Active && !fresh && rel.Length() < m.Def.ActiveRange && inCone)
                            m.Active = true;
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

        private Aircraft FindTeamHub(int team)
        {
            foreach (var a in Aircraft) if (a.Alive && a.Team == team && a.Def.DatalinkHub) return a;
            return null;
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
                            Damage(a, g.Damage, Get(b.OwnerId), "guns");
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
