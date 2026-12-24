using System;
using System.Collections.Generic;
using System.Numerics;
using AllTheCircles.Sim.Flight;

namespace AllTheCircles.Sim
{
    public enum GroundKind { Airfield }

    /// <summary>
    /// Something on the ground that the other side can designate, lock, gun and destroy. Not a jet: it has no flares, no
    /// radar and no heat model, so a missile locked on it keeps its lock until it arrives. Everyone knows where it is.
    /// </summary>
    public sealed class GroundTarget
    {
        /// <summary>From <see cref="World.FirstGroundId"/> up, so an id names a jet or a ground target, never both.</summary>
        public int Id;
        public GroundKind Kind;
        public string Name;
        /// <summary>The team it belongs to; <see cref="World.NoTeam"/>: nobody's, and anyone may shoot it.</summary>
        public int Team = World.NoTeam;
        /// <summary>On the ground, at its middle.</summary>
        public Vector3 Position;
        public Vector3 PrevPosition;
        public Vector3 Velocity;
        /// <summary>Which way it lies or faces (radians, 0 is +Z, clockwise).</summary>
        public float Heading;
        public float Health, MaxHealth;
        /// <summary>False: nobody can lock or hurt it.</summary>
        public bool Shootable = true;
        /// <summary>Its hit shape: an upright cylinder this wide (m, from the middle) and this tall.</summary>
        public float Radius, Height;
        public bool Alive => Health > 0f;
        public float Share => MaxHealth > 0f ? SimMath.Clamp01(Health / MaxHealth) : 0f;
        /// <summary>What missiles, pips and brackets point at: halfway up it.</summary>
        public Vector3 AimPoint => Position + new Vector3(0f, Height * 0.5f, 0f);

        /// <summary>Whether a step from <paramref name="from"/> to <paramref name="to"/> went through the hit shape.</summary>
        public bool Hit(Vector3 from, Vector3 to)
        {
            Vector3 a = from - Position, d = to - from;
            // The part of the step between the bottom (a little into the ground: slopes) and the top.
            float t0 = 0f, t1 = 1f, low = -Height, high = Height;
            if (MathF.Abs(d.Y) < 1e-6f) { if (a.Y < low || a.Y > high) return false; }
            else
            {
                float u = (low - a.Y) / d.Y, v = (high - a.Y) / d.Y;
                t0 = Math.Max(t0, Math.Min(u, v));
                t1 = Math.Min(t1, Math.Max(u, v));
                if (t0 > t1) return false;
            }
            // Its closest pass to the axis within that part.
            Vector3 fa = SimMath.Flat(a), fd = SimMath.Flat(d);
            float dd = fd.LengthSquared();
            float t = dd < 1e-6f ? t0 : Math.Clamp(-Vector3.Dot(fa, fd) / dd, t0, t1);
            return (fa + fd * t).LengthSquared() <= Radius * Radius;
        }
    }

    /// <summary>
    /// Attack and defend (owner, 2026-12-24): one team, drawn from the seed, defends an airfield. The attackers win by
    /// destroying it with missiles and gun runs; the defenders win if it still stands when the attackers are gone or time is up.
    /// </summary>
    public sealed class AirfieldDef
    {
        public float HealthPerAttacker = 130f;
        public float MissileDamage = 15f;
        public float GunDamage = 1.5f;       // a round
        public float DefenderDepth = 4000f;  // m behind the arena's middle that the defenders start...
        public float AttackerDepth = 25000f; // ...and the attackers in front of it: as far apart as in any match
        public const float SearchRadius = 4000f; // m from the arena's middle the field may lie: inside what the SAM sites leave clear at the end
        public const float RiseWeight = 0.15f;    // a metre of hill close round it counts as this much rough ground: hills block a low attack
        public const float HighWeight = 0.5f, LowRun = 600f; // and a metre the field stands too high to be reached under the radar floor, with this much room under it, as this much
        public const float RunwayLength = 1200f, RunwayWidth = 45f;
        public const float PadRadius = 750f, PadBlend = 1500f; // m: levelled ground round the field, and where it is the map's own again
        public const float HitRadius = 70f, HitHeight = 16f; // the hangars and fuel tanks beside the runway's middle
    }

    public sealed partial class World
    {
        public const int NoTeam = -1;
        /// <summary>Ground targets' ids start here: past any jet's, and small enough for the one byte ids travel in.</summary>
        public const int FirstGroundId = 100;
        public const int MaxGround = 24;

        public readonly List<GroundTarget> Ground = new List<GroundTarget>();
        /// <summary>The airfield being fought over, or null in every other mode.</summary>
        public GroundTarget Airfield { get; private set; }
        public int DefendingTeam => Airfield?.Team ?? NoTeam;

        public static bool IsGround(int id) => id >= FirstGroundId;

        public GroundTarget GetGround(int id)
        {
            int i = id - FirstGroundId;
            return i >= 0 && i < Ground.Count ? Ground[i] : null;
        }

