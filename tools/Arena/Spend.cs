using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using AllTheCircles.Sim;
using AllTheCircles.Sim.Flight;

namespace AllTheCircles.Arena
{
    /// <summary>"spend A B": two radius jets (A) v two rate jets (B): what each side's missiles cost the other in flares, and what is left unused.</summary>
    internal static class Spend
    {
        private sealed class S { public int Id, Shooter, Target, Flares, TLeft; public float D, TShare, Tail, Lock, T, TG, Heat, Noses, Boresight; public string End; public bool Two; }
        public static void Run(Entrant a, Entrant b, int seeds, int from, Terrain terrain, int size = 2)
        {
            var bouts = new List<Bout>(); for (int i = 0; i < seeds; i++) Card.Add(bouts, a, b, from + i, size, "X");
            var shots = new[] { new List<S>(), new List<S>() }; var leftM = new[] { new List<int>(), new List<int>() }; var leftF = new[] { new List<int>(), new List<int>() }; var aliveF = new[] { new List<int>(), new List<int>() };
            System.Threading.Tasks.Parallel.For(0, bouts.Count, i =>
            {
                var w = Flier.Build(bouts[i], terrain); int Side(Aircraft x) => x.Type == AircraftType.RadiusJet ? 0 : 1;
                var mine = new Dictionary<int, S>(); var dead = new HashSet<int>();
                while (w.State == MatchState.Running && w.Time < Flier.Longest)
                {
                    w.Tick(SimConfig.Dt);
                    foreach (var m in w.Missiles)
                        if (!mine.ContainsKey(m.Id) && w.Get(m.ShooterId) is { } me && w.Get(m.TargetId) is { } t)
                        {
                            Vector3 to = t.Position - me.Position;
                            mine[m.Id] = new S { Id = m.Id, Shooter = me.Id, Target = t.Id, Flares = t.Flares, D = to.Length(), TShare = t.Speed / t.BestTurnSpeed, Tail = SimMath.Angle(t.Forward, to) * 57.3f, Lock = m.Lock, T = w.Time, TG = t.Acceleration.Length() / 9.81f, Heat = t.Heat, Noses = SimMath.Angle(me.Forward, t.Forward) * 57.3f, Boresight = SimMath.Angle(me.Forward, to) * 57.3f, Two = w.Missiles.Any(q => q != m && q.Alive && q.Homing(t.Id)) };
                        }
                    foreach (var s in mine.Values) if (s.End == null)
                    {
                        var m = w.Missiles.FirstOrDefault(q => q.Id == s.Id); var t = w.Get(s.Target); s.TLeft = t.Flares;
                        if (m == null || !m.Alive) s.End = t.Alive ? "miss" : "dead"; else if (m.Beaten) s.End = m.Track == TrackKind.Flare ? "flared" : "turned";
                    }
                    foreach (var e in w.Events) if (e.Type == SimEventType.Kill && e.ActorId >= 0 && !e.Text.EndsWith("guns") && w.Get(e.TargetId) is { } v)
                        foreach (var s in mine.Values) if (s.Target == v.Id && s.End == "dead") s.End = "KILL";
                    foreach (var x in w.Aircraft) if (!x.Alive && dead.Add(x.Id)) lock (leftM) { leftM[Side(x)].Add(x.Missiles); leftF[Side(x)].Add(x.Flares); }
                    w.Events.Clear();
                }
                lock (leftM) { foreach (var x in w.Aircraft) if (x.Alive) aliveF[Side(x)].Add(x.Flares); foreach (var s in mine.Values) shots[Side(w.Get(s.Shooter))].Add(s); }
            });
            for (int k = 0; k < 2; k++)
            {
                string n = k == 0 ? "radius" : "rate"; var z = shots[k]; if (z.Count == 0) continue;
                double M(List<int> q) => q.Count > 0 ? q.Average() : double.NaN;
                Console.WriteLine($"{n}: {z.Count} shots, {z.Count(s => s.End == "KILL")} kills; flares spent a shot {z.Average(s => s.Flares - s.TLeft):0}; dead {n} jets had {M(leftM[k]):0.0} missiles and {M(leftF[k]):0} flares left; living ones {M(aliveF[k]):0} flares");
                foreach (var g in z.GroupBy(s => s.End ?? "flying")) Console.Write($"  {g.Key} {g.Count()} (flares {g.Average(s => s.Flares - s.TLeft):0})"); Console.WriteLine();
                void By(string what, Func<S, double> f, params double[] cut) { Console.Write($"  {what}:"); double lo = double.MinValue; foreach (var hi in cut.Append(double.MaxValue)) { var q = z.Where(s => f(s) >= lo && f(s) < hi).ToList(); if (q.Count > 0) Console.Write($"  <{(hi > 1e9 ? "inf" : hi.ToString())} {100.0 * q.Count(s => s.End == "KILL") / q.Count:0}% of {q.Count}"); lo = hi; } Console.WriteLine(); }
                By("target's flares", s => s.Flares, 20, 40, 60, 80, 100); By("range", s => s.D, 400, 700, 1000, 1400, 2000, 3000); By("off its tail", s => s.Tail, 30, 60, 90, 120, 150); By("target's speed", s => s.TShare, 0.6, 0.9, 1.2, 1.5, 2); By("lock", s => s.Lock, 50, 80, 110, 150); By("target's g", s => s.TG, 2, 4, 6, 8, 10); By("target's heat", s => s.Heat, 1.3, 1.7, 2.2, 2.7); By("angle of the noses", s => s.Noses, 30, 60, 90, 120); By("off our nose", s => s.Boresight, 10, 20, 30); By("another in the air", s => s.Two ? 1 : 0, 1);
            }
        }
    }
}
