using System;
using System.Collections.Generic;
using System.Numerics;
using AllTheCircles.Sim.Flight;

namespace AllTheCircles.Sim
{
    public enum MatchState
    {
        Running,
        Over,
    }

    /// <summary>
    /// The whole simulation. Pure C#, no engine types, fixed timestep. The Godot layer (and later a dedicated server) just
    /// calls <see cref="Tick"/> and reads the state back. Pilots decide at 60 Hz; the jets fly at 240 Hz in between.
    /// </summary>
    public sealed class World
    {
        public const int FlightSteps = 4; // FlightBody steps per tick: 60 Hz x 4 = 240 Hz
        public const int MissileSteps = 2;

        public readonly List<Aircraft> Aircraft = new List<Aircraft>();
        public readonly List<Missile> Missiles = new List<Missile>();
        public readonly List<Flare> Flares = new List<Flare>();
        public readonly List<Bullet> Bullets = new List<Bullet>();
        public readonly List<SimEvent> Events = new List<SimEvent>();
        public readonly SimRandom Random;
        /// <summary>The ground. Null means flat sea everywhere.</summary>
        public Terrain Terrain;
        /// <summary>
        /// Past jet positions, for lag compensation: a gun round with a <see cref="Bullet.Rewind"/> is hit-tested against the
        /// jets where they were that long ago. Null (a local match): rounds hit jets where they are.
        /// </summary>
        public IPoseHistory History;

        /// <summary>Ticks run since the match began. The clock counts these, so it never drifts.</summary>
        public int Ticks;
        /// <summary>
        /// Match clock in seconds, derived from <see cref="Ticks"/> (the sim always ticks at <see cref="SimConfig.TickRate"/>).
        /// A float summed every tick drifted tenths of a second over a match (#27). Setting it (a network snapshot)
        /// sets the tick count to the nearest tick.
        /// </summary>
        public float Time
        {
            get => (float)(Ticks / (double)SimConfig.TickRate);
            set => Ticks = (int)Math.Round(value * (double)SimConfig.TickRate);
        }
        public MatchState State = MatchState.Running;
        public int Winner = -1; // the winning team; -1 = draw / undecided
        /// <summary>Every jet for itself (<see cref="CreateFreeForAll"/>): each is a team of one, numbered as its id.</summary>
        public bool FreeForAll { get; private set; }
        /// <summary>Teams in the match: two, or in a free-for-all one per jet.</summary>
        public int Teams { get; private set; } = 2;
        /// <summary>The most teams a match can have: a full free-for-all.</summary>
        public const int MaxTeams = 8;
        /// <summary>Team 0's heading at the start, radians (<see cref="StartSpot"/>).</summary>
        public float StartHeading { get; private set; }
        public float TimeLimit = SimConfig.TimeLimit;
        /// <summary>The kill cause of a jet hit by a SAM site's missile.</summary>
        public const string SamKill = "fell to the SAMs";

        /// <summary>Per team: last ground-radar return on each enemy.</summary>
        public readonly Dictionary<int, SweepBlip>[] Sweep = new Dictionary<int, SweepBlip>[MaxTeams];
        public float NextSweep = SimConfig.SweepFirst;

        private int _nextId;

        public World(int seed, Terrain terrain = null)
        {
            Random = new SimRandom(seed);
            Terrain = terrain;
            for (int t = 0; t < Sweep.Length; t++) Sweep[t] = new Dictionary<int, SweepBlip>();
        }

        /// <summary>What a jet would hit here: the ground or the sea.</summary>
        public float Surface(float x, float z) => Terrain != null ? Terrain.Surface(x, z) : 0f;
        public float Surface(Vector3 p) => Surface(p.X, p.Z);

        // ------------------------------------------------------------------ setup

        public Aircraft Spawn(AircraftType type, int team, Vector3 position, Vector3 forward, float speed, IPilot pilot)
        {
            var a = new Aircraft(_nextId++, team, AircraftDefs.Get(type)) { Pilot = pilot };
            a.Body.Reset(position, forward, speed);
            a.UpdateStores(); // after Reset: every start so far was trimmed without the weapons' weight, and that is what was measured
            a.PrevPosition = a.Position;
            a.PrevRotation = a.Rotation;
            a.Clearance = position.Y - Surface(position);
            Aircraft.Add(a);
            return a;
        }

        /// <summary>
        /// Standard match layout: teams start 30 km apart, facing each other.
        /// Every aircraft gets a bot unless a pilot is assigned afterwards.
        /// </summary>
        public static World CreateMatch(IList<AircraftType> team0, IList<AircraftType> team1, int seed, Terrain terrain = null, float heading = 0f)
        {
            var w = new World(seed, terrain) { StartHeading = heading };
            // Both teams at the height the higher ground asks for, so neither has the height on the other.
            float altitude = Math.Max(w.TeamAltitude(team0.Count, 0), w.TeamAltitude(team1.Count, 1));
            w.SpawnTeam(team0, 0, altitude);
            w.SpawnTeam(team1, 1, altitude);
            Sensors.Update(w);
            return w;
        }

