using System;
using System.Collections.Generic;
using System.Numerics;
using AllTheCircles.Sim.Flight;

namespace AllTheCircles.Sim
{
    public enum GroundKind { Airfield }

    /// <summary>
    /// Something on the ground that the other side can designate, bomb, gun and destroy. Missiles
    /// don't lock it or hurt it (owner, 2026-12-30). Everyone knows where it is.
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
        /// <summary>False: nobody can designate or hurt it.</summary>
        public bool Shootable = true;
        /// <summary>Its hit shape: an upright cylinder this wide (m, from the middle) and this tall.</summary>
        public float Radius, Height;
        public bool Alive => Health > 0f;
        public float Share => MaxHealth > 0f ? SimMath.Clamp01(Health / MaxHealth) : 0f;
        /// <summary>What pips and brackets point at: halfway up it.</summary>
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
    /// the seed, defends it first; then they change over. The attackers win a round by destroying it with bombs and gun runs;
    /// the defenders win it if the base still stands when the attackers are gone or the carrier group gets there.
    /// </summary>
    public sealed class AirfieldDef
    {
        // Two bombs, or a bomb and some gun runs (owner, 2026-12-30), however many attack it: a bomb takes half, 67 rounds the other half.
        public float Health = 100f;
        public float BombDamage = 50f;
        public float GunDamage = 0.75f;      // a round: more than one run before the gun overheats (60 rounds) for half of it
        public int Bombs = 1;                // each attacker's
        public const float BombReach = 120f; // m from the base's middle: a bomb that lands inside does all its damage, one outside none
        public float DefenderDepth = 1500f;  // m from the base's middle that the defenders start, over their island, on a heading of their own (World.TeamHeading)...
        public float AttackerDepth = 15f * 1852f; // ...and the attackers from it: 15 nautical miles (owner, 2026-12-30; 20 before), any way round
        /// <summary>The first ground sweep (s), 10 in every other mode: it is what shows defenders where a high attacker comes from (owner, 2026-12-30: that is to be a surprise).</summary>
        public const float FirstSweep = 30f;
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
    /// from a side of its own, which says nothing about the attackers' (owner, 2026-12-30), and is at the base's island when the
    /// time is up. Its place follows from the clock alone; it does nothing else.
    /// </summary>
    public static class CarrierGroup
    {
        public const float Speed = 15.4f;       // m/s: 30 knots
        /// <summary>Each ship's place in the group: to the right of the carrier and ahead of it (m). The carrier is first, and leads: she is the one that comes in to the island.</summary>
        public static readonly Vector2[] Places = { new Vector2(0f, 0f), new Vector2(-900f, -400f), new Vector2(900f, -400f), new Vector2(0f, -1200f) };
        private const float Nearest = 1200f, Draught = 25f, Length = 250f; // m from the base; of water a ship needs, under her and this far ahead

        /// <summary>
        /// Which way it sails: at the base from a side drawn from the seed, at least <see cref="OffTheChain"/> off the line of the
        /// island chain, or the outer islands would stop it miles short of the base's.
        /// </summary>
        public static Vector3 Course(World w)
        {
            var draw = new SimRandom(w.Seed ^ 0x3ad8025f);
            float off = draw.Range(OffTheChain, MathF.PI - OffTheChain);
            return SimMath.Yaw(-SimMath.Forward, AirfieldDef.RunwayLies + (draw.Value() < 0.5f ? off : -off)); // off: the bearing it comes from
        }
        private const float OffTheChain = MathF.PI / 4f; // rad

        public static Vector3 Position(World w, int ship, float time)
        {
            Vector3 along = Course(w), right = SimMath.Yaw(along, MathF.PI * 0.5f);
            float left = Math.Max(0f, w.ReinforcementsAt - time) * Speed;
            return along * (Places[ship].Y - w.CarrierArrives - left) + right * Places[ship].X;
        }

