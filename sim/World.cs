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
    public sealed partial class World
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
        public int Winner = -1; // the winning team; -1 = undecided
        /// <summary>Every jet for itself (<see cref="CreateFreeForAll"/>): each is a team of one, numbered as its id.</summary>
        public bool FreeForAll { get; private set; }
        /// <summary>Teams in the match: two, or in a free-for-all one per jet.</summary>
        public int Teams { get; private set; } = 2;
        /// <summary>The most teams a match can have: a full free-for-all.</summary>
        public const int MaxTeams = 8;
        /// <summary>Team 0's heading at the start, radians (<see cref="StartSpot"/>).</summary>
        public float StartHeading { get; private set; }
        /// <summary>Attack and defend's clock. Any other match has none (owner, 2026-12-29): the SAM sites end it. Tests cut one short with it.</summary>
        public float TimeLimit = float.PositiveInfinity;
        /// <summary>What the match was drawn from.</summary>
        public readonly int Seed;
        /// <summary>The SAM sites of this match in the order they come up (<see cref="SamSites"/>); drawn again if the dev menu changes the rule.</summary>
        internal (Vector3 At, float Since)[] SamPlan
        {
            get
            {
                if (_samPlan != null && _samCheckedAt == Ticks) return _samPlan; // the bots ask many times a tick
                _samCheckedAt = Ticks;
                float[] first = SimConfig.SamFirst, every = SimConfig.SamEvery;
                int rule = System.HashCode.Combine(System.HashCode.Combine(SimConfig.SamReach, SimConfig.SamOverlap), first[0], first[1], first[2], every[0], every[1], every[2], every[3]);
                if (_samPlan == null || rule != _samRule)
                {
                    _samRule = rule;
                    _samPlan = SamSites.Draw(Seed, FreeForAll);
                    SamHavens.Clear();
                }
                return _samPlan;
            }
        }
        private (Vector3, float)[] _samPlan;
        internal int SamUp; // what SamSites.Up last counted: only where it starts looking
        private int _samRule; // what it was drawn with
        private int _samCheckedAt = -1; // the tick the rule was last compared
        /// <summary>The trucks that came up near a jet the ground hid, and when. Unlike the others' these depend on the fight, so a snapshot has them.</summary>
        public readonly List<(Vector3 At, float Since)> SamHunters = new List<(Vector3, float)>();
        /// <summary>What <see cref="SamSites.Haven"/> found, by how many sites are up.</summary>
        internal readonly Dictionary<int, Vector3?> SamHavens = new Dictionary<int, Vector3?>();
        /// <summary>The kill cause of a jet hit by a SAM site's missile.</summary>
        public const string SamKill = "fell to the SAMs";

        /// <summary>Per team: last ground-radar return on each enemy.</summary>
        public readonly Dictionary<int, SweepBlip>[] Sweep = new Dictionary<int, SweepBlip>[MaxTeams];
        public float NextSweep = SimConfig.SweepFirst;

        private int _nextId;
        private float? _defenderHeading; // attack and defend: the defenders' own, so where they start and face says nothing about the attackers (owner, 2026-12-30)
        private readonly float?[] _teamDepth = new float?[2]; // m from the arena's middle a team starts, where the mode sets it (attack and defend)

        public World(int seed, Terrain terrain = null)
        {
            Seed = seed;
            Random = new SimRandom(seed);
            Terrain = terrain;
            for (int t = 0; t < Sweep.Length; t++) Sweep[t] = new Dictionary<int, SweepBlip>();
        }

        /// <summary>What a jet would hit here: the ground or the sea.</summary>
        public float Surface(float x, float z) => Terrain != null ? Terrain.Surface(x, z) : 0f;
        public float Surface(Vector3 p) => Surface(p.X, p.Z);
        /// <summary>Whether no ground stands between two points.</summary>
        public bool InSight(Vector3 from, Vector3 to) => Terrain == null || Terrain.Clear(from, to);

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

        /// <summary>What a team's start is turned by (rad): the match's heading, or the defenders' own in attack and defend.</summary>
        private float TeamHeading(int team) => _defenderHeading is float own && team == DefendingTeam ? own : StartHeading;

        private Vector3 TeamForward(int team) => SimMath.Yaw(new Vector3(0, 0, team == 0 ? 1f : -1f), TeamHeading(team));

        /// <summary>Left to right as the team faces, the order the plans' places run in (Plans.Abreast), so nobody starts by crossing a teammate.</summary>
        private Vector3 TeamPlace(int i, int count, int team, float jitter, float altitude)
        {
            float side = team == 0 ? -1f : 1f;
            float lateral = -side * (i - (count - 1) * 0.5f) * SimConfig.SpawnSpacing + jitter;
            return SimMath.Yaw(new Vector3(lateral, altitude, side * (_teamDepth[team] ?? SimConfig.SpawnDepth)), TeamHeading(team));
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

        /// <summary>Why the missile button would do nothing right now (null = good to go): a missile, or a bomb with the enemy base designated.</summary>
        public string ShotBlocker(Aircraft a) => BombTarget(a) != null ? a.Bombs <= 0 ? "NO BOMBS" : null : MissileBlocker(a);

        private string MissileBlocker(Aircraft a)
        {
            if (a.Missiles <= 0) return "NO MISSILES";
            if (!(Get(a.LockTargetId) is { Alive: true }) || a.Lock < Math.Max(WeaponDefs.Lock.Tone, 1f)) return "NO LOCK"; // only on the tone (owner, 2026-12-31): on the growl it was a cheap head-on shot
            return null;
        }

        // ------------------------------------------------------------------ tick

        public void Tick(float dt)
        {
            if (State == MatchState.Over) return;
            Ticks++;
            _fell.Clear();
            _midAir = false;

            // 1. Pilots decide.
            foreach (var a in Aircraft)
            {
                if (!a.Alive) continue;
                var input = a.Input;
                input.FireMissile = false;
                input.Designated = 0; // picked afresh every tick, so whoever takes a seat over doesn't keep the last pilot's
                BotHands.Think(this, a, a.Pilot, dt, ref input);
                a.Input = input;
            }

            // 2. Weapons fire, then the jets fly.
            foreach (var a in Aircraft)
            {
                if (!a.Alive) continue;
                HandleActions(a, dt);
                a.Fly(dt);
            }

            // 3. Everything else that flies.
            StepFlares(dt);
            for (int i = 0; i < MissileSteps; i++) StepMissiles(dt / MissileSteps, (i + 1f) / MissileSteps);
            Missiles.RemoveAll(m => !m.Alive);
            StepBullets(dt);

            // 4. Mid-airs, ground and SAM sites.
            CheckCollisions();
            foreach (var a in Aircraft)
            {
                if (!a.Alive) continue;
                a.Clearance = a.Position.Y - Surface(a.Position);
                if (a.Clearance <= SimConfig.CrashClearance) Kill(a, null, Terrain == null || Terrain.Height(a.Position.X, a.Position.Z) <= 0f || Terrain.RiverAt(a.Position.X, a.Position.Z) != null ? "went into the water" : "hit the ground");
                UpdateSams(a, dt);
            }

            UpdateSweep();
            Respawns(); // before the sensors: it is seen, and thinks, from the next tick on

            // 5. Seekers and sensors for next tick, then win check.
            foreach (var a in Aircraft) UpdateHeat(a, dt);
            foreach (var a in Aircraft) UpdateLock(a, dt);
            foreach (var a in Aircraft) UpdateGunLock(a, dt);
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

            if (c.FireMissile) { if (BombTarget(a) != null) TryDropBomb(a); else TryFireMissile(a); }
            if (c.Flares && a.FlareCooldown <= 0f) DropFlares(a);
        }

        // ------------------------------------------------------------------ lock

        /// <summary>A jet's heat climbs for as long as the afterburner is held, and falls back to 1 once off.</summary>
        private static void UpdateHeat(Aircraft a, float dt)
        {
            var k = WeaponDefs.Lock;
            if (!a.Alive) { a.Heat = 1f; return; }
            a.Heat = a.Body.Burner
                ? Math.Min(Math.Max(k.MaxHeat, 1f), a.Heat + k.HeatBuild * dt)
                : Math.Max(1f, a.Heat - k.HeatCool * dt);
        }

        /// <summary>
        /// Lock built by one jet on the enemy it has designated, and on no other (owner, 2026-12-23): while that enemy is
        /// inside the cone off the nose and within range, from any aspect. On anyone else, and out of the cone, it drains.
        /// </summary>
        private void UpdateLock(Aircraft a, float dt)
        {
            var k = WeaponDefs.Lock;
            if (!a.Alive) { a.Built.Clear(); a.LockTargetId = -1; a.Lock = a.LockProgress = 0f; a.LockInRange = false; return; }
            Aircraft best = null;
            float most = 0f;
            int picked = a.Input.Designated > 0 ? a.ContactId(a.Input.Designated - 1) : -1;
            foreach (var b in Aircraft)
            {
                if (b == a || b.Team == a.Team) continue;
                if (!b.Alive) { a.Built.Remove(b.Id); continue; }
                a.Built.TryGetValue(b.Id, out float built);
                bool mine = picked >= 0 && a.ContactId(b.Id) == picked; // jets our radar can't tell apart are one contact: designating it means any of them
                float rate = mine ? LockRate(a, b) : 0f;
                if (rate > 0f && !Sensors.Open(this, a, b)) rate = 0f; // behind a ridge, or low and far
                float top = rate > 0f ? LockTop(Vector3.Distance(a.Position, b.Position)) : 0f;
                built = built < top ? Math.Min(top, built + rate * dt) : Math.Max(top, built - k.Drain * dt);
                if (built > 0f) a.Built[b.Id] = built; else a.Built.Remove(b.Id);
                if (mine && built > most) { most = built; best = b; }
            }
            if (a.Missiles <= 0) best = null;
            if (best == null || best.Id != a.LockTargetId) { a.LockInRange = false; a.NextEnvelope = 0f; }
            a.LockTargetId = best?.Id ?? -1;
            a.Lock = best != null ? most : 0f;
            a.LockProgress = SimMath.Clamp01(a.Lock / Math.Max(k.Tone, 1f));
            if (best == null) return;
            if (Time >= a.NextEnvelope)
            {
                a.NextEnvelope = Time + 0.25f;
                a.LockInRange = MissileFlight.InRange(a.MissileKind, a, best);
            }
        }

        /// <summary>
        /// The most lock there is on a jet this many metres away (owner, 2026-12-30: the lock tone should mean a good shot): all of
        /// it out to <see cref="LockDef.TopNear"/>, <see cref="LockDef.TopLock"/>, a growl, from <see cref="LockDef.TopFar"/>.
        /// </summary>
        public static float LockTop(float distance)
        {
            var k = WeaponDefs.Lock;
            return SimMath.Lerp(k.Max, Math.Min(k.TopLock, k.Max), SimMath.InverseLerp(k.TopNear, k.TopFar, distance));
        }

        /// <summary>
        /// Lock per second that <paramref name="a"/> builds on <paramref name="t"/> right now (owner, 2026-12-24): the rate times
        /// the distance, the aspect, the boresight angle and t's heat. 0 outside the cone or the range.
        /// </summary>
        public static float LockRate(Aircraft a, Aircraft t)
        {
            var k = WeaponDefs.Lock;
            Vector3 to = t.Position - a.Position;
            float d = to.Length();
            if (d > k.Range || d < 1f) return 0f;
            float boresight = BoresightShare(SimMath.Angle(a.Forward, to));
            return boresight == 0f ? 0f : k.Build * SimMath.Lerp(1f, k.BuildFar, SimMath.InverseLerp(k.BuildNear, k.TopFar, d)) * AspectShare(SimMath.Angle(t.Forward, -to)) * boresight * t.Heat;
        }

        /// <summary>1 from dead astern, falling along <see cref="LockDef.AspectCurve"/> to <see cref="LockDef.Nose"/> head-on, for an angle off the target's nose in radians.</summary>
        public static float AspectShare(float offNose) =>
            SimMath.Lerp(WeaponDefs.Lock.Nose, 1f, MathF.Pow(offNose / MathF.PI, WeaponDefs.Lock.AspectCurve));

        /// <summary>1 with the nose right on the target, falling to <see cref="LockDef.Edge"/> at the edge of the cone and 0 past it, for an angle off the shooter's nose in radians.</summary>
        public static float BoresightShare(float offBoresight)
        {
            var k = WeaponDefs.Lock;
            float x = 1f - offBoresight * SimMath.Rad2Deg / Math.Max(k.Cone, 0.1f);
            return x < 0f ? 0f : SimMath.Lerp(k.Edge, 1f, x * x);
        }

        /// <summary>
        /// A missile homing on its jet, for one step: the jet's heat feeds its lock, and following the jet costs it (owner,
        /// 2026-12-29): the more g it needs, the faster, by the cube (<see cref="PullTaken"/>). Not
        /// against what its fins can make just then: one fresh off the rail is slow, so any correction was all it had. At zero
        /// the lock breaks and it misses.
        /// </summary>
        private void StepLock(Missile m, Vector3 steer, float dt)
        {
            var k = WeaponDefs.Lock;
            var jet = Get(m.TargetId);
            float needed = MissileFlight.NeededG(m.Velocity, steer - new Vector3(0, SimMath.G, 0)); // holding itself up is free
            Vector3 sight = SimMath.SafeNormalize(jet.Position - m.Position, m.Direction);
            Vector3 turn = jet.Acceleration - Vector3.Dot(jet.Acceleration, sight) * sight; // your own, as the missile sees it
            needed = Math.Min(needed, k.PullShare * turn.Length() / SimMath.G);
            float taken = PullTaken(needed, m.Position.Y);
            m.Lock = Math.Min(k.Max, m.Lock + (k.HeatFeed * (jet.Heat - 1f) - taken) * dt);
            if (m.Lock <= 0f) BreakLock(m, "shaken off");
        }

        /// <summary>Lock per second taken off a missile that needs this many g to follow its jet, at this height.</summary>
        public static float PullTaken(float neededG, float altitude = LockDef.PullHeight)
        {
            var k = WeaponDefs.Lock;
            float all = k.PullG * MathF.Sqrt(Atmosphere.Density(altitude) / Atmosphere.Density(LockDef.PullHeight));
            float pull = Math.Min(neededG / Math.Max(all, 1f), 1f);
            return k.PullDrain * pull * pull * pull;
        }

        /// <summary>
        /// A jet in the SAM sites' reach and sight gets a first pair of missiles soon after it comes in, then one pair after another. Several
        /// trucks that have it take turns, that many times as fast. Out of sight they lose it and start over.
        /// </summary>
        private void UpdateSams(Aircraft a, float dt)
        {
            if (!a.Alive || !SamSites.Out(this, Time)) { a.SamTime = a.SamSecond = 0f; return; }
            if (!SamSites.Hunted(this, a.Position, Time)) a.SamQuiet = 0f;
            else if ((a.SamQuiet += dt) >= SimConfig.SamHuntAfter) SendHunter(a);
            SamSites.Firing(this, a.Position, Time, _firing);
            if (_firing.Count == 0) { a.SamTime = a.SamSecond = 0f; return; }
            if (a.SamSecond > 0f && (a.SamSecond -= dt) <= 0f)
            {
                a.SamSecond = 0f;
                if (_firing.Contains(a.SamSite)) LaunchSam(a, a.SamSite, a.SamPairs);
            }
            float before = a.SamTime - SimConfig.SamFirstShot, every = Math.Max(SimConfig.SamInterval, 1f);
            a.SamTime += dt * _firing.Count;
            float now = a.SamTime - SimConfig.SamFirstShot;
            int shot = (int)(now / every);
            if (now >= 0f && (before < 0f || shot > (int)(before / every))) LaunchPair(a, _firing[shot % _firing.Count], shot);
        }
        private readonly List<int> _firing = new List<int>();

        private void SendHunter(Aircraft a)
        {
            a.SamQuiet = 0f;
            if (SamHunters.Count == SimConfig.SamHunters) SamHunters.RemoveAt(0); // the oldest
            SamHunters.Add((SamSites.HunterSpot(this, a.Position), Time));
        }

        /// <summary>A site fires two at a jet, one after the other (owner, 2026-12-30); the second only if it still has it in sight.</summary>
        private void LaunchPair(Aircraft target, int site, int before)
        {
            LaunchSam(target, site, before);
            (target.SamSite, target.SamPairs, target.SamSecond) = (site, before, SimConfig.SamSecond);
        }

        private void LaunchSam(Aircraft target, int truck, int before)
        {
            target.SamQuiet = 0f;
            Vector3 from = SamSites.Position(this, truck) + new Vector3(0, 5f, 0);
            // At where the jet will be, so there is little left to steer.
            float time = Vector3.Distance(target.Position, from) / (2f * SimConfig.SamLaunchSpeed);
            Vector3 to = SimMath.SafeNormalize(target.Position + target.Velocity * time - from, SimMath.Up);
            float up = MathF.Sin(SimConfig.SamLaunchPitch * SimMath.Deg2Rad);
            if (to.Y < up) to = SimMath.SafeNormalize(SimMath.Flat(to), SimMath.Forward) * MathF.Sqrt(1f - up * up) + new Vector3(0, up, 0);
            var m = new Missile
            {
                Id = _nextId++, Def = WeaponDefs.Sam, ShooterId = SamSites.ShooterId, Team = SamSites.Team, TargetId = target.Id, TrackId = target.Id,
                Position = from, PrevPosition = from, Velocity = to * SimConfig.SamLaunchSpeed, Mass = WeaponDefs.Sam.LaunchMass, Lock = Math.Min(WeaponDefs.Lock.Max, SimConfig.SamLock + before * SimConfig.SamLockStep),
            };
            Missiles.Add(m);
            Emit(SimEventType.MissileLaunched, -1, target.Id, from, $"SAM site fired at {target.Name}");
        }

        /// <summary>The jet an event names as a missile's shooter: -1 for a SAM site's.</summary>
        private static int Actor(Missile m) => m.ShooterId == SamSites.ShooterId ? -1 : m.ShooterId;

        /// <summary>
        /// The missile's lock is gone. Beaten by a flare, it goes for that flare; turned off, it stops guiding and flies
        /// straight on (owner, 2026-12-23: the two saves look different).
        /// </summary>
        private void BreakLock(Missile m, string why, Flare flare = null)
        {
            m.Lock = 0f;
            m.Track = flare != null ? TrackKind.Flare : TrackKind.None;
            if (flare != null) m.TrackId = flare.Id;
            Emit(SimEventType.MissileDefeated, Actor(m), m.TargetId, m.Position, why);
        }

        public bool TryFireMissile(Aircraft a)
        {
            if (a.MissileCooldown > 0f || MissileBlocker(a) != null) return false;
            var target = Get(a.LockTargetId);
            var d = a.MissileKind;
            a.Missiles--;
            a.MissileCooldown = SimConfig.MissileLaunchCooldown;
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
                Lock = a.Lock, // and the shooter keeps its own (owner, 2026-12-24)
            };
            m.PrevPosition = m.Position;
            Missiles.Add(m);
            Emit(SimEventType.MissileLaunched, a.Id, target.Id, m.Position, $"{a.Name} fired at {target.Name}");
            return true;
        }

        /// <summary>Where to point the gun at a jet as its pilot sees it: over a link, where it was <see cref="Aircraft.ViewDelay"/> ago, as the hits are.</summary>
        private Vector3 GunLead(Aircraft a, Aircraft t, out Vector3 at)
        {
            at = t.Position;
            Vector3 vel = t.Velocity;
            float back = History != null ? a.ViewDelay / SimConfig.Dt : 0f;
            if (back > 0f && History.PoseAt(t, Ticks - back, out var p1, out _) && History.PoseAt(t, Ticks - 1 - back, out var p0, out _))
                (at, vel) = (p1, (p1 - p0) / SimConfig.Dt);
            return Gunnery.Aim(a.Position + a.Forward * 8f, a.Velocity, at, vel, t.Acceleration, out _);
        }

        /// <summary>
        /// The gun locks on by itself while its jet stays in position: close, behind and with the nose near the lead. It holds
        /// one enemy, the one it is best placed on, until that lock has run out or the nose leaves it.
        /// </summary>
        private void UpdateGunLock(Aircraft a, float dt)
        {
            var g = WeaponDefs.Gun;
            if (g.AimHelp <= 0f || !a.Alive) { a.GunLockId = -1; a.GunLock = 0f; return; }
            float best = 0f;
            int on = -1;
            foreach (var t in Aircraft)
            {
                if (!t.Alive || t.Team == a.Team || (a.GunLock > 0f && t.Id != a.GunLockId)) continue;
                if (Vector3.DistanceSquared(a.Position, t.Position) > 4f * g.FarRange * g.FarRange || !a.KnownContacts.Contains(t.Id)) continue;
                Vector3 lead = GunLead(a, t, out var at);
                float build = g.AimBuild(Vector3.Distance(a.Position, at), SimMath.Angle(-t.Forward, a.Position - at), SimMath.Angle(a.Forward, lead));
                if (build > best) { best = build; on = t.Id; }
            }
            if (on >= 0)
            {
                // It locks only as far as the position is worth: fully within about 1,000 ft, a quarter at 1,500, nothing near the gun's reach.
                float top = Math.Min(1f, best * best * GunDef.FullLock), step = dt / g.AimTime;
                a.GunLockId = on;
                a.GunLock = a.GunLock < top ? Math.Min(top, a.GunLock + best * step) : Math.Max(top, a.GunLock - step);
            }
            // Dead, or the nose has gone elsewhere: let go at once, so the rounds and the pip are free for the next one.
            else if (Get(a.GunLockId) is not { Alive: true } held || SimMath.Angle(a.Forward, GunLead(a, held, out _)) >= GunDef.AimNose) a.GunLock = 0f;
            else a.GunLock = Math.Max(0f, a.GunLock - dt / g.AimTime);
            if (a.GunLock <= 0f) a.GunLockId = -1;
        }

        private void FireGun(Aircraft a, float late)
        {
            var g = WeaponDefs.Gun;
            float spread = g.SpreadAt(a.GunLock);
            float right = Random.Range(-spread, spread), up = Random.Range(-spread, spread);
            if (a.GunLock > 0f && Get(a.GunLockId) is { Alive: true } t)
            {
                Vector3 lead = GunLead(a, t, out _), fwd = a.Forward;
                float off = SimMath.Angle(fwd, lead), bend = Math.Min(off, a.GunLock * g.AimHelp);
                Vector3 side = lead - fwd * Vector3.Dot(lead, fwd);
                if (side.LengthSquared() > 1e-10f)
                {
                    side = Vector3.Normalize(side) * MathF.Tan(bend);
                    right += Vector3.Dot(side, a.Right);
                    up += Vector3.Dot(side, a.Up);
                }
            }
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
            return new Bullet { Position = pos, PrevPosition = pos, Fired = position + forward * 8f, Velocity = vel, Age = late, Late = late, SpreadX = spreadRight, SpreadY = spreadUp };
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
        /// A pair of flares takes a chunk off every missile homing on the jet: more the nearer it is (by distance, owner
        /// 2026-12-29), more the harder the jet pulls (<see cref="FlarePull"/>), and more for each pair of the hold before it
        /// (<see cref="LockDef.FlareBurst"/>). The burst builds on each missile by itself (owner, 2026-12-30), so a staggered one
        /// meets a fresh burst, and it runs down once the button is let go.
        /// </summary>
        private void FlareChunks(Aircraft a)
        {
            var k = WeaponDefs.Lock;
            float closest = k.FlareNone;
            foreach (var m in Missiles)
                if (Flareable(m, a)) closest = Math.Min(closest, Vector3.Distance(m.Position, a.Position));
            float pull = FlarePull(a), held = WeaponDefs.Flare.Interval + 2.5f * SimConfig.Dt; // a held button's pairs come a tick or two late
            foreach (var m in Missiles)
            {
                if (!Flareable(m, a)) continue;
                float d = Vector3.Distance(m.Position, a.Position);
                m.Burst = Math.Max(0f, m.Burst - k.FlareFade * Math.Max(0f, Time - m.BurstAt - held));
                m.Lock -= FlareChunk(d, MathF.Pow(k.FlareBurst, m.Burst)) * pull;
                if (m.Burst > 0f || d < k.FlareNone && d <= closest + k.FlareGroup) { m.Burst += 1f; m.BurstAt = Time; }
                if (m.Lock <= 0f) BreakLock(m, "flared off", WiderFlare(m));
            }
        }

        private static bool Flareable(Missile m, Aircraft a) => m.Alive && m.TargetId == a.Id && m.Homing(a.Id);

        /// <summary>
        /// What the jet's own pull does to its flares (owner, 2026-12-30): <see cref="LockDef.FlareStraight"/> flying straight, 1
        /// in this jet's normal full turn, however deep that is right now (<see cref="FlightBody.PullNow"/>), <see cref="LockDef.FlareOver"/> at the critical angle, limiter off. It goes by the
        /// angle of attack, so a slow jet pulling all it has gets it all; fast, the g counts. A stalled jet only falls: its g alone.
        /// </summary>
        public static float FlarePull(Aircraft a)
        {
            var k = WeaponDefs.Lock;
            float g = Math.Min((a.Acceleration + new Vector3(0, SimMath.G, 0)).Length() / (LockDef.FlarePullG * SimMath.G), 1f);
            float alpha = a.Body.InStall ? 0f : Math.Abs(a.Body.Alpha), fixedPull = a.Body.PullLimit;
            // By how far the stick is back, or a quarter of it would count as the full turn wherever that is a gentle one.
            // A gamepad stick is round: all of it back and to the side is 0.71 of each, and still a full pull.
            var stick = a.Body.Input;
            float back = SimMath.Clamp01(stick.Pitch), whole = Math.Min(back * MathF.Sqrt(2f), MathF.Sqrt(back * back + stick.Roll * stick.Roll));
            float full = Math.Max(SimMath.Lerp(fixedPull, a.Body.PullNow, Math.Min(whole, 1f)), 0.02f);
            float past = SimMath.InverseLerp(fixedPull, a.Body.Frame.Lift.CriticalAngle, alpha);
            if (past > 0f) return SimMath.Lerp(1f, k.FlareOver, past);
            float share = Math.Max(Math.Min(alpha / full, 1f), g);
            return SimMath.Lerp(k.FlareStraight, 1f, SimMath.InverseLerp(LockDef.FlareLevel, 1f, share));
        }

        /// <summary>The lock one pair takes off a missile this many metres away, in a burst that multiplies it by <paramref name="stack"/>.</summary>
        public static float FlareChunk(float distance, float stack)
        {
            var k = WeaponDefs.Lock;
            return k.FlareChunk * stack * FlareStrength(distance);
        }

        /// <summary>1 out to <see cref="LockDef.FlareFull"/>, 0 from <see cref="LockDef.FlareNone"/>, and a smooth S between: a half midway.</summary>
        public static float FlareStrength(float distance)
        {
            var k = WeaponDefs.Lock;
            float past = SimMath.Clamp01((distance - k.FlareFull) / Math.Max(k.FlareNone - k.FlareFull, 1f));
            return 1f - past * past * (3f - 2f * past);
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
        public float UntilSweep => Time < FirstSweep ? FirstSweep - Time : SimConfig.SweepPeriod - (Time - FirstSweep) % SimConfig.SweepPeriod;
        private float FirstSweep => Airfield != null ? AirfieldDef.FirstSweep : SimConfig.SweepFirst;

        /// <summary>Above the ground radar's floor: the next sweep shows it.</summary>
        public static bool OnSweep(Aircraft a) => a.Altitude >= SimConfig.SweepFloor;

        /// <summary>A formation (SimConfig.GroundRadarCell) gives one blip: the first jet of it that is above the floor.</summary>
        private bool HasBlip(Aircraft a)
        {
            if (!OnSweep(a)) return false;
            if (a.FormationSize < 2) return true;
            return Aircraft.Find(b => b.Alive && b.FormationId == a.FormationId && OnSweep(b)) == a;
        }

        private float _sweepStart = -1f; // before the first
        private readonly HashSet<int> _swept = new HashSet<int>(); // jets the beam has passed on this turn

        /// <summary>
        /// Where the ground radar's beam points while it is going round: radians clockwise from north (sim +Z), from the middle of the
        /// map. Null between sweeps. From the clock alone, like <see cref="UntilSweep"/>, so an online client draws the same one.
        /// </summary>
        public float? SweepBeam => Time < FirstSweep ? null : BeamAt((Time - FirstSweep) % SimConfig.SweepPeriod);

        private static float? BeamAt(float since)
        {
            float turn = Math.Min(SimConfig.SweepTurn, SimConfig.SweepPeriod);
            return since < turn ? MathF.Tau * since / turn : null;
        }

        /// <summary>The beam sees each jet as it passes. A formation is seen at once, by the first of its jets it reaches.</summary>
        private void UpdateSweep()
        {
            if (Time >= NextSweep)
            {
                NextSweep = Time + SimConfig.SweepPeriod;
                _sweepStart = Time;
                _swept.Clear();
                Emit(SimEventType.Sweep, -1, -1, Vector3.Zero, null);
            }
            if (_sweepStart < 0f || _swept.Count == Aircraft.Count) return;
            float beam = BeamAt(Time - _sweepStart) ?? MathF.Tau; // the turn over: whoever slipped back past it is seen now
            foreach (var a in Aircraft)
            {
                if (_swept.Contains(a.Id)) continue;
                float bearing = MathF.Atan2(a.Position.X, a.Position.Z);
                if ((bearing < 0f ? bearing + MathF.Tau : bearing) > beam) continue;
                foreach (var b in Aircraft)
                    if ((b == a || (a.Alive && b.Alive && b.FormationId == a.FormationId)) && _swept.Add(b.Id)) See(b);
            }
        }

        /// <summary>The beam passes this jet: the other teams get its blip, or lose an old one, and it is told it was seen.</summary>
        private void See(Aircraft a)
        {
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
            if (a.Alive && OnSweep(a)) Emit(SimEventType.Sweep, -1, a.Id, a.Position, null);
        }

        // ------------------------------------------------------------------ missiles

        /// <summary>
        /// Where the thing the missile is after is, and how it moves. A missile with lock left always knows where its jet is
        /// (owner, 2026-12-24): only its speed, its g limit and the ground hold it back. The jet is where it is
        /// <paramref name="share"/> of the way through the tick: standing still between the missiles' steps, it seemed to jump
        /// aside, and a missile about to hit needed 20 g for it.
        /// </summary>
        private bool Source(Missile m, float share, out Vector3 pos, out Vector3 vel)
        {
            pos = vel = Vector3.Zero;
            if (m.Track == TrackKind.Aircraft && Get(m.TrackId) is { Alive: true } a) { pos = Vector3.Lerp(a.PrevPosition, a.Position, share); vel = a.Velocity; return true; }
            if (m.Track == TrackKind.Flare && GetFlare(m.TrackId) is { } f) { pos = f.Position; vel = f.Velocity; return true; }
            return false;
        }

        private void StepMissiles(float dt, float share)
        {
            foreach (var m in Missiles)
            {
                if (!m.Alive) continue;
                m.PrevPosition = m.Position;
                if (m.IsBomb) { StepBomb(m, dt); continue; }
                bool sees = Source(m, share, out Vector3 tp, out Vector3 tv);
                if (!sees && m.Tracking) // its jet is gone, or its flare has burnt out
                {
                    bool jet = m.Homing(m.TargetId);
                    m.Track = TrackKind.None;
                    if (jet) Emit(SimEventType.MissileDefeated, Actor(m), m.TargetId, m.Position, "lost the target");
                }
                Vector3 want;
                if (sees &&
                    (m.Track != TrackKind.Flare || Vector3.Distance(tp, m.Position) < m.Def.FlareSnap * m.Speed))
                    want = MissileFlight.Guidance(m.Def, m.Position, m.Velocity, tp, tv);
                else want = new Vector3(0, SimMath.G, 0); // hold the line it was on
                if (m.Homing(m.TargetId)) StepLock(m, want, dt);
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
                // A missile still homing with lock left is a kill (owner: "if I still have threat when it gets to zero,
                // I'm going to die"); anything else that bursts near a jet hurts by distance as before.
                bool lethal = a.Id == m.TargetId && m.Homing(a.Id) && m.Lock > 0f;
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
        /// Rounds that hit a jet or a ground target in the last second: owner, serial and the tick. Online, a client flies the rounds itself and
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
            // Newest first; the ones that fly on are packed toward the end, in their order, and the rest cut off in one go: the
            // oldest go first, and each taken out by itself moved the whole list.
            int keep = Bullets.Count;
            for (int i = Bullets.Count - 1; i >= 0; i--)
            {
                var b = Bullets[i];
                StepRound(ref b, dt);
                bool remove = GunGround(b) || RoundGone(b); // the ground target first: this step may end in the ground behind it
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
                            // Spent beyond its reach, counted from where it was fired: not from where they met, which head-on is much nearer.
                            if (Vector3.Distance(b.Fired, p1 - a.Velocity * b.Age) > g.FarRange) continue;
                            remove = true;
                            SpentRounds.Add((b.OwnerId, b.Serial, Ticks));
                            Emit(SimEventType.GunHit, b.OwnerId, a.Id, b.Position, null);
                            Damage(a, g.Damage, Get(b.OwnerId), "guns");
                            break;
                        }
                    }
                }
                if (!remove) Bullets[--keep] = b;
            }
            if (keep > 0) Bullets.RemoveRange(0, keep);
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
                    _midAir = true;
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

        /// <summary>Probe (why-2v2): each jet fights, and is hurt by, only the enemy in its own place until that one is down.</summary>
        public static readonly bool Paired = System.Environment.GetEnvironmentVariable("PAIRED") == "1";
        public static Aircraft PairOf(World w, Aircraft a)
        {
            int slot = 0, n = 0;
            foreach (var x in w.Aircraft) { if (x == a) break; if (x.Team == a.Team) slot++; }
            foreach (var x in w.Aircraft) if (x.Team != a.Team && n++ == slot) return x;
            return null;
        }

        private void Damage(Aircraft target, float amount, Aircraft source, string weapon)
        {
            if (!target.Alive || amount <= 0f) return;
            if (Paired && source != null && PairOf(this, target) is { Alive: true } own && own != source) return;
            if (target.Health <= amount) Kill(target, source, weapon);
            else target.Health -= amount;
        }

        private void Kill(Aircraft a, Aircraft killer, string cause)
        {
            if (!a.Alive) return;
            _fell.Add((a, a.Health));
            a.Alive = false;
            a.Health = 0f;
            a.DownAt = Time;
            a.RespawnAt = BackAt(Time);
            a.DeathCause = killer != null ? $"{killer.Name} ({cause})" : cause;
            if (killer != null && killer.Team != a.Team) killer.Kills++;
            string text = killer != null ? $"{Tagged(killer)} killed {Tagged(a)} with {cause}" : $"{Tagged(a)} {cause}";
            Emit(SimEventType.Kill, killer?.Id ?? -1, a.Id, a.Position, text);
        }

        /// <summary>A jet's name with its team after it; in a free-for-all the name alone.</summary>
        private string Tagged(Aircraft a) => FreeForAll ? a.Name : $"{a.Name} [{TeamName(a.Team)}]";

        private void CheckMatchOver()
        {
            if (FreeForAll) { CheckFreeForAll(); return; }
            if (Airfield != null) { CheckAirfield(); return; }
            int a0 = AliveCount(0), a1 = AliveCount(1);
            if (a0 > 0 && a1 > 0 && Time < TimeLimit) return;
            State = MatchState.Over;
            Winner = a0 > a1 ? 0 : a1 > a0 ? 1 : a0 > 0 ? -1 : BestOfTheFallen()?.Team ?? -1;
            Emit(SimEventType.MatchOver, -1, -1, Vector3.Zero, WinnerText(false, Winner, null));
        }

        /// <summary>
        /// When the last jets go down on one tick, the match goes to the one that was hurt less before that, and level on that to
        /// the one with more energy (height, and speed as height). None of them if it was a mid-air: that is a draw, so a jet that
        /// is ahead gains nothing by ramming (owner, 2026-12-30).
        /// </summary>
        private Aircraft BestOfTheFallen()
        {
            if (_midAir) return null;
            (Aircraft Jet, float Hull) best = default;
            foreach (var f in _fell)
                if (best.Jet == null || f.Hull > best.Hull || f.Hull == best.Hull && Energy(f.Jet) > Energy(best.Jet)) best = f;
            return best.Jet;
        }
        private static float Energy(Aircraft a) => a.Position.Y + a.Speed * a.Speed / (2f * SimMath.G);
        private readonly List<(Aircraft Jet, float Hull)> _fell = new List<(Aircraft, float)>(); // the jets lost this tick, and the hull they had
        private bool _midAir; // two jets flew into each other this tick

        /// <summary>Who won, for a headline: a team, in a free-for-all a jet by name. A draw is the last jets lost in a mid-air, attack and defend level on everything, or a match cut short.</summary>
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