        /// <summary>
        /// Free-for-all layout: the jets start evenly round a circle as wide as the teams' start distance, all facing its
        /// middle, so nobody starts behind anybody. Who starts next to whom is drawn from the seed.
        /// </summary>
        public static World CreateFreeForAll(IList<AircraftType> jets, int seed, Terrain terrain = null, float heading = 0f)
        {
            if (jets.Count > MaxTeams) throw new ArgumentException($"a free-for-all takes at most {MaxTeams} jets");
            var w = new World(seed, terrain) { FreeForAll = true, Teams = jets.Count, StartHeading = heading };
            var place = new int[jets.Count];
            for (int i = 0; i < place.Length; i++) place[i] = i;
            for (int i = place.Length - 1; i > 0; i--)
            {
                int j = (int)(w.Random.NextUInt() % (uint)(i + 1));
                (place[i], place[j]) = (place[j], place[i]);
            }
            var outwards = new Vector3[jets.Count];
            for (int i = 0; i < outwards.Length; i++) outwards[i] = SimMath.Yaw(-SimMath.Forward, heading + place[i] * 2f * MathF.PI / jets.Count);
            // Round the circle some jets may start over mountains: then everyone starts higher, so nobody has the height on anybody.
            float altitude = SimConfig.SpawnAltitude;
            foreach (var o in outwards) altitude = Math.Max(altitude, w.ClearAltitude(o * SimConfig.SpawnDepth, -o));
            for (int i = 0; i < jets.Count; i++)
            {
                Vector3 outward = outwards[i];
                var pos = outward * SimConfig.SpawnDepth + new Vector3(0, altitude, 0);
                w.Spawn(jets[i], i, pos, -outward, SimConfig.SpawnSpeed, new BotBrain(w.Random.NextUInt().GetHashCode()));
            }
            Sensors.Update(w);
            return w;
        }

        /// <summary>The start height, or more where the ground under and ahead of this start asks for it.</summary>
        private float ClearAltitude(Vector3 start, Vector3 forward)
        {
            float altitude = SimConfig.SpawnAltitude;
            for (float d = 0f; d <= SimConfig.SpawnClearRun; d += Flight.Terrain.Cell)
                altitude = Math.Max(altitude, Surface(start + forward * d) + SimConfig.SpawnClearance);
            return altitude;
        }

        /// <summary>The spots start teams over low ground, but only at the normal distance: a shorter one can put them in the mountains.</summary>
        private float TeamAltitude(int count, int team)
        {
            float altitude = SimConfig.SpawnAltitude;
            for (int i = 0; i < count; i++) altitude = Math.Max(altitude, ClearAltitude(TeamPlace(i, count, team, 0f, 0f), TeamForward(team)));
            return altitude;
        }

        private Vector3 TeamForward(int team) => SimMath.Yaw(new Vector3(0, 0, team == 0 ? 1f : -1f), StartHeading);

        /// <summary>Left to right as the team faces, the order the plans' places run in (Plans.Abreast), so nobody starts by crossing a teammate.</summary>
        private Vector3 TeamPlace(int i, int count, int team, float jitter, float altitude)
        {
            float side = team == 0 ? -1f : 1f;
            float lateral = -side * (i - (count - 1) * 0.5f) * SimConfig.SpawnSpacing + jitter;
            return SimMath.Yaw(new Vector3(lateral, altitude, side * SimConfig.SpawnDepth), StartHeading);
        }

        private void SpawnTeam(IList<AircraftType> types, int team, float altitude)
        {
            for (int i = 0; i < types.Count; i++)
            {
                var pos = TeamPlace(i, types.Count, team, Random.Range(-30f, 30f), altitude);
                Spawn(types[i], team, pos, TeamForward(team), SimConfig.SpawnSpeed, new BotBrain(Random.NextUInt().GetHashCode()));
            }
        }

        // ------------------------------------------------------------------ queries

        public Aircraft Get(int id)
        {
            if (id < 0) return null;
            foreach (var a in Aircraft) if (a.Id == id) return a;
            return null;
        }

        public Flare GetFlare(int id)
        {
            foreach (var f in Flares) if (f.Id == id) return f;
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
            if (t == null || !t.Alive || a.LockThreat <= 0f) return "NO LOCK";
            return null; // a shot on the growl is allowed: it just leaves with little threat
        }

        // ------------------------------------------------------------------ tick

        public void Tick(float dt)
        {
            if (State == MatchState.Over) return;
            Ticks++;

            // 1. Pilots decide.
            foreach (var a in Aircraft)
            {
                if (!a.Alive) continue;
                var input = a.Input;
                input.FireMissile = false;
                input.Designated = 0; // picked afresh every tick, so whoever takes a seat over doesn't keep the last pilot's
                a.Pilot?.Think(this, a, dt, ref input);
                a.Input = input;
            }

            // 2. Weapons fire, then the jets fly.
            foreach (var a in Aircraft)
            {
                if (!a.Alive) continue;
                HandleActions(a, dt);
                a.ThreatPrevVelocity = a.Velocity;
                a.ThreatPrevEnergy = SpecificEnergy(a);
                a.Fly(dt);
            }

            // 3. Everything else that flies. Threat first: what each jet's flying took off the missiles on it.
            StepMissileThreat(dt);
            StepFlares(dt);
            for (int i = 0; i < MissileSteps; i++) StepMissiles(dt / MissileSteps);
            Missiles.RemoveAll(m => !m.Alive);
            StepBullets(dt);

            // 4. Mid-airs, ground and SAM sites.
            CheckCollisions();
            foreach (var a in Aircraft)
            {
                if (!a.Alive) continue;
                a.Clearance = a.Position.Y - Surface(a.Position);
                if (a.Clearance <= SimConfig.CrashClearance) Kill(a, null, Terrain == null || Terrain.Height(a.Position.X, a.Position.Z) <= 0f ? "went into the sea" : "hit the ground");
                UpdateSams(a, dt);
            }

            if (Time >= NextSweep) UpdateSweep();

            // 5. Seekers and sensors for next tick, then win check.
            foreach (var a in Aircraft) UpdateBaseThreat(a, dt);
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
            a.FlareCooldown -= dt;

            if (c.FireGun && !a.GunOverheated && a.Rounds != 0)
            {
                a.GunHeat += dt / g.SecondsToOverheat;
                if (a.GunHeat >= 1f) { a.GunHeat = 1f; a.GunOverheated = true; }
                while (a.GunCooldown <= 0f && a.Rounds != 0)
                {
                    FireGun(a, -a.GunCooldown);
                    a.GunCooldown += 1f / g.RoundsPerSecond;
                    if (a.Rounds > 0) a.Rounds--;
                }
            }
            else
            {
                a.GunCooldown = Math.Max(a.GunCooldown, 0f);
                a.GunHeat = Math.Max(0f, a.GunHeat - dt / g.SecondsToCool);
                if (a.GunHeat <= g.ResumeHeat) a.GunOverheated = false;
            }

            if (c.FireMissile) TryFireMissile(a);
            if (c.Flares && a.FlareCooldown <= 0f) DropFlares(a);
        }