        /// <summary>Whether a jet of <paramref name="team"/> may shoot at it.</summary>
        public static bool Hostile(GroundTarget g, int team) => g != null && g.Alive && g.Shootable && g.Team != team;

        public GroundTarget AddGround(GroundTarget g)
        {
            if (Ground.Count >= MaxGround) throw new InvalidOperationException($"at most {MaxGround} ground targets");
            g.Id = FirstGroundId + Ground.Count;
            g.PrevPosition = g.Position;
            Ground.Add(g);
            return g;
        }

        /// <summary>Which team defends in the match with this seed.</summary>
        public static int DefenderOf(int seed) => (int)(new SimRandom(seed ^ 0x1b873593).NextUInt() >> 7 & 1);

        /// <summary>
        /// Attack and defend: the airfield near the arena's middle, the defenders just behind it, the attackers as far off
        /// as teams always start. Every aircraft gets a bot unless a pilot is assigned afterwards.
        /// </summary>
        public static World CreateAirfieldMatch(IList<AircraftType> team0, IList<AircraftType> team1, int seed, Terrain terrain = null, float heading = 0f)
        {
            (Vector3 at, float lie) = FindField(terrain);
            terrain = terrain?.Levelled(at.X, at.Z, at.Y, AirfieldDef.PadRadius, AirfieldDef.PadBlend);
            var w = new World(seed, terrain) { StartHeading = heading };
            int defenders = DefenderOf(seed);
            var d = GroundDefs.Airfield;
            w._teamDepth[defenders] = d.DefenderDepth;
            w._teamDepth[1 - defenders] = d.AttackerDepth;
            float health = d.HealthPerAttacker * (defenders == 0 ? team1 : team0).Count;
            w.Airfield = w.AddGround(new GroundTarget
            {
                Kind = GroundKind.Airfield, Name = "Airfield", Team = defenders, Position = at, Heading = lie,
                Health = health, MaxHealth = health, Radius = AirfieldDef.HitRadius, Height = AirfieldDef.HitHeight,
            });
            float altitude = Math.Max(w.TeamAltitude(team0.Count, 0), w.TeamAltitude(team1.Count, 1));
            w.SpawnTeam(team0, 0, altitude);
            w.SpawnTeam(team1, 1, altitude);
            Sensors.Update(w);
            return w;
        }

        /// <summary>How far the highest ground 1.5 km round a place stands over it (m).</summary>
        public static float Rise(Terrain terrain, Vector3 at)
        {
            float high = terrain.Height(at.X, at.Z), here = high;
            for (int k = 0; k < 12; k++)
            {
                Vector3 p = at + SimMath.Yaw(SimMath.Forward, k * MathF.PI / 6f) * AirfieldDef.PadBlend;
                high = Math.Max(high, terrain.Height(p.X, p.Z));
            }
            return high - here;
        }

        /// <summary>What counts against a place whichever way its runway lies: the hills round it, and its own height.</summary>
        public static float SiteCost(Terrain terrain, Vector3 p) => AirfieldDef.RiseWeight * Rise(terrain, p)
            + AirfieldDef.HighWeight * Math.Max(0f, terrain.Height(p.X, p.Z) + AirfieldDef.LowRun - SimConfig.SweepFloor);

        /// <summary>The flattest dry strip near the arena's middle with the lowest hills round it, low enough to sneak up on, and which way its runway lies.</summary>
        public static (Vector3 Position, float Heading) FindField(Terrain terrain)
        {
            if (terrain == null) return (Vector3.Zero, 0f);
            float best = float.MaxValue, heading = 0f;
            Vector3 at = Vector3.Zero;
            const float step = 200f;
            int n = (int)(AirfieldDef.SearchRadius / step);
            for (int i = -n; i <= n; i++)
            for (int j = -n; j <= n; j++)
            {
                var p = new Vector3(i * step, 0f, j * step);
                if (p.Length() > AirfieldDef.SearchRadius) continue;
                float site = SiteCost(terrain, p);
                for (int k = 0; k < 6; k++)
                {
                    float h = k * MathF.PI / 6f;
                    float cost = Roughness(terrain, p, h) + site;
                    if (cost >= best) continue;
                    best = cost; at = p; heading = h;
                }
            }
            at.Y = Math.Max(terrain.Height(at.X, at.Z), 5f);
            return (at, heading);
        }

        /// <summary>How far the ground under a runway here rises and falls (m), and a lot more if any of it is water.</summary>
        public static float Roughness(Terrain terrain, Vector3 middle, float heading)
        {
            Vector3 along = SimMath.Yaw(SimMath.Forward, heading), across = SimMath.Yaw(along, MathF.PI * 0.5f);
            float low = float.MaxValue, high = float.MinValue;
            for (int s = -4; s <= 4; s++)
            for (int c = -1; c <= 2; c++) // the buildings are on its right
            {
                Vector3 p = middle + along * (s * AirfieldDef.RunwayLength / 8f) + across * (c * 80f);
                float h = terrain.Height(p.X, p.Z);
                low = Math.Min(low, h); high = Math.Max(high, h);
            }
            return high - low + (low < 3f ? 1000f + 3f - low : 0f);
        }

