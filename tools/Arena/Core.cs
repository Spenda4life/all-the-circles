using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using AllTheCircles.Sim;
using AllTheCircles.Sim.Flight;
using AllTheCircles.Sim.Net;

namespace AllTheCircles.Arena
{
    /// <summary>A bot of any generation: a pilot that may be given a part in a team plan.</summary>
    public interface IBot : IPilot { Role Role { get; set; } }

    /// <summary>Numbers to set on a generation's Cfg by name ("Level.GunCone" reaches into a field).</summary>
    public sealed class Settings
    {
        public readonly SortedDictionary<string, float> Values = new SortedDictionary<string, float>(StringComparer.Ordinal);
        /// <summary>The numbers under this pairing's prefix (RR, RX, XR, XX; TRR and so on for matches of teams), without it; null: those with none.</summary>
        public Settings Part(string pairing)
        {
            var s = new Settings();
            foreach (var (k, v) in Values)
            {
                int t = k[0] is 'T' or 'L' ? 1 : 0;
                bool has = k.Length > 3 + t && k[2 + t] == '.' && k[t] is ('R' or 'X') && k[1 + t] is ('R' or 'X');
                if (pairing == null ? !has : has && k.StartsWith(pairing + ".", StringComparison.Ordinal)) s.Values[has ? k[(3 + t)..] : k] = v;
            }
            return s;
        }

        public T Fill<T>(T cfg) where T : class
        {
            foreach (var (k, v) in Values)
            {
                object at = cfg;
                var parts = k.Split('.');
                for (int i = 0; i < parts.Length; i++)
                {
                    var f = at.GetType().GetField(parts[i]) ?? throw new ArgumentException($"{cfg.GetType()} has no number {k}");
                    if (i < parts.Length - 1) { at = f.GetValue(at); continue; }
                    var t = Nullable.GetUnderlyingType(f.FieldType) ?? f.FieldType;
                    f.SetValue(at, t == typeof(bool) ? v > 0.5f : t == typeof(int) ? (int)MathF.Round(v) : (object)v);
                }
            }
            return cfg;
        }
    }

    /// <summary>A named contender: a generation and the numbers changed on it. Written Gen1, Gen1:BotPatience=20,... or Gen1@file (lines of name=value).</summary>
    public sealed class Entrant
    {
        public string Name;
        public Settings Set = new Settings();
        private Func<int, Settings, IBot> _make;
        public IBot Make(int seed) => _make(seed, Set);

        public static Entrant Parse(string text)
        {
            var e = new Entrant { Name = text };
            string gen = text;
            int at = text.IndexOfAny(new[] { ':', '@' });
            if (at > 0)
            {
                gen = text[..at];
                string rest = text[(at + 1)..];
                int more = rest.IndexOf(':');
                if (text[at] == '@')
                {
                    string file = more < 0 ? rest : rest[..more];
                    e.Name = $"{gen}@{Path.GetFileNameWithoutExtension(file)}" + (more < 0 ? "" : rest[more..]);
                    foreach (var line in File.ReadAllLines(file)) e.Add(line);
                    rest = more < 0 ? "" : rest[(more + 1)..];
                }
                foreach (var p in rest.Split(',', StringSplitOptions.RemoveEmptyEntries)) e.Add(p);
            }
            e._make = Factory(gen);
            e._make(1, e.Set); // a wrong name fails here, not in a worker
            return e;
        }

        public static Entrant Of(string gen, Settings set, string name) => new Entrant { Name = name, Set = set, _make = Factory(gen) };

        private void Add(string line)
        {
            int hash = line.IndexOf('#');
            if (hash >= 0) line = line[..hash];
            if (line.Trim().Length == 0) return;
            var kv = line.Split('=');
            Set.Values[kv[0].Trim()] = float.Parse(kv[1], CultureInfo.InvariantCulture);
        }

        private static Func<int, Settings, IBot> Factory(string gen)
        {
            if (gen == "sim") return (seed, _) => new SimBot(seed);
            var t = Assembly.GetExecutingAssembly().GetType($"AllTheCircles.Gens.{gen}.Entry") ?? throw new ArgumentException($"no generation {gen}");
            return (Func<int, Settings, IBot>)Delegate.CreateDelegate(typeof(Func<int, Settings, IBot>), t.GetMethod("Make"));
        }

        /// <summary>The bot in sim/ as it stands, Hard: to check a frozen copy against.</summary>
        private sealed class SimBot : IBot, IBotPilot
        {
            private readonly BotBrain _b;
            public SimBot(int seed) { _b = new BotBrain(seed) { Level = BotLevels.Hard }; }
            public Role Role { get => _b.Role; set => _b.Role = value; }
            public void Think(World w, Aircraft a, float dt, ref ControlInput i) => _b.Think(w, a, dt, ref i);
        }
    }