        // ------------------------------------------------------------------ threat before the shot

        /// <summary>A jet's own threat: it builds for as long as the afterburner is held, and cools once off.</summary>
        private static void UpdateBaseThreat(Aircraft a, float dt)
        {
            var th = WeaponDefs.Threat;
            if (!a.Alive) { a.BaseThreat = 0f; return; }
            a.BaseThreat = a.Body.Burner
                ? Math.Min(th.MaxBase, a.BaseThreat + th.BurnerBuild * dt)
                : Math.Max(0f, a.BaseThreat - th.BurnerCool * dt);
        }

        /// <summary>
        /// Threat built by one jet on the enemy it has designated, and on no other (owner, 2026-12-23): while that enemy is
        /// inside the cone off the nose and within range, from any aspect. On anyone else, and out of the cone, it drains.
        /// A shot fired now would carry it plus what this jet sees of the enemy's base threat (<see cref="BaseSeen"/>).
        /// </summary>
        private void UpdateLock(Aircraft a, float dt)
        {
            var th = WeaponDefs.Threat;
            if (!a.Alive) { a.Built.Clear(); a.LockTargetId = -1; a.LockThreat = a.LockProgress = 0f; a.LockInRange = false; return; }
            Aircraft best = null;
            float most = 0f;
            int picked = a.Input.Designated > 0 ? a.ContactId(a.Input.Designated - 1) : -1;
            foreach (var b in Aircraft)
            {
                if (b == a || b.Team == a.Team) continue;
                if (!b.Alive) { a.Built.Remove(b.Id); continue; }
                a.Built.TryGetValue(b.Id, out float built);
                bool mine = picked >= 0 && a.ContactId(b.Id) == picked; // a tight formation is one contact: designating it means any jet in it
                float rate = mine ? BuildRate(a, b) : 0f;
                built = rate > 0f ? Math.Min(th.MaxBuilt, built + rate * dt) : Math.Max(0f, built - th.Drain * dt);
                if (built > 0f) a.Built[b.Id] = built; else a.Built.Remove(b.Id);
                if (mine && built > most) { most = built; best = b; }
            }
            if (a.Missiles <= 0) best = null;
            if (best == null || best.Id != a.LockTargetId) { a.LockInRange = false; a.NextEnvelope = 0f; }
            a.LockTargetId = best?.Id ?? -1;
            a.LockThreat = best != null ? Math.Min(th.MaxMissile, BaseSeen(a, best) + most) : 0f;
            a.LockProgress = SimMath.Clamp01(a.LockThreat / Math.Max(th.ShotLine, 1f));
            if (best == null) return;
            if (Time >= a.NextEnvelope)
            {
                a.NextEnvelope = Time + 0.25f;
                a.LockInRange = MissileFlight.InRange(a.MissileKind, a, best);
            }
        }

        /// <summary>
        /// Threat per second that <paramref name="a"/> builds on <paramref name="t"/> right now: 0 unless t is in the cone and in
        /// range. The full rate is from dead astern at no distance; it falls with the angle off the tail, to
        /// <see cref="ThreatDef.BuildNose"/> of it head-on (<see cref="AspectShare"/>), and in a straight line with distance, to <see cref="ThreatDef.BuildFar"/> of it at the range limit.
        /// </summary>
        public static float BuildRate(Aircraft a, Aircraft t)
        {
            var th = WeaponDefs.Threat;
            Vector3 to = t.Position - a.Position;
            float d = to.Length();
            if (d > th.Range || d < 1f || SimMath.Angle(a.Forward, to) > th.Cone * SimMath.Deg2Rad) return 0f;
            return th.BuildAstern * AspectShare(a, t) * SimMath.Lerp(1f, th.BuildFar, d / th.Range);
        }

        /// <summary>1 from dead astern of <paramref name="t"/>, falling along <see cref="ThreatDef.BuildCurve"/> to <see cref="ThreatDef.BuildNose"/> head-on.</summary>
        private static float AspectShare(Aircraft a, Aircraft t) => AspectShare(SimMath.Angle(t.Forward, a.Position - t.Position));

        /// <summary>The same for an angle off the target's nose, in radians.</summary>
        public static float AspectShare(float offNose) =>
            SimMath.Lerp(WeaponDefs.Threat.BuildNose, 1f, MathF.Pow(offNose / MathF.PI, WeaponDefs.Threat.BuildCurve));

        /// <summary>
        /// How much of <paramref name="t"/>'s base threat a shot from <paramref name="a"/> gets: all of it from behind, little
        /// from ahead, where the flame is hidden. In full from ahead, two jets on the burner would trade missiles before every pass.
        /// </summary>
        public static float BaseSeen(Aircraft a, Aircraft t) => t.BaseThreat * AspectShare(a, t);

