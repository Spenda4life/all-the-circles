using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using System.Threading.Tasks;
using AllTheCircles.Sim;
using AllTheCircles.Sim.Flight;

namespace AllTheCircles.Arena
{
    /// <summary>
    /// Offensive basic fighter maneuvers from the sets air forces train them on: the attacker starts behind the other jet at 2,000,
    /// 3,000 or 4,500 ft (AETCTTP 11-1 sets are 3,000 and 6,000 ft, 30 to 40 deg off its tail, both near their best turning speed, nose on; these
    /// jets turn in half the room of a real one, and from 6,000 ft here the other jet is round and nose to nose in time), and the fight
    /// is on. Does it stay behind, and does it finish? No head-on pass comes first, so nothing here can be won by one that is not
    /// earned. "perch A B": A attacks, B defends, then the seats of the two teams the other way about with A still the attacker.
    /// </summary>
    static class Perch
    {
        public static readonly float[] Ranges = { 610f, 914f, 1372f };
        public static readonly float Lasts = float.TryParse(Environment.GetEnvironmentVariable("ARENA_PERCH_LASTS"), out float l) ? l : 90f; // s: 720 deg of turn and some

        public static World Set(int seed, int kind, int attacker, int j0, int j1, Terrain terrain)
        {
            var spot = StartSpots.Of(seed);
            var w = new World(seed, terrain.At(spot));
            var r = new SimRandom(seed * 31 + 7);
            float d = Ranges[kind] * r.Range(0.95f, 1.05f), off = r.Range(30f, 45f) * SimMath.Deg2Rad * (r.Chance(0.5f) ? 1f : -1f);
            Vector3 way = SimMath.Yaw(Vector3.UnitZ, r.Range(0f, 2f * MathF.PI)), at = new Vector3(r.Range(-3000f, 3000f), 0f, r.Range(-3000f, 3000f));
            Vector3 from = at + SimMath.Yaw(-way, off) * d;
            float alt = Math.Max(w.Surface(at), w.Surface(from)) + r.Range(3500f, 5000f);
            at.Y = alt; from.Y = alt + r.Range(-150f, 150f);
            float fast = r.Range(0.95f, 1.15f), fastA = fast + r.Range(-0.05f, 0.1f);
            for (int t = 0; t < 2; t++)
            {
                bool hunts = t == attacker;
                var a = w.Spawn((AircraftType)(t == 0 ? j0 : j1), t, hunts ? from : at, hunts ? SimMath.SafeNormalize(at - from, way) : way, 200f, null);
                a.Body.Reset(a.Position, a.Forward, a.BestTurnSpeed * (hunts ? fastA : fast));
                a.UpdateStores();
                if (GunsOnly) a.Missiles = 0;
            }
            if (SameSpeed) { var h = w.Aircraft[attacker]; h.Body.Reset(h.Position, h.Forward, w.Aircraft[1 - attacker].Speed); }
            Sensors.Update(w);
            return w;
        }

        /// <summary>ARENA_PERCH_GUNS=1: no missiles on either jet, the drill for the gun.</summary>
        public static readonly bool GunsOnly = Environment.GetEnvironmentVariable("ARENA_PERCH_GUNS") == "1";

        /// <summary>ARENA_PERCH_SPEED=1: the attacker starts as fast as the other jet in m/s, not each near its own best turning speed.</summary>
        public static readonly bool SameSpeed = Environment.GetEnvironmentVariable("ARENA_PERCH_SPEED") == "1";

        public sealed class Got { public int End; public float Time, Near, Off, Def, Zone; public bool Turned, Past; public int From = -1; public bool Missile; public float Range; }

        /// <summary>One set flown out. End: 1 the attacker wins, -1 the defender, 0 nobody in time.</summary>
        public static Got Fly(Bout b, Terrain terrain, Action<World> each = null)
        {
            var w = Flier.Build(b, terrain); var g = new Got();
            Aircraft a = w.Aircraft[b.Attacker], f = w.Aircraft[1 - b.Attacker];
            bool ahead = true; float lost = 0f; Vector3 fwd = a.Forward;
            while (w.State == MatchState.Running && w.Time < Lasts)
            {
                w.Tick(SimConfig.Dt); each?.Invoke(w);
                foreach (var e in w.Events)
                    if (e.Type == SimEventType.Kill && e.ActorId == a.Id)
                    {
                        g.Missile = !e.Text.EndsWith("guns"); g.Range = Vector3.Distance(a.Position, f.Position);
                        float along = SimMath.Angle(a.Forward, f.Forward) * SimMath.Rad2Deg; g.From = along < 60f ? 0 : along > 120f ? 1 : 2;
                    }
                w.Events.Clear();
                if (!a.Alive || !f.Alive) break;
                Vector3 to = f.Position - a.Position; float d = to.Length();
                if (d < Advantage.Near)
                {
                    int s = Advantage.Of(a, f); g.Near += SimConfig.Dt;
                    if (s > 0) g.Off += SimConfig.Dt; else if (s < 0) { g.Def += SimConfig.Dt; lost += SimConfig.Dt; }
                    // The control zone (AETCTTP 11-1: 2,500 to 4,500 ft, 45 deg round the tail), here from 1,000 ft for this gun's 2,000 ft reach.
                    if (d > 300f && d < 1370f && SimMath.Angle(f.Forward, to) < 45f * SimMath.Deg2Rad && SimMath.Angle(a.Forward, to) < 60f * SimMath.Deg2Rad) g.Zone += SimConfig.Dt;
                }
                bool now = Vector3.Dot(f.Forward, to) > 0f; // behind its wing line
                if (ahead && !now && d < 1000f) g.Past = true;
                ahead = now;
            }
            g.Time = w.Time; g.Turned = lost > 2f;
            g.End = a.Alive && !f.Alive ? 1 : !a.Alive && f.Alive ? -1 : 0;
            return g;
        }