    /// <summary>One match to fly: which entrant sits on which team, the jets, and the seed that sets the rest (start spot, plans, every bot's dice).</summary>
    public struct Bout
    {
        public int Seed, Size;
        public Entrant T0, T1;
        /// <summary>1v1 only: the jets of team 0 and team 1; -1 draws them from the seed as the game does.</summary>
        public int J0, J1;
        /// <summary>1v1 only: 1 + the team that starts in front, with the other already behind it (<see cref="Chased"/>); 0: the game's own start.</summary>
        public int Front;
        /// <summary>Not a whole match but a training set (Perch.cs): 0 no, else 1 + which one, and the team that starts behind.</summary>
        public int Perch, Attacker;
    }

    public sealed class Result
    {
        public int Winner = -1, Size = 1;
        public float Time;
        public int[] Guns = new int[2], Missiles = new int[2], Crashes = new int[2], Sams = new int[2], MidAirs = new int[2], OwnMidAirs = new int[2], Left = new int[2], Shots = new int[2], Hits = new int[2];
        public ulong Hash;
        /// <summary>Jet-seconds near an enemy, and those of them offensive and defensive (Advantage.Of), by team.</summary>
        public float[] Near = new float[2], Off = new float[2], Def = new float[2];
        /// <summary>Offensive less defensive share of the time near an enemy, -1 to 1.</summary>
        public float Edge(int team) => Near[team] > 0f ? (Off[team] - Def[team]) / Near[team] : 0f;
        // For evolving only (never set for a result that counts): what a win the SAM sites hand over is worth, 1 as much as any other
        // and 0.5 a draw, what flying into the ground costs on top of the loss, and what a collision with an enemy costs each of the two
        // (without it a bot learns not to dodge, because the one that dodges gives up the shot). So it learns to win with its own weapons.
        private static readonly float SamWorth = Env("ARENA_SAM", 1f), CrashCost = Env("ARENA_CRASH", 0f), MidAirCost = Env("ARENA_MIDAIR", 0f),
            // 1v1: what a fight that the SAM sites end is worth to both, winner and loser: keeping away until they fire is a trick, not a fight (Michael, 2026-12-31). Below 0: off.
            Stall = Env("ARENA_STALL", -1f),
            // In team matches the share of the score that goes by how many of each side are left, not only by who won: the same
            // question with less noise in it, so fewer matches tell two bots apart.
            LeftShare = Env("ARENA_LEFT", 0f),
            // 1v1: the share of the score that goes by whose gun hit more: the same question with less noise in it while one side loses most fights.
            HitShare = Env("ARENA_HITS", 0f);
        // Owner, 2026-12-30: time offensive against defensive counts in training. A fight all offensive is worth this much more, one all defensive as much less.
        private static readonly float PosWorth = Env("ARENA_POS", 0f);
        // ARENA_GAIN: what the two-circle position gains are worth, ours less theirs over all of them (and 2, so a lone one counts little), for the rate jet's goal there.
        internal static readonly float GainWorth = Env("ARENA_GAIN", 0f);
        // ARENA_GAIN_KIND: whose goal: 1 two-circle (rate jet), -1 one-circle (radius jet).
        internal static readonly int GainKind = (int)Env("ARENA_GAIN_KIND", 1f);
        /// <summary>Two-circle position gains by team, counted only with ARENA_GAIN set.</summary>
        public int[] TwoCircle = new int[2];
        private static float Env(string name, float or) => float.TryParse(Environment.GetEnvironmentVariable(name), NumberStyles.Float, CultureInfo.InvariantCulture, out var v) ? v : or;
        // Every win counts in full, head-on gun kills too (Michael, 2026-12-30 22:15): HeadOn is only for the reports.
        public int[] HeadOn = new int[2];
        /// <summary>Kills by gun and missile by where the shot came from, off the victim's tail: behind (to 60 deg), side, front (from 120). A missile counts as it was fired, the shooter's last at that jet.</summary>
        public int[] Behind = new int[2], Side = new int[2], Front = new int[2];
        /// <summary>A training set (Bout.Perch): what it was worth to the attacker, and which team that was; -1: a whole match.</summary>
        public int Attacker = -1; public float Worth;
        /// <summary>ARENA_CLEAN=1 (Michael, 2027-01-02): fights that end in a draw, or in which a SAM site killed a jet, count for nobody. Always look at how many: a losing bot could hide there by stalling.</summary>
        public static readonly bool Clean = Environment.GetEnvironmentVariable("ARENA_CLEAN") == "1";
        public bool Counts => Winner >= 0 && Sams[0] + Sams[1] == 0;
        public bool Void => Clean && (Winner < 0 || Sams[0] + Sams[1] > 0);