        /// <summary>Energy per unit mass: speed and height together, so a climb is not counted as energy spent.</summary>
        private static float SpecificEnergy(Aircraft a) => 0.5f * a.Velocity.LengthSquared() + SimMath.G * a.Position.Y;

        /// <summary>
        /// Each missile homing on its target: the target's burner feeds it, the target's turning and the energy it bleeds take
        /// it off. At zero the lock breaks and it misses.
        /// </summary>
        private void StepMissileThreat(float dt)
        {
            var th = WeaponDefs.Threat;
            foreach (var a in Aircraft)
            {
                a.DefendRate = 0f;
                if (!a.Alive || dt <= 0f) continue;
                float turn = SimMath.Angle(a.ThreatPrevVelocity, a.Velocity) * SimMath.Rad2Deg / dt;
                float bled = Math.Max(0f, (a.ThreatPrevEnergy - SpecificEnergy(a)) / dt) / Math.Max(a.Speed, 50f);
                bled = Math.Max(0f, bled - a.Body.BrakeDeceleration); // what the speed brake takes shakes nothing off: that is for turning and climbing
                a.DefendRate = th.TurnDrain * turn + th.EnergyDrain * bled;
            }
            foreach (var m in Missiles)
            {
                if (!m.Alive || !m.Homing(m.TargetId)) continue;
                var t = Get(m.TargetId);
                if (t == null || !t.Alive) continue;
                float feed = th.BurnerFeed * t.BaseThreat / Math.Max(th.MaxBase, 1f);
                m.Threat = Math.Min(th.MaxMissile, m.Threat + (feed - t.DefendRate) * dt);
                if (m.Threat <= 0f) BreakLock(m, "shaken off");
            }
        }

        /// <summary>The SAM site nearest a jet in reach fires a first missile soon after it comes in, then one after another.</summary>
        private void UpdateSams(Aircraft a, float dt)
        {
            if (!a.Alive || SamSites.Room(this, a.Position, Time) >= 0f) { a.SamTime = 0f; return; }
            float before = a.SamTime - SimConfig.SamFirstShot, every = Math.Max(SimConfig.SamInterval, 1f);
            a.SamTime += dt;
            float now = before + dt;
            if (now >= 0f && (before < 0f || MathF.Floor(now / every) > MathF.Floor(before / every))) LaunchSam(a);
        }

        private void LaunchSam(Aircraft target)
        {
            Vector3 from = SamSites.Position(this, SamSites.Nearest(this, target.Position), Time) + new Vector3(0, 5f, 0);
            Vector3 to = SimMath.SafeNormalize(target.Position - from, SimMath.Up);
            float up = MathF.Sin(SimConfig.SamLaunchPitch * SimMath.Deg2Rad);
            if (to.Y < up) to = SimMath.SafeNormalize(SimMath.Flat(to), SimMath.Forward) * MathF.Sqrt(1f - up * up) + new Vector3(0, up, 0);
            var m = new Missile
            {
                Id = _nextId++, Def = WeaponDefs.Sam, ShooterId = SamSites.ShooterId, Team = SamSites.Team, TargetId = target.Id, TrackId = target.Id,
                Position = from, PrevPosition = from, Velocity = to * 60f, Mass = WeaponDefs.Sam.LaunchMass, Threat = SimConfig.SamThreat,
            };
            Missiles.Add(m);
            Emit(SimEventType.MissileLaunched, -1, target.Id, from, $"SAM site fired at {target.Name}");
        }

        /// <summary>The jet an event names as a missile's shooter: -1 for a SAM site's.</summary>
        private static int Actor(Missile m) => m.ShooterId == SamSites.ShooterId ? -1 : m.ShooterId;

        /// <summary>
        /// The missile's threat is gone. Beaten by a flare, it goes for that flare; turned off, it stops guiding and flies
        /// straight on (owner, 2026-12-23: the two saves look different).
        /// </summary>
        private void BreakLock(Missile m, string why, Flare flare = null)
        {
            m.Threat = 0f;
            m.Track = flare != null ? TrackKind.Flare : TrackKind.None;
            if (flare != null) m.TrackId = flare.Id;
            Emit(SimEventType.MissileDefeated, Actor(m), m.TargetId, m.Position, why);
        }

        public bool TryFireMissile(Aircraft a)
        {
            if (a.MissileCooldown > 0f || ShotBlocker(a) != null) return false;
            var target = Get(a.LockTargetId);
            var d = a.MissileKind;
            a.Missiles--;
            a.UpdateStores();
            a.MissileCooldown = SimConfig.MissileLaunchCooldown;
            float threat = Math.Max(a.LockThreat, 1f);
            a.Built.Remove(target.Id); // the shot takes the threat with it: this pair starts again
            a.LockThreat = a.LockProgress = 0f;
            var m = new Missile
            {
                Id = _nextId++,
                Def = d,
                ShooterId = a.Id,
                Team = a.Team,
                TargetId = target.Id,
                TrackId = target.Id,
                Position = a.Position + a.Forward * 4f - a.Up * 2.5f,
                Velocity = a.Velocity + a.Forward * 15f,
                Mass = d.LaunchMass,
                Threat = threat,
            };
            m.PrevPosition = m.Position;
            Missiles.Add(m);
            Emit(SimEventType.MissileLaunched, a.Id, target.Id, m.Position, $"{a.Name} fired at {target.Name}");
            return true;
        }