        /// <summary>What a set is worth when evolving: the kill 1, killed 0, and with neither, half of it by who was behind whom.</summary>
        public static float Worth(Got g) => g.End > 0 ? 1f : g.End < 0 ? 0f : 0.4f + 0.2f * (g.Near > 0f ? (g.Off - g.Def) / g.Near : 0f);

        public static void Run(Entrant a, Entrant b, string jets, int seeds, int from, Terrain terrain, int threads)
        {
            foreach (var j in jets != null ? new[] { jets } : new[] { "RR", "XX", "RX", "XR" })
                for (int kind = 0; kind < 3; kind++)
                {
                    var g = new Got[2 * seeds];
                    Parallel.For(0, g.Length, new ParallelOptions { MaxDegreeOfParallelism = threads > 0 ? threads : Environment.ProcessorCount }, i => g[i] = Fly(Of(a, b, from + i / 2, kind, i % 2, j), terrain));
                    Console.WriteLine($"{a.Name} on {b.Name} {j} {Ranges[kind] * 3.28084f:0} ft: {Line(g)}");
                }
        }

        /// <summary>One set in numbers, a line every so often: distance, closing, each jet's speed (x best turning speed), g, height, how far off each nose is, the angle off the tail, and the move flown.</summary>
        public static void Trace(Entrant a, Entrant b, string jets, int seed, int kind, float every, Terrain terrain)
        {
            float next = 0f; Console.WriteLine("t,d,closing,spA,gA,yA,offA,spB,gB,yB,offB,aspect,ax,az,bx,bz,hp,move");
            var g = Fly(Of(a, b, seed, kind, 0, jets), terrain, w =>
            {
                if (w.Time < next) return; next += every;
                Aircraft p = w.Aircraft[0], q = w.Aircraft[1]; Vector3 to = q.Position - p.Position; float d = to.Length();
                Console.WriteLine(FormattableString.Invariant($"{w.Time:0.0},{d:0},{Vector3.Dot(p.Velocity - q.Velocity, to / d):0},{p.Speed / p.BestTurnSpeed:0.00},{p.LoadFactor:0.0},{p.Altitude:0},{SimMath.Angle(p.Forward, to) * 57.3f:0},{q.Speed / q.BestTurnSpeed:0.00},{q.LoadFactor:0.0},{q.Altitude:0},{SimMath.Angle(q.Forward, -to) * 57.3f:0},{SimMath.Angle(q.Forward, to) * 57.3f:0},{p.Position.X:0},{p.Position.Z:0},{q.Position.X:0},{q.Position.Z:0},{q.Health:0},{(p.Pilot is AllTheCircles.Gens.P12.BotBrain m && w.Time - m.FlownAt < 0.05f ? m.Flown.ToString() : "-")}"));
            });
            Console.WriteLine($"end {g.End} at {g.Time:0.0} s");
        }

        public static Bout Of(Entrant a, Entrant b, int seed, int kind, int seat, string jets)
        {
            int mine = jets[0] == 'R' ? 0 : 1, theirs = jets[1] == 'R' ? 0 : 1;
            return new Bout { Seed = seed, Size = 1, T0 = seat == 0 ? a : b, T1 = seat == 0 ? b : a, J0 = seat == 0 ? mine : theirs, J1 = seat == 0 ? theirs : mine, Perch = kind + 1, Attacker = seat };
        }

        public static string Line(Got[] g)
        {
            double P(Func<Got, bool> f) => 100.0 * g.Count(f) / g.Length;
            double near = g.Sum(x => (double)x.Near); var k = g.Where(x => x.End > 0).Select(x => x.Time).OrderBy(x => x).ToList();
            return $"kills {P(x => x.End > 0),3:0}% (behind {P(x => x.End > 0 && !x.Missile && x.From == 0):0} side {P(x => x.End > 0 && !x.Missile && x.From == 2):0} head on {P(x => x.End > 0 && !x.Missile && x.From == 1):0} missile {P(x => x.End > 0 && x.Missile):0}), killed {P(x => x.End < 0),3:0}%, "
                + $"offensive {100 * g.Sum(x => (double)x.Off) / near:0}% defensive {100 * g.Sum(x => (double)x.Def) / near:0}% zone {100 * g.Sum(x => (double)x.Zone) / near:0}%, flew past {P(x => x.Past):0}%, lost it {P(x => x.Turned):0}%, kill after {(k.Count > 0 ? k[k.Count / 2] : 0):0} s; worth {100 * g.Average(Worth):0.0}";
        }
    }
}