        public float Score(int team)
        {
            if (Void) return 0.5f;
            float s = Plain(team);
            return HitShare > 0f && Size == 1 && Attacker < 0 ? s + HitShare * (0.5f + 0.5f * MathF.Tanh((Hits[team] - Hits[1 - team]) / 25f) - s) : s;
        }
        private float Plain(int team)
        {
            if (Attacker >= 0) return team == Attacker ? Worth : 1f - Worth;
            float edge = PosWorth > 0f ? PosWorth * Edge(team) : 0f;
            if (GainWorth > 0f) edge += GainWorth * (TwoCircle[team] - TwoCircle[1 - team]) / (TwoCircle[0] + TwoCircle[1] + 2f);
            if (Stall >= 0f && Size == 1 && (Sams[0] + Sams[1] > 0 || Winner < 0 && Time >= Flier.Longest - 1f)) return Stall; // cut short by ARENA_LONGEST is no draw: half a win for it would pay for keeping away
            if (Winner < 0) return 0.5f + edge;
            float s = Winner == team ? 1f : 0f;
            if (LeftShare > 0f && Size > 1) s += LeftShare * (0.5f + 0.5f * (Left[team] - Left[1 - team]) / Size - s);
            if (Sams[0] + Sams[1] > 0) s = 0.5f + (s - 0.5f) * (2f * SamWorth - 1f);
            return s + edge - (Crashes[team] > 0 ? CrashCost : 0f) - (MidAirs[0] > 0 && MidAirs[1] > 0 ? MidAirCost : 0f);
        }
    }

    public static class Flier
    {
        public static float Longest = float.TryParse(Environment.GetEnvironmentVariable("ARENA_LONGEST"), NumberStyles.Float, CultureInfo.InvariantCulture, out var most) ? most : 1800f; // s; shorter only while evolving: an undecided fight counts half

        public static World Build(Bout b, Terrain terrain)
        {
            World w;
            if (b.Front > 0) w = Chased.Start(b, terrain);
            else if (b.Perch > 0) w = Arena.Perch.Set(b.Seed, b.Perch - 1, b.Attacker, b.J0, b.J1, terrain);
            else if (b.J0 >= 0)
            {
                var spot = StartSpots.Of(b.Seed);
                w = World.CreateMatch(Team(b.J0), Team(b.J1), b.Seed, terrain.At(spot), spot.Heading);
            }
            else w = MatchSetup.Create(new MatchStart { Seed = b.Seed, TeamSize = b.Size }, terrain);
            AircraftType[] Team(int jet) { var t = new AircraftType[b.Size]; Array.Fill(t, (AircraftType)jet); return t; }
            var pick = new SimRandom(b.Seed ^ 0x5bd1e995);
            int[] plan = { (int)(pick.NextUInt() % (uint)Plans.All.Count), (int)(pick.NextUInt() % (uint)Plans.All.Count) };
            int[] n = { 0, 0 };
            foreach (var a in w.Aircraft)
            {
                // The dice go with the seat, not with who sits in it, so a swap changes nothing else.
                var bot = (a.Team == 0 ? b.T0 : b.T1).Make((int)(pick.NextUInt() >> 1));
                bot.Role = Plans.All[plan[a.Team]].RoleFor(n[a.Team]++, b.Size);
                a.Pilot = bot;
                a.Rounds = -1;
            }
            return w;
        }

        private const int Look = 6;

        /// <summary>Each jet against every enemy near it: offensive if it is on somebody's tail, defensive if somebody is on its own; both at once is neither.</summary>
        private static void Position(World w, Result r)
        {
            const float dt = Look * SimConfig.Dt;
            foreach (var a in w.Aircraft)
            {
                if (!a.Alive) continue;
                bool near = false, off = false, def = false;
                foreach (var b in w.Aircraft)
                {
                    if (b.Team == a.Team || !b.Alive || System.Numerics.Vector3.DistanceSquared(a.Position, b.Position) > Advantage.Near * Advantage.Near) continue;
                    near = true;
                    int at = Advantage.Of(a, b);
                    off |= at > 0; def |= at < 0;
                }
                if (!near) continue;
                r.Near[a.Team] += dt;
                if (off && !def) r.Off[a.Team] += dt;
                if (def && !off) r.Def[a.Team] += dt;
            }
        }