        private void FireGun(Aircraft a, float late)
        {
            var g = WeaponDefs.Gun;
            float right = Random.Range(-g.SpreadRadians, g.SpreadRadians), up = Random.Range(-g.SpreadRadians, g.SpreadRadians);
            var b = NewRound(a.Position, a.Velocity, a.Rotation, late, right, up);
            a.RoundsFired++;
            b.OwnerId = a.Id;
            b.Serial = a.RoundsFired;
            b.Team = a.Team;
            b.Rewind = a.ViewDelay;
            b.Tick = Ticks;
            Bullets.Add(b);
        }

        /// <summary>
        /// A round fired <paramref name="late"/> s into a tick from a jet with this pose at the tick's start, off the
        /// boresight by the spreads. Public so an online client can make the rounds the host fired from the shooter's pose.
        /// </summary>
        public static Bullet NewRound(Vector3 position, Vector3 velocity, Quaternion rotation, float late, float spreadRight, float spreadUp)
        {
            var g = WeaponDefs.Gun;
            Vector3 forward = Vector3.Transform(SimMath.Forward, rotation);
            Vector3 dir = forward + Vector3.Transform(SimMath.Right, rotation) * spreadRight + Vector3.Transform(SimMath.Up, rotation) * spreadUp;
            dir = Vector3.Normalize(dir);
            var vel = velocity + dir * g.MuzzleSpeed;
            var pos = position + forward * 8f + vel * late; // rounds fired part-way through the tick start part-way along
            return new Bullet { Position = pos, PrevPosition = pos, Velocity = vel, Age = late, Late = late, SpreadX = spreadRight, SpreadY = spreadUp };
        }

        /// <summary>
        /// A pair of flares, one to each side. Held, the pairs sweep a fan: each goes out at the next of five angles, from
        /// nearly straight down to out past the wing line and a little up, so a burst spreads like a peacock's tail.
        /// The angle comes from the count left, so it needs no state of its own.
        /// </summary>
        private void DropFlares(Aircraft a)
        {
            var f = WeaponDefs.Flare;
            a.FlareCooldown = f.Interval;
            if (a.Flares <= 0) { a.FlareCooldown = 1f; Emit(SimEventType.FlaresEmpty, a.Id, -1, a.Position, null); return; } // one dry click a second, held
            int n = Math.Min(2, a.Flares);
            float fan = FanAngles[(a.Flares / 2) % FanAngles.Length];
            a.Flares -= n;
            a.UpdateStores();
            if (a.Flares == 0) Emit(SimEventType.FlaresEmpty, a.Id, -1, a.Position, null);
            for (int i = 0; i < n; i++)
            {
                float side = i == 0 ? -1f : 1f;
                Vector3 kick = (-a.Up * MathF.Cos(fan) + a.Right * side * MathF.Sin(fan) - a.Forward * 0.2f) * f.Eject;
                var p = a.Position - a.Forward * 5f;
                Flares.Add(new Flare { Id = _nextId++, OwnerId = a.Id, Position = p, PrevPosition = p, Velocity = a.Velocity + kick });
            }
            Emit(SimEventType.Flares, a.Id, -1, a.Position, null);
            FlareChunks(a);
        }

        /// <summary>
        /// A pair of flares takes a chunk off every missile homing on the jet: more the closer it is to impact, and more for
        /// each of the jet's pairs still burning from the last moment, so a held burst snowballs (capped).
        /// </summary>
        private void FlareChunks(Aircraft a)
        {
            var th = WeaponDefs.Threat;
            int young = 0;
            foreach (var f in Flares) if (f.OwnerId == a.Id && f.Age > 0f && f.Age < th.StackWindow) young++;
            float stack = Math.Min(th.StackCap, MathF.Pow(th.FlareStack, young / 2));
            foreach (var m in Missiles)
            {
                if (!m.Alive || !m.Homing(a.Id) || m.TargetId != a.Id) continue;
                float tti = m.TimeToImpact(a);
                float close = 1f + (th.FlareClose - 1f) * SimMath.Clamp01((th.FlareFar - tti) / Math.Max(th.FlareFar - th.FlareNear, 0.01f));
                m.Threat -= th.FlareChunk * close * stack;
                if (m.Threat <= 0f) BreakLock(m, "flared off", WiderFlare(m));
            }
        }

        /// <summary>Of the pair just dropped, the one thrown farther off the missile's line: the harder turn to see.</summary>
        private Flare WiderFlare(Missile m)
        {
            float Off(Flare f) => Vector3.Cross(f.Velocity - m.Velocity, m.Direction).LengthSquared();
            var last = Flares[^1];
            return Flares.Count > 1 && Flares[^2].OwnerId == last.OwnerId && Off(Flares[^2]) > Off(last) ? Flares[^2] : last;
        }

        /// <summary>Radians off straight down (toward the side) for successive pairs: down, out, past the wing, back in.</summary>
        private static readonly float[] FanAngles = { 0.35f, 1.0f, 1.75f, 1.3f, 0.65f };

        private void StepFlares(float dt)
        {
            foreach (var f in Flares) StepFlare(f, dt);
            Flares.RemoveAll(FlareGone);
        }

        /// <summary>One tick of a flare's ballistic fall. Public so an online client can fly the flares the host released.</summary>
        public static void StepFlare(Flare f, float dt)
        {
            var d = WeaponDefs.Flare;
            f.PrevPosition = f.Position;
            f.Age += dt;
            float rho = Atmosphere.Density(f.Position.Y) / Atmosphere.SeaLevelDensity;
            float v = f.Velocity.Length();
            f.Velocity -= f.Velocity * (d.Drag * rho * v * dt / (1f + d.Drag * rho * v * dt));
            f.Velocity.Y -= SimMath.G * dt;
            f.Position += f.Velocity * dt;
        }