        // ------------------------------------------------------------------ being shot at

        /// <summary>
        /// Lock on a ground target: it builds as on a cold jet from dead astern, whatever the side, since a building has no
        /// tail to hide and no burner; only the angle off the nose counts, out to the range.
        /// </summary>
        public static float LockRate(Aircraft a, GroundTarget g)
        {
            var k = WeaponDefs.Lock;
            Vector3 to = g.AimPoint - a.Position;
            float d = to.Length();
            return d > k.Range || d < 1f ? 0f : k.Build * BoresightShare(SimMath.Angle(a.Forward, to));
        }

        /// <summary>The ground half of <see cref="UpdateLock"/>. True if this jet's lock is now on a ground target.</summary>
        private bool LockGround(Aircraft a, float dt)
        {
            if (Ground.Count == 0) return false;
            var k = WeaponDefs.Lock;
            int picked = a.Input.Designated - 1;
            GroundTarget best = null;
            float most = 0f;
            foreach (var g in Ground)
            {
                if (!Hostile(g, a.Team)) { a.Built.Remove(g.Id); continue; }
                a.Built.TryGetValue(g.Id, out float built);
                float rate = g.Id == picked ? LockRate(a, g) : 0f;
                built = rate > 0f ? Math.Min(k.Max, built + rate * dt) : Math.Max(0f, built - k.Drain * dt);
                if (built > 0f) a.Built[g.Id] = built; else a.Built.Remove(g.Id);
                if (g.Id == picked && built > 0f) { best = g; most = built; }
            }
            if (best == null || a.Missiles <= 0) return false;
            if (best.Id != a.LockTargetId) { a.LockInRange = false; a.NextEnvelope = 0f; }
            a.LockTargetId = best.Id;
            a.Lock = most;
            a.LockProgress = SimMath.Clamp01(most / Math.Max(k.Tone, 1f));
            if (Time >= a.NextEnvelope)
            {
                a.NextEnvelope = Time + 0.25f;
                a.LockInRange = MissileFlight.InRange(a.MissileKind, a, best.AimPoint, best.Velocity);
            }
            return true;
        }

        /// <summary>A missile's step through a hostile ground target, or its burst on the ground beside it.</summary>
        private bool GroundFuse(Missile m)
        {
            if (m.ShooterId == SamSites.ShooterId) return false; // the SAM sites are after jets: a stray one does the field no harm
            foreach (var g in Ground)
            {
                if (!Hostile(g, m.Team) || !g.Hit(m.PrevPosition, m.Position)) continue;
                m.Alive = false;
                Emit(SimEventType.MissileHit, m.ShooterId, g.Id, m.Position, $"{m.Def.Name} hit the {g.Name.ToLowerInvariant()}");
                Damage(g, GroundDefs.Airfield.MissileDamage, Get(m.ShooterId), "missile");
                return true;
            }
            return false;
        }

        private bool GunGround(in Bullet b)
        {
            foreach (var g in Ground)
            {
                if (!Hostile(g, b.Team) || !g.Hit(b.PrevPosition, b.Position)) continue;
                SpentRounds.Add((b.OwnerId, b.Serial, Ticks));
                Emit(SimEventType.GunHit, b.OwnerId, g.Id, b.Position, null);
                Damage(g, GroundDefs.Airfield.GunDamage, Get(b.OwnerId), "guns");
                return true;
            }
            return false;
        }

        private void Damage(GroundTarget g, float amount, Aircraft source, string weapon)
        {
            if (!g.Alive || amount <= 0f) return;
            g.Health = Math.Max(0f, g.Health - amount);
            if (g.Alive) return;
            string by = source != null ? $"{Tagged(source)} destroyed the {g.Name.ToLowerInvariant()} with {weapon}" : $"the {g.Name.ToLowerInvariant()} was destroyed";
            Emit(SimEventType.GroundKill, source?.Id ?? -1, g.Id, g.Position, by);
        }

        /// <summary>
        /// The airfield gone, or nobody left to defend it: the attackers win. The attackers all down (even if the last
        /// defender went with them), or time up with it standing: the defenders do.
        /// </summary>
        private void CheckAirfield()
        {
            int attackers = 1 - DefendingTeam;
            int winner = !Airfield.Alive ? attackers
                : AliveCount(attackers) == 0 || Time >= TimeLimit ? DefendingTeam
                : AliveCount(DefendingTeam) == 0 ? attackers : NoTeam;
            if (winner == NoTeam) return;
            State = MatchState.Over;
            Winner = winner;
            Emit(SimEventType.MatchOver, -1, -1, Vector3.Zero, $"{TeamName(winner)} team wins");
        }
    }
}