        public static Result Fly(Bout b, Terrain terrain, bool hash = false, Action<World> each = null)
        {
            if (b.Perch > 0) { var g = Arena.Perch.Fly(b, terrain); return new Result { Attacker = b.Attacker, Worth = Arena.Perch.Worth(g), Winner = g.End == 0 ? -1 : g.End > 0 ? b.Attacker : 1 - b.Attacker, Time = g.Time }; }
            var w = Build(b, terrain);
            var r = new Result();
            var from = new Dictionary<(int, int), float>();
            static float Tail(World w, int me, int t) => SimMath.Angle(w.Get(t).Forward, w.Get(t).Position - w.Get(me).Position);
            var pairs = Result.GainWorth > 0f ? (from x in w.Aircraft from y in w.Aircraft where x.Team == 0 && y.Team == 1 select (Jets: new[] { x, y }, Gains: new PositionGains())).ToArray() : null;
            bool passed = false; float before = float.MaxValue; // gains count from the first pass, as in Style
            while (w.State == MatchState.Running && w.Time < Longest)
            {
                w.Tick(SimConfig.Dt);
                each?.Invoke(w);
                if (pairs != null)
                {
                    if (!passed) { float d = float.MaxValue; foreach (var p in pairs) if (p.Jets[0].Alive && p.Jets[1].Alive) d = Math.Min(d, System.Numerics.Vector3.Distance(p.Jets[0].Position, p.Jets[1].Position)); passed = before < 1500f && d > before; before = d; }
                    if (passed) foreach (var p in pairs) if (p.Jets[0].Alive && p.Jets[1].Alive) p.Gains.Tick(w.Time, p.Jets);
                }
                if (w.Ticks % Look == 0) Position(w, r);
                foreach (var e in w.Events)
                {
                    if (e.Type == SimEventType.MissileLaunched && e.ActorId >= 0) { r.Shots[w.Get(e.ActorId).Team]++; from[(e.ActorId, e.TargetId)] = Tail(w, e.ActorId, e.TargetId); }
                    else if (e.Type == SimEventType.GunHit && e.ActorId >= 0) r.Hits[w.Get(e.ActorId).Team]++;
                    if (e.Type != SimEventType.Kill) continue;
                    int down = w.Get(e.TargetId).Team;
                    if (e.ActorId >= 0)
                    {
                        (e.Text.EndsWith("guns") ? r.Guns : r.Missiles)[w.Get(e.ActorId).Team]++;
                        float tail = e.Text.EndsWith("guns") || !from.TryGetValue((e.ActorId, e.TargetId), out float at) ? Tail(w, e.ActorId, e.TargetId) : at;
                        (tail < 1.047f ? r.Behind : tail > 2.094f ? r.Front : r.Side)[w.Get(e.ActorId).Team]++;
                        if (e.Text.EndsWith("guns") && SimMath.Angle(w.Get(e.ActorId).Forward, w.Get(e.TargetId).Forward) > 2.1f) r.HeadOn[w.Get(e.ActorId).Team]++; // 120 deg, as in Advantage
                    }
                    else if (e.Text.Contains("collided with")) { r.MidAirs[down]++; foreach (var o in w.Aircraft) if (o != w.Get(e.TargetId) && o.Team == down && System.Numerics.Vector3.Distance(o.Position, w.Get(e.TargetId).Position) < 60f && !w.Aircraft.Any(x => x.Team != down && System.Numerics.Vector3.Distance(x.Position, w.Get(e.TargetId).Position) < 40f)) { r.OwnMidAirs[down]++; break; } }
                    else if (w.Get(e.TargetId).DeathCause == World.SamKill) r.Sams[down]++;
                    else r.Crashes[down]++;
                }
                w.Events.Clear();
                if (Result.Clean && r.Sams[0] + r.Sams[1] > 0) break; // counts for nobody from here
                if (First && Lost(w)) break;
                if (hash && w.Ticks % 60 == 0) foreach (var a in w.Aircraft) r.Hash = (r.Hash ^ BitConverter.SingleToUInt32Bits(a.Position.X) ^ ((ulong)BitConverter.SingleToUInt32Bits(a.Position.Y) << 20)) * 1099511628211UL;
            }
            if (pairs != null) foreach (var p in pairs) foreach (var g in p.Gains.Gains) if (g.Kind == Result.GainKind) r.TwoCircle[p.Jets[g.Jet].Team]++;
            r.Winner = w.Winner; r.Time = w.Time; r.Size = b.Size;
            foreach (var a in w.Aircraft) if (a.Alive) r.Left[a.Team]++;
            if (First && r.Left[0] != r.Left[1]) r.Winner = r.Left[0] > r.Left[1] ? 0 : 1;
            return r;
        }

