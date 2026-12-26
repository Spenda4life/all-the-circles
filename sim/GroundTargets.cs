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
    /// Attack and defend (owner, 2026-12-24 and 25): a match of two rounds over an island with an airbase. One team, drawn from
    /// the seed, defends it first; then they change over. The attackers win a round by destroying it with missiles and gun runs;
    /// the defenders win it if the base still stands when the attackers are gone or the carrier group gets there.
    /// </summary>
    public sealed class AirfieldDef
    {
        public float HealthPerAttacker = 110f;
        public float MissileDamage = 15f;
        public float GunDamage = 1.5f;       // a round
        public float DefenderDepth = 1500f;  // m behind the base that the defenders start, over their island...
        public float AttackerDepth = 20f * 1852f; // ...and the attackers from it: 20 nautical miles (owner, 2026-12-25), any way round
        public float Reinforcements = 360f;  // s until the carrier group is there and the defenders have held
        public const float RunwayLength = 1200f, RunwayWidth = 45f;
        public const float RunwayLies = 0.6f; // rad: which way the runway lies on the island
        public const float HitRadius = 70f, HitHeight = 16f; // the hangars and fuel tanks beside the runway's middle
    }

    /// <summary>What a round of attack and defend came to: all the second one needs to know of the first.</summary>
    public struct RoundResult
    {
        public int Winner;
        public int Ticks;
        /// <summary>What the base had left, in 65535ths: as a snapshot carries it, so a client reckons with the host's number.</summary>
        public int Left;

        public static RoundResult Of(World w) => new RoundResult { Winner = w.Winner, Ticks = w.Ticks, Left = InSteps(w.Airfield.Share) };

        /// <summary>A share in 65535ths, rounded up: a base still standing never reads 0.</summary>
        public static int InSteps(float share) => Math.Clamp((int)MathF.Ceiling(share * 65535f - 0.01f), share > 0f ? 1 : 0, 65535);
    }

    /// <summary>
    /// The carrier battle group on its way to the island (owner, 2026-12-25): the round's clock, as something to see. It comes
    /// from the side the attackers don't, and is there when the time is up. Its place follows from the clock alone; it does nothing else.
    /// </summary>
    public static class CarrierGroup
    {
        public const float Speed = 15.4f;       // m/s: 30 knots
        public const float Arrives = 9000f;     // m from the base: close in, still in deep water
        /// <summary>Each ship's place in the group: to the right of the carrier and ahead of it (m). The carrier is first.</summary>
        public static readonly Vector2[] Places = { new Vector2(0f, 0f), new Vector2(-900f, 700f), new Vector2(900f, 700f), new Vector2(0f, -1100f) };

        /// <summary>Which way it sails.</summary>
        public static Vector3 Course(World w) => SimMath.Yaw(new Vector3(0f, 0f, w.DefendingTeam == 0 ? 1f : -1f), w.StartHeading);

        public static Vector3 Position(World w, int ship, float time)
        {
            Vector3 along = Course(w), right = SimMath.Yaw(along, MathF.PI * 0.5f);
            float left = Math.Max(0f, w.ReinforcementsAt - time) * Speed;
            return along * (Places[ship].Y - Arrives - left) + right * Places[ship].X;
        }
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

        /// <summary>The round of attack and defend this is: 0, then 1 with the sides changed over.</summary>
        public int Round { get; private set; }
        /// <summary>In the second round, how the first ended.</summary>
        public RoundResult FirstRound { get; private set; }
        /// <summary>When the carrier group is there (s). The second round can be decided sooner: <see cref="TimeLimit"/>.</summary>
        public float ReinforcementsAt { get; private set; }
        /// <summary>The second round, and the first one's attackers won theirs: the new ones have only as long as it took them.</summary>
        public bool TimeToBeat => Round == 1 && FirstRound.Winner == DefendingTeam;
        /// <summary>This round is over and there is another to fly.</summary>
        public bool RoundToCome => Airfield != null && Round == 0 && State == MatchState.Over;

        /// <summary>
        /// Attack and defend: the airbase at the middle of the island, the defenders over it, the attackers far out to sea in a
        /// direction drawn from the seed, another each round. Every aircraft gets a bot unless a pilot is assigned afterwards.
        /// </summary>
        public static World CreateAirfieldMatch(IList<AircraftType> team0, IList<AircraftType> team1, int seed, Terrain terrain = null, int round = 0, RoundResult first = default)
        {
            int drawn = seed ^ round * 0x5f356495;
            var w = new World(drawn, terrain) { StartHeading = new SimRandom(drawn ^ 0x2c1b3c6d).Range(0f, 2f * MathF.PI), Round = round, FirstRound = first };
            int defenders = DefenderOf(seed) ^ round;
            var d = GroundDefs.Airfield;
            w._teamDepth[defenders] = d.DefenderDepth;
            w._teamDepth[1 - defenders] = d.AttackerDepth;
            float health = d.HealthPerAttacker * (defenders == 0 ? team1 : team0).Count;
            w.Airfield = w.AddGround(new GroundTarget
            {
                Kind = GroundKind.Airfield, Name = "Airbase", Team = defenders, Position = new Vector3(0f, terrain?.Height(0f, 0f) ?? 0f, 0f), Heading = AirfieldDef.RunwayLies,
                Health = health, MaxHealth = health, Radius = AirfieldDef.HitRadius, Height = AirfieldDef.HitHeight,
            });
            w.ReinforcementsAt = d.Reinforcements;
            w.TimeLimit = w.TimeToBeat ? Math.Min(d.Reinforcements, first.Ticks / SimConfig.TickRate) : d.Reinforcements;
            float altitude = Math.Max(w.TeamAltitude(team0.Count, 0), w.TeamAltitude(team1.Count, 1));
            w.SpawnTeam(team0, 0, altitude);
            w.SpawnTeam(team1, 1, altitude);
            Sensors.Update(w);
            return w;
        }

        /// <summary>
        /// Who won a match of two rounds: the team that won both; each having taken the base, the one that did it sooner; each
        /// having held it, the one that did it more damage, or level on that, the one that shot the attackers down sooner. Else a draw (-1).
        /// </summary>
        public static int MatchWinner(in RoundResult first, in RoundResult second, int firstDefenders)
        {
            if (first.Winner == second.Winner) return first.Winner;
            int attackedFirst = 1 - firstDefenders;
            int lead = first.Winner == attackedFirst ? second.Ticks - first.Ticks : second.Left - first.Left;
            if (lead == 0) lead = first.Ticks - second.Ticks; // both held, undamaged or alike
            return lead > 0 ? attackedFirst : lead < 0 ? firstDefenders : -1;
        }

        /// <summary>The winner to announce: the match's once its last round is flown, a round's before that.</summary>
        public int FinalWinner => Airfield == null || Round == 0 || State != MatchState.Over ? Winner : MatchWinner(FirstRound, RoundResult.Of(this), 1 - DefendingTeam);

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
            int final = FinalWinner;
            Emit(SimEventType.MatchOver, -1, -1, Vector3.Zero, Round == 0 ? $"{TeamName(winner)} team wins the first round" : WinnerText(false, final, null));
        }
    }
}