        /// <summary>
        /// How far from the base she is when the time is up (m): off the island chain's shore on her side, as near as every ship
        /// has water (owner, 2026-12-30: the group arrives at the base's island).
        /// </summary>
        internal static float Arrival(World w)
        {
            if (w.Terrain == null) return Nearest;
            Vector3 along = Course(w), right = SimMath.Yaw(along, MathF.PI * 0.5f);
            for (float d = Flight.Terrain.IslandReach + 1500f; d > Nearest; d -= Flight.Terrain.Cell)
                foreach (var place in Places)
                    for (float ahead = 0f; ahead <= Length; ahead += Flight.Terrain.Cell)
                    {
                        Vector3 p = along * (place.Y - d + ahead) + right * place.X;
                        if (w.Terrain.Height(p.X, p.Z) > -Draught) return d + Flight.Terrain.Cell;
                    }
            return Nearest;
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
        /// <summary>When the carrier group is there (s): the end of either round.</summary>
        public float ReinforcementsAt { get; private set; }
        /// <summary>How far from the base it stops (<see cref="CarrierGroup.Arrival"/>).</summary>
        internal float CarrierArrives => _carrierArrives ??= CarrierGroup.Arrival(this);
        private float? _carrierArrives;
        /// <summary>The second round, and the first one's attackers took the base: seconds they needed (the new ones win the match by being sooner). Else null. It ends nothing (owner, 2026-12-30).</summary>
        public float? TimeToBeat => Round == 1 && FirstRound.Winner == DefendingTeam ? FirstRound.Ticks / SimConfig.TickRate : null;
        /// <summary>This round is over and there is another to fly.</summary>
        public bool RoundToCome => Airfield != null && Round == 0 && State == MatchState.Over;

        /// <summary>
        /// Attack and defend: the airbase at the middle of the island, the defenders over it, the attackers far out to sea in a
        /// direction drawn from the seed, another each round. Which way the defenders start and face is a
        /// draw of its own. Every aircraft gets a bot unless a pilot is assigned afterwards.
        /// </summary>
        public static World CreateAirfieldMatch(IList<AircraftType> team0, IList<AircraftType> team1, int seed, Terrain terrain = null, int round = 0, RoundResult first = default)
        {
            int drawn = seed ^ round * 0x5f356495;
            var draw = new SimRandom(drawn ^ 0x2c1b3c6d);
            var w = new World(drawn, terrain) { StartHeading = draw.Range(0f, 2f * MathF.PI), Round = round, FirstRound = first };
            int defenders = DefenderOf(seed) ^ round;
            var d = GroundDefs.Airfield;
            w._teamDepth[defenders] = d.DefenderDepth;
            w._teamDepth[1 - defenders] = d.AttackerDepth;
            w._defenderHeading = draw.Range(0f, 2f * MathF.PI);
            w.NextSweep = AirfieldDef.FirstSweep;
            w.Airfield = w.AddGround(new GroundTarget
            {
                Kind = GroundKind.Airfield, Name = "Airbase", Team = defenders, Position = new Vector3(0f, terrain?.Height(0f, 0f) ?? 0f, 0f), Heading = AirfieldDef.RunwayLies,
                Health = d.Health, MaxHealth = d.Health, Radius = AirfieldDef.HitRadius, Height = AirfieldDef.HitHeight,
            });
            w.ReinforcementsAt = d.Reinforcements;
            w.TimeLimit = d.Reinforcements;
            float altitude = Math.Max(w.TeamAltitude(team0.Count, 0), w.TeamAltitude(team1.Count, 1));
            w.SpawnTeam(team0, 0, altitude);
            w.SpawnTeam(team1, 1, altitude);
            foreach (var a in w.Aircraft) if (a.Team != defenders) { a.Bombs = d.Bombs; a.UpdateStores(); }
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

        /// <summary>The ground target this jet has designated and may bomb, or null: then its missile button is for jets.</summary>
        public GroundTarget BombTarget(Aircraft a) => GetGround(a.Input.Designated - 1) is { } g && Hostile(g, a.Team) ? g : null;

        /// <summary>
        /// The missile button with the enemy base designated (owner's bomb, 2026-12-30; the button is the agent's pick): one bomb
        /// falls away with the jet's own speed. It can be dropped anywhere; the HUD's mark shows where it would land.
        /// </summary>
        public bool TryDropBomb(Aircraft a)
        {
            var g = BombTarget(a);
            if (g == null || a.Bombs <= 0 || a.MissileCooldown > 0f) return false;
            a.Bombs--;
            a.UpdateStores();
            a.MissileCooldown = SimConfig.MissileLaunchCooldown;
            var m = new Missile
            {
                Id = _nextId++, Def = WeaponDefs.Bomb, ShooterId = a.Id, Team = a.Team, TargetId = g.Id, TrackId = g.Id, Track = TrackKind.Bomb,
                Position = Bombing.From(a), Velocity = a.Velocity, Mass = WeaponDefs.Bomb.LaunchMass, Lock = 0f,
            };
            m.PrevPosition = m.Position;
            Missiles.Add(m);
            Emit(SimEventType.BombDropped, a.Id, g.Id, m.Position, $"{a.Name} dropped a bomb");
            return true;
        }

        /// <summary>One step of a bomb's fall. It bursts on the ground, the sea or the base itself, and hurts only the base.</summary>
        private void StepBomb(Missile m, float dt)
        {
            MissileFlight.Step(m.Def, ref m.Position, ref m.Velocity, ref m.Mass, m.Age, Vector3.Zero, dt);
            m.Age += dt;
            var g = GetGround(m.TargetId);
            bool struck = g != null && g.Hit(m.PrevPosition, m.Position);
            if (!struck && m.Position.Y > Surface(m.Position) && m.Age < m.Def.MaxAge) return;
            m.Alive = false;
            m.Position.Y = Math.Max(m.Position.Y, Surface(m.Position));
            float miss = g == null ? float.MaxValue : SimMath.Flat(m.Position - g.Position).Length();
            bool hurt = Hostile(g, m.Team) && miss <= AirfieldDef.BombReach;
            string where = g == null || miss > 9000f ? "missed" : $"missed the {g.Name.ToLowerInvariant()} by {miss / 0.3048f:0} ft";
            Emit(SimEventType.BombBurst, m.ShooterId, hurt ? g.Id : -1, m.Position, hurt ? $"bomb hit the {g.Name.ToLowerInvariant()}" : $"bomb {where}");
            if (hurt) Damage(g, GroundDefs.Airfield.BombDamage, Get(m.ShooterId), "a bomb");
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