        // For training only: a team fight ends with the first jet lost and goes to the other side. That kill decides 19 of 20 2v2s, and it is the same question in half the time.
        private static readonly bool First = Environment.GetEnvironmentVariable("ARENA_FIRST") == "1";
        private static bool Lost(World w) { foreach (var a in w.Aircraft) if (!a.Alive) return true; return false; }

        /// <summary>Flies them all on every core, longest-running queue first come first served.</summary>
        public static Result[] FlyAll(IReadOnlyList<Bout> bouts, Terrain terrain, int threads = 0, bool hash = false)
        {
            var all = new Result[bouts.Count];
            int next = 0;
            threads = threads > 0 ? threads : Environment.ProcessorCount;
            var ts = Enumerable.Range(0, threads).Select(_ => new Thread(() =>
            {
                for (int i; (i = Interlocked.Increment(ref next) - 1) < bouts.Count;) all[i] = Fly(bouts[i], terrain, hash);
            })).ToList();
            ts.ForEach(t => t.Start());
            ts.ForEach(t => t.Join());
            return all;
        }
    }

    /// <summary>Win share of one entrant over another, from bouts flown in pairs with the seats swapped; the error is of the pairs, 95%.</summary>
    public struct Share
    {
        public double Win, Error;
        public int Fights;
        public static Share Of(IEnumerable<double> pairs, int per = 2)
        {
            var v = pairs.ToArray();
            double m = v.Average(), s = v.Length > 1 ? Math.Sqrt(v.Sum(x => (x - m) * (x - m)) / (v.Length - 1) / v.Length) : 0.5;
            return new Share { Win = 100 * m, Error = 196 * s, Fights = v.Length * per };
        }
        public override string ToString() => $"{Win,5:0.0} ±{Error,-4:0.0}";
    }

    /// <summary>What two entrants fly against each other for one seed. 1v1: both rate, both radius, and rate v radius each way. Teams: the game's own draw of jets.</summary>
    public static class Card
    {
        public static readonly string[] Cells1 = { "rate v rate", "radius v radius", "rate v radius", "radius v rate" };

        /// <summary>The bouts in pairs; of each the first has A on team 0, the second on team 1.</summary>
        public static void Add(List<Bout> to, Entrant a, Entrant b, int seed, int size, string jets = null)
        {
            int from = to.Count;
            Fights(to, a, b, seed, size, jets);
            // ARENA_PERCH=front: A starts with B behind it; behind: the other way about; mix: every other seed the game's own start, else in front.
            string perch = Chased.Seat;
            if (perch == null || size != 1 || perch == "mix" && seed % 2 == 0) return;
            for (int i = from; i < to.Count; i++) { var x = to[i]; int mine = (i - from) % 2; x.Front = 1 + (perch == "behind" ? 1 - mine : mine); to[i] = x; }
        }

        private static void Fights(List<Bout> to, Entrant a, Entrant b, int seed, int size, string jets)
        {
            if (size == 1 || jets != null) // a team with jets named flies that jet in every seat
            {
                if (jets is null or "RR") Pair(0, 0);
                if (jets is null or "XX") Pair(1, 1);
                if (jets is null or "RX") Pair(0, 1); // A flies the rate jet in the first, the radius jet in the second
                if (jets == "R") Seat(0); // A in the rate jet, B in the radius jet, from both sides
                if (jets == "X") Seat(1); // and the other way about
            }
            else
            {
                int all = jets == "RR" ? 0 : jets == "XX" ? 1 : -1; // everyone in one kind of jet, or the match's own mix
                to.Add(new Bout { Seed = seed, Size = size, T0 = a, T1 = b, J0 = all, J1 = all });
                to.Add(new Bout { Seed = seed, Size = size, T0 = b, T1 = a, J0 = all, J1 = all });
            }
            void Seat(int mine)
            {
                to.Add(new Bout { Seed = seed, Size = size, T0 = a, T1 = b, J0 = mine, J1 = 1 - mine });
                to.Add(new Bout { Seed = seed, Size = size, T0 = b, T1 = a, J0 = 1 - mine, J1 = mine });
            }
            void Pair(int j0, int j1)
            {
                to.Add(new Bout { Seed = seed, Size = size, T0 = a, T1 = b, J0 = j0, J1 = j1 });
                to.Add(new Bout { Seed = seed, Size = size, T0 = b, T1 = a, J0 = j0, J1 = j1 });
            }
        }
    }
}