        /// <summary>Burnt out, or in the ground.</summary>
        public bool FlareGone(Flare f) => f.Age >= WeaponDefs.Flare.BurnTime || f.Position.Y < Surface(f.Position);

        /// <summary>
        /// Seconds to the next ground sweep, from the clock alone: a client isn't sent <see cref="NextSweep"/>, and its TSD counts down too.
        /// </summary>
        public float UntilSweep => Time < SimConfig.SweepFirst ? SimConfig.SweepFirst - Time
            : SimConfig.SweepPeriod - (Time - SimConfig.SweepFirst) % SimConfig.SweepPeriod;

        /// <summary>Above the ground radar's floor: the next sweep shows it.</summary>
        public static bool OnSweep(Aircraft a) => a.Altitude >= SimConfig.SweepFloor;

        /// <summary>A tight formation gives one blip: the first jet of it that is above the floor.</summary>
        private bool HasBlip(Aircraft a)
        {
            if (!OnSweep(a)) return false;
            if (a.FormationSize < 2) return true;
            return Aircraft.Find(b => b.Alive && b.FormationId == a.FormationId && OnSweep(b)) == a;
        }

        private void UpdateSweep()
        {
            NextSweep = Time + SimConfig.SweepPeriod;
            foreach (var a in Aircraft)
            for (int team = 0; team < Teams; team++)
            {
                if (team == a.Team) continue;
                var blips = Sweep[team];
                if (!a.Alive || (OnSweep(a) && !HasBlip(a))) blips.Remove(a.Id);
                else if (OnSweep(a))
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

        // ------------------------------------------------------------------ missiles

        /// <summary>Where the source the seeker is following is, and how it moves. False if the seeker can't see it.</summary>
        private bool Source(Missile m, TrackKind kind, int id, out Vector3 pos, out Vector3 vel)
        {
            pos = vel = Vector3.Zero;
            float heat;
            if (kind == TrackKind.Aircraft)
            {
                var a = Get(id);
                if (a == null || !a.Alive) return false;
                pos = a.Position; vel = a.Velocity; heat = Heat.Of(a, m.Position);
            }
            else if (kind == TrackKind.Flare)
            {
                var f = GetFlare(id);
                if (f == null) return false;
                pos = f.Position; vel = f.Velocity; heat = f.Heat(WeaponDefs.Flare);
            }
            else return false;
            return Vector3.Distance(pos, m.Position) <= Heat.DetectRange(m.Def, heat) &&
                   SimMath.Angle(m.Direction, pos - m.Position) <= m.Def.GimbalHalfAngle * SimMath.Deg2Rad;
        }

        /// <summary>
        /// The seeker: keep following the jet while it can see it (flares take threat off,
        /// FlareChunks; they don't steal the track). Once it has lost its source it does not search again.
        /// </summary>
        private void Seek(Missile m)
        {
            if (Source(m, m.Track, m.TrackId, out _, out _)) { m.Blind = 0f; return; }

            // Lost it. A seeker that loses its source flies on the last line of sight for a moment, then gives up.
            if (m.Track == TrackKind.None) return;
            m.Blind += SimConfig.Dt / MissileSteps;
            if (m.Blind <= m.Def.Memory) return;
            bool hadTarget = m.Homing(m.TargetId);
            m.Track = TrackKind.None;
            if (hadTarget) Emit(SimEventType.MissileDefeated, Actor(m), m.TargetId, m.Position, "lost the target");
        }

        private void StepMissiles(float dt)
        {
            foreach (var m in Missiles)
            {
                if (!m.Alive) continue;
                m.PrevPosition = m.Position;
                Seek(m);
                Vector3 want = Vector3.Zero;
                if (Source(m, m.Track, m.TrackId, out Vector3 tp, out Vector3 tv) &&
                    (m.Track != TrackKind.Flare || Vector3.Distance(tp, m.Position) < m.Def.FlareSnap * m.Speed))
                    want = MissileFlight.Guidance(m.Def, m.Position, m.Velocity, tp, tv);
                else want = new Vector3(0, SimMath.G, 0); // hold the line it was on
                float whip = m.Track == TrackKind.Flare ? m.Def.FlareWhip : 1f;
                MissileFlight.Step(m.Def, ref m.Position, ref m.Velocity, ref m.Mass, m.Age, want, dt, whip);
                m.Age += dt;

                if (m.Age >= m.Def.ArmTime && (Fuse(m) || FlareFuse(m))) continue;

                if (m.Position.Y <= Surface(m.Position)) Expire(m, "hit the ground");
                else if (m.Age > m.Def.MaxAge) Expire(m, "timed out");
                else if (!m.MotorBurning && m.Speed < m.Def.MinSpeed) Expire(m, "ran out of energy");
            }
        }

        /// <summary>Proximity fuse: bursts at the closest pass to any enemy jet inside the fuse radius.</summary>
        private bool Fuse(Missile m)
        {
            foreach (var a in Aircraft)
            {
                if (!a.Alive || a.Team == m.Team) continue;
                if (a.Id == m.TargetId && m.Beaten) continue; // a save counts, however close it passes
                float miss = SimMath.ClosestApproach(m.PrevPosition, m.Position, a.PrevPosition, a.Position);
                if (miss > m.Def.FuseRadius) continue;
                bool passing = Vector3.Dot(a.Position - m.Position, m.Velocity - a.Velocity) <= 0f;
                if (!passing && miss > m.Def.LethalRadius) continue; // still closing: wait for the closest point
                m.Alive = false;
                var shooter = Get(m.ShooterId);
                // A missile still homing with threat left is a kill (owner: "if I still have threat when it gets to zero,
                // I'm going to die"); anything else that bursts near a jet hurts by distance as before.
                bool lethal = a.Id == m.TargetId && m.Homing(a.Id) && m.Threat > 0f;
                float hurt = lethal ? Math.Max(m.Def.Damage, a.Health) : m.Def.Damage * (1f - SimMath.InverseLerp(m.Def.LethalRadius, m.Def.BlastRadius, miss));
                Emit(SimEventType.MissileHit, Actor(m), a.Id, m.Position, $"{m.Def.Name} burst {miss:0} m from {a.Name}");
                Damage(a, hurt, shooter, m.ShooterId == SamSites.ShooterId ? SamKill : "missile");
                return true;
            }
            return false;
        }

        /// <summary>One going for a flare bursts at its closest pass to it: something to see and hear, and no harm to anyone.</summary>
        private bool FlareFuse(Missile m)
        {
            var f = m.Track == TrackKind.Flare ? GetFlare(m.TrackId) : null;
            if (f == null || Vector3.Distance(f.Position, m.Position) > m.Def.FuseRadius) return false;
            if (Vector3.Dot(f.Position - m.Position, m.Velocity - f.Velocity) > 0f) return false; // still closing
            m.Alive = false;
            Emit(SimEventType.MissileBurst, Actor(m), -1, m.Position, null);
            return true;
        }

        private void Expire(Missile m, string reason)
        {
            m.Alive = false;
            if (m.Homing(m.TargetId)) Emit(SimEventType.MissileDefeated, Actor(m), m.TargetId, m.Position, reason);
        }

        // ------------------------------------------------------------------ guns

        /// <summary>
        /// Rounds that hit a jet in the last second: owner, serial and the tick. Online, a client flies the rounds itself and
        /// learns from this where one stopped (the host decides hits).
        /// </summary>
        public readonly List<(int OwnerId, int Serial, int Tick)> SpentRounds = new List<(int, int, int)>();

        /// <summary>One tick of a gun round's ballistic flight. Public so an online client can fly the rounds the host fired.</summary>
        public static void StepRound(ref Bullet b, float dt)
        {
            var g = WeaponDefs.Gun;
            b.PrevPosition = b.Position;
            float k = g.Drag * Atmosphere.Density(b.Position.Y) / Atmosphere.SeaLevelDensity;
            float v = b.Velocity.Length();
            b.Velocity -= b.Velocity * (k * v * dt / (1f + k * v * dt));
            b.Velocity.Y -= SimMath.G * dt;
            b.Position += b.Velocity * dt;
            b.Age += dt;
        }

        /// <summary>Past its lifetime, or in the ground.</summary>
        public bool RoundGone(in Bullet b) => b.Age > WeaponDefs.Gun.Lifetime || b.Position.Y < Surface(b.Position);

        private void StepBullets(float dt)
        {
            var g = WeaponDefs.Gun;
            while (SpentRounds.Count > 0 && SpentRounds[0].Tick < Ticks - (int)SimConfig.TickRate) SpentRounds.RemoveAt(0);
            for (int i = Bullets.Count - 1; i >= 0; i--)
            {
                var b = Bullets[i];
                StepRound(ref b, dt);
                bool remove = RoundGone(b);
                if (!remove)
                {
                    float back = History != null && b.Rewind > 0f ? b.Rewind / SimConfig.Dt : 0f; // ticks
                    foreach (var a in Aircraft)
                    {
                        if (!a.Alive || a.Team == b.Team) continue;
                        Vector3 p0 = a.PrevPosition, p1 = a.Position;
                        Quaternion q0 = a.PrevRotation, q1 = a.Rotation;
                        if (back > 0f && History.PoseAt(a, Ticks - back, out var r1, out var s1) && History.PoseAt(a, Ticks - 1 - back, out var r0, out var s0))
                            (p0, p1, q0, q1) = (r0, r1, s0, s1);
                        if (RoundHits(b, p0, p1, q0, q1, a.Body.Frame, g.HitScale))
                        {
                            remove = true;
                            SpentRounds.Add((b.OwnerId, b.Serial, Ticks));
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

        /// <summary>
        /// Whether a round's last step went through a jet that moved p0→p1 and turned q0→q1 over the same step: an
        /// ellipsoid of the airframe's span, height and length (times <paramref name="scale"/>), turned as the jet was
        /// halfway through the step. A sphere round its largest half-axis is checked first, which most rounds miss.
        /// </summary>
        public static bool RoundHits(in Bullet b, Vector3 p0, Vector3 p1, Quaternion q0, Quaternion q1, Airframe frame, float scale)
        {
            var half = new Vector3(frame.Span, frame.Height, frame.Length) * (0.5f * scale);
            float bound = MathF.Max(half.X, MathF.Max(half.Y, half.Z));
            if (SimMath.ClosestApproach(b.PrevPosition, b.Position, p0, p1) > bound) return false;
            return SimMath.PassesThroughEllipsoid(b.PrevPosition, b.Position, p0, p1, Quaternion.Slerp(q0, q1, 0.5f), half);
        }

        /// <summary>
        /// Mid-air collisions, friend or foe: both jets die, nobody gets the kill. Swept over the step, since two jets
        /// closing head-on move ~13 m a tick each. Holding the nose on a jet through a head-on pass is now a gamble.
        /// </summary>
        private void CheckCollisions()
        {
            float scale = SimConfig.CollisionScale;
            if (scale <= 0f) return;
            for (int i = 0; i < Aircraft.Count; i++)
            {
                var a = Aircraft[i];
                if (!a.Alive) continue;
                for (int j = i + 1; j < Aircraft.Count; j++)
                {
                    var b = Aircraft[j];
                    if (!b.Alive || !Collide(a, b, scale)) continue;
                    Kill(a, null, "collided with " + b.Name);
                    Kill(b, null, "collided with " + a.Name);
                    break;
                }
            }
        }

        /// <summary>
        /// Whether the two jets' hulls (<see cref="JetHull"/>, each jet as drawn for its look, times <paramref name="scale"/>) touched this
        /// step. Their bounding spheres are checked first on the closest approach of the two tracks; then the step is walked
        /// in sub-steps short enough that no point of either jet moves more than a skin between them (so nothing tunnels,
        /// wing edge-on included), positions lerped and rotations slerped, testing every part of one against every part of
        /// the other.
        /// </summary>
        public static bool Collide(Aircraft a, Aircraft b, float scale)
        {
            if (scale <= 0f) return false;
            var ha = JetHull.For(a.Def.Look, a.Body.Frame, scale);
            var hb = JetHull.For(b.Def.Look, b.Body.Frame, scale);
            float bound = ha.Bound + hb.Bound;
            if (SimMath.ClosestApproach(a.PrevPosition, a.Position, b.PrevPosition, b.Position) > bound) return false;

            Vector3 r0 = b.PrevPosition - a.PrevPosition, r1 = b.Position - a.Position;
            float angA = Angle(a.PrevRotation, a.Rotation), angB = Angle(b.PrevRotation, b.Rotation);
            // How far any point of b can move in a's frame over the step: the centres' relative motion, a's turn swinging
            // b round a's centre, and b's own turn.
            float reach = MathF.Max(r0.Length(), r1.Length()) + hb.Bound;
            float move = (r1 - r0).Length() + angA * reach + angB * hb.Bound;
            float skin = MathF.Min(ha.SkinRadius, hb.SkinRadius);
            int steps = Math.Clamp((int)MathF.Ceiling(move / skin), 1, 4000);
            for (int k = 0; k <= steps; k++)
            {
                float t = k / (float)steps;
                Vector3 rel = Vector3.Lerp(r0, r1, t);
                if (rel.Length() > bound) continue;
                var toA = Quaternion.Conjugate(Quaternion.Slerp(a.PrevRotation, a.Rotation, t));
                var qb = Quaternion.Slerp(b.PrevRotation, b.Rotation, t);
                if (JetHull.Touch(ha, hb, Quaternion.Normalize(toA * qb), Vector3.Transform(rel, toA))) return true;
            }
            return false;
        }

        private static float Angle(Quaternion q0, Quaternion q1) =>
            2f * MathF.Acos(MathF.Min(1f, MathF.Abs(Quaternion.Dot(q0, q1))));

        // ------------------------------------------------------------------ outcomes

        private void Damage(Aircraft target, float amount, Aircraft source, string weapon)
        {
            if (!target.Alive || amount <= 0f) return;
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
            string text = killer != null ? $"{Tagged(killer)} killed {Tagged(a)} with {cause}" : $"{Tagged(a)} {cause}";
            Emit(SimEventType.Kill, killer?.Id ?? -1, a.Id, a.Position, text);
        }

        /// <summary>A jet's name with its team after it; in a free-for-all the name alone.</summary>
        private string Tagged(Aircraft a) => FreeForAll ? a.Name : $"{a.Name} [{TeamName(a.Team)}]";

        private void CheckMatchOver()
        {
            if (FreeForAll) { CheckLastStanding(); return; }
            int a0 = AliveCount(0), a1 = AliveCount(1);
            bool over = a0 == 0 || a1 == 0 || Time >= TimeLimit;
            if (!over) return;
            State = MatchState.Over;
            Winner = a0 > a1 ? 0 : (a1 > a0 ? 1 : -1);
            Emit(SimEventType.MatchOver, -1, -1, Vector3.Zero, Winner < 0 ? "Draw" : $"{TeamName(Winner)} team wins");
        }

        /// <summary>
        /// A free-for-all goes to the last jet flying. Out of time with several left, to the one of them with the most kills;
        /// level on kills, or nobody left (the last two flew into each other), it is a draw.
        /// </summary>
        private void CheckLastStanding()
        {
            int alive = 0;
            Aircraft best = null;
            bool tied = false;
            foreach (var a in Aircraft)
            {
                if (!a.Alive) continue;
                alive++;
                if (best != null && a.Kills == best.Kills) tied = true;
                else if (best == null || a.Kills > best.Kills) { best = a; tied = false; }
            }
            if (alive > 1 && Time < TimeLimit) return;
            State = MatchState.Over;
            Winner = best == null || tied ? -1 : best.Team;
            Emit(SimEventType.MatchOver, -1, -1, Vector3.Zero, Winner < 0 ? "Draw" : $"{best.Name} wins");
        }

        /// <summary>Who won, for a headline: a team, in a free-for-all a jet by name, or a draw.</summary>
        public static string WinnerText(bool freeForAll, int winner, Func<int, string> jetName) =>
            winner < 0 ? "Draw" : freeForAll ? $"{jetName(winner)} wins" : $"{TeamName(winner)} team wins";

        /// <summary>The name of a team in a team match.</summary>
        public static string TeamName(int team) => team == 0 ? "Blue" : "Red";

        private void Emit(SimEventType type, int actor, int target, Vector3 pos, string text)
        {
            Events.Add(new SimEvent { Type = type, Time = Time, ActorId = actor, TargetId = target, Position = pos, Text = text });
        }
    }
}
