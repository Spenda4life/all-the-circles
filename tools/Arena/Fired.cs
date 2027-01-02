using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using AllTheCircles.Sim;
using AllTheCircles.Sim.Flight;

namespace AllTheCircles.Arena
{
    /// <summary>"fired A B --jets X --size 2": every missile of each side: how it was fired, what its target did about it, and how many killed.</summary>
    internal static class Fired
    {
        private sealed class M { public int Side; public bool Kill, Over; public float First = -1, Near = 9e9f, Early; public float Lock, D, Tail, Noses, Heat, Speed, T0, T, G, Ticks, Alt; public int Had, Used, Load, Nth; public bool Fights, Armed, Alone; public int Target, Shooter; }
        public static void Run(Entrant a, Entrant b, int size, int seeds, int from, string jets, Terrain terrain)
        {
            var bouts = new List<Bout>(); for (int i = 0; i < seeds; i++) Card.Add(bouts, a, b, from + i, size, jets);
            var all = new List<M>();
            System.Threading.Tasks.Parallel.For(0, bouts.Count, i =>
            {
                var shots = new Dictionary<int, M>();
                Flier.Fly(bouts[i], terrain, false, w =>
                {
                    foreach (var m in w.Missiles)
                    {
                        if (!shots.ContainsKey(m.Id) && m.ShooterId >= 0 && w.Get(m.ShooterId) is { } me && w.Get(m.TargetId) is { } t)
                        {
                            Vector3 to = t.Position - me.Position;
                            shots[m.Id] = new M { Side = me.Team == i % 2 ? 0 : 1, Lock = m.Lock, D = to.Length(), Tail = SimMath.Angle(t.Forward, to) * 57.3f, Noses = SimMath.Angle(t.Forward, me.Forward) * 57.3f, Heat = t.Heat, Speed = t.Speed * 1.944f,
                                T0 = w.Time, Had = t.Flares, Load = me.Missiles, Fights = t.Input.Designated == me.Id + 1, Armed = w.Missiles.Any(x => x.ShooterId == t.Id && x.Id != m.Id), Alone = !w.Aircraft.Any(x => x.Alive && x.Team == t.Team && x != t), Target = t.Id, Shooter = me.Id, Alt = t.Position.Y };
                        }
                    }
                    foreach (var (id, s) in shots)
                    {
                        if (s.Over) continue; var t = w.Get(s.Target); var m = w.Missiles.FirstOrDefault(x => x.Id == id);
                        if (s.First < 0 && t.Flares < s.Had) s.First = w.Time - s.T0; if (m != null) s.Near = Math.Min(s.Near, Vector3.Distance(m.Position, t.Position));
                        if (t.Alive) { s.G += t.LoadFactor; s.Ticks++; s.Used = s.Had - t.Flares; }
                        s.T = w.Time - s.T0; if (m == null || m.Beaten || !t.Alive) s.Over = true;
                    }
                    foreach (var e in w.Events) if (e.Type == SimEventType.Kill && e.ActorId >= 0 && !e.Text.EndsWith("guns") && shots.Values.Where(x => x.Target == e.TargetId && x.Shooter == e.ActorId).OrderByDescending(x => x.T0 + x.T).FirstOrDefault() is { } k) k.Kill = true;
                });
                lock (all) all.AddRange(shots.Values);
            });
            if (Environment.GetEnvironmentVariable("ARENA_CSV") is { } csv) System.IO.File.WriteAllLines(csv, all.Select(x => FormattableString.Invariant($"{x.Side},{(x.Kill ? 1 : 0)},{x.Lock},{x.D},{x.Tail},{x.Noses},{x.Heat},{x.Speed},{x.T0},{x.T},{x.G / Math.Max(x.Ticks, 1f)},{x.Had},{x.Used},{x.Load},{(x.Fights ? 1 : 0)},{(x.Armed ? 1 : 0)},{(x.Alone ? 1 : 0)},{x.First},{x.Near}")).Prepend("side,kill,lock,d,tail,noses,heat,speed,t0,t,g,had,used,load,fights,armed,alone,first,near"));
            string[] who = { "ours", "theirs" };
            for (int s = 0; s < 2; s++)
            {
                var v = all.Where(x => x.Side == s).ToList();
                Console.WriteLine($"{who[s]}: {v.Count} missiles in {bouts.Count} fights, {100.0 * v.Count(x => x.Kill) / v.Count:0}% kill");
                foreach (bool k in new[] { true, false })
                {
                    var q = v.Where(x => x.Kill == k).ToList(); if (q.Count == 0) continue; float Med(Func<M, float> f) => q.Select(f).OrderBy(x => x).ElementAt(q.Count / 2);
                    Console.WriteLine($"   {(k ? "kills " : "others")} {q.Count,5}: lock {Med(x => x.Lock):0}  range {Med(x => x.D):0} m  off their tail {Med(x => x.Tail):0}  between noses {Med(x => x.Noses):0}  flight {Med(x => x.T):0.0} s  flares had {Med(x => x.Had):0} used {Med(x => x.Used):0}  target {Med(x => x.Speed):0} kt, {Med(x => x.G / Math.Max(x.Ticks, 1f)):0.0} g, heat {Med(x => x.Heat):0.0}, was fighting the shooter {100 * q.Average(x => x.Fights ? 1 : 0):0}%, had its own missile out {100 * q.Average(x => x.Armed ? 1 : 0):0}%");
                }
                void By(string name, Func<M, float> f, params float[] cut)
                {
                    Console.Write($"   {name}: "); float lo = float.MinValue;
                    foreach (float hi in cut.Append(float.MaxValue)) { var q = v.Where(x => f(x) >= lo && f(x) < hi).ToList(); Console.Write($"{(hi == float.MaxValue ? "more" : "<" + hi)}: {q.Count} shots {(q.Count == 0 ? 0 : 100.0 * q.Count(x => x.Kill) / q.Count):0}%   "); lo = hi; }
                    Console.WriteLine();
                }
                By("lock", x => x.Lock, 50, 75, 100, 130); By("range", x => x.D, 500, 900, 1400, 2200); By("off their tail", x => x.Tail, 30, 60, 90, 120, 150); By("between noses", x => x.Noses, 30, 60, 90, 120);
                By("flares it had", x => x.Had, 15, 40, 70, 100); By("flares used", x => x.Used, 1, 8, 20, 40); By("missiles left on the shooter", x => x.Load, 1, 2, 3, 4);
                By("target's g", x => x.G / Math.Max(x.Ticks, 1f), 3, 5, 7, 9); By("heat", x => x.Heat, 1.3f, 1.8f, 2.4f);
            }
        }
    }
}
