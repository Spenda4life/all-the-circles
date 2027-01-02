using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using AllTheCircles.Sim;
using AllTheCircles.Sim.Flight;

namespace AllTheCircles.Arena
{
    /// <summary>"died A B --jets X --size 2": A's jets shot down by a gun from behind: what both were doing in the 8 s before, by the median.</summary>
    internal static class Died
    {
        public static void Run(Entrant a, Entrant b, int size, int seeds, int from, string jets, Terrain terrain)
        {
            var bouts = new List<Bout>(); for (int i = 0; i < seeds; i++) Card.Add(bouts, a, b, from + i, size, jets);
            var rows = new List<float[][]>(); int all = 0, second = 0; var tot = new double[2, 8]; int[] firsts = new int[2], wonAfter = new int[2];
            System.Threading.Tasks.Parallel.For(0, bouts.Count, i =>
            {
                var log = new Dictionary<(int, int), List<float[]>>(); int mine = i % 2;
                int first = -1; var on = new Dictionary<int, Queue<(int Mine, int Foes, int Near)>>();
                var res = Flier.Fly(bouts[i], terrain, false, w =>
                {
                    if (w.Ticks % 30 == 0) foreach (var x in w.Aircraft)
                    {
                        if (!x.Alive) continue; if (!on.TryGetValue(x.Id, out var q)) on[x.Id] = q = new();
                        q.Enqueue((x.Input.Designated - 1, w.Aircraft.Count(e => e.Alive && e.Team != x.Team && e.Input.Designated == x.Id + 1), w.Aircraft.Count(e => e.Alive && e.Team != x.Team && Vector3.Distance(e.Position, x.Position) < 3000f))); if (q.Count > 10) q.Dequeue();
                    }
                    foreach (var k in w.Events) if (k.Type == SimEventType.Kill)
                    {
                        int side = w.Get(k.TargetId).Team == mine ? 0 : 1; if (first < 0) first = side;
                        if (k.ActorId < 0 || w.Aircraft.Count(e => e.Alive && e.Team != w.Get(k.TargetId).Team) < 2 || !on.TryGetValue(k.TargetId, out var q) || q.Count == 0) continue;
                        var z = q.Peek(); lock (rows) { tot[side, 0]++; if (z.Mine != k.ActorId) tot[side, 1]++; if (z.Foes >= 2) tot[side, 2]++; if (z.Near >= 2) tot[side, 3]++; if (k.Text.EndsWith("guns")) tot[side, 4]++; }
                    }
                    if (w.Ticks % 30 == 0) foreach (var x in w.Aircraft) foreach (var e in w.Aircraft)
                    {
                        if (!x.Alive || !e.Alive || x.Team != mine || e.Team == mine) continue;
                        if (!log.TryGetValue((x.Id, e.Id), out var l)) log[(x.Id, e.Id)] = l = new();
                        Vector3 to = x.Position - e.Position; float d = Math.Max(to.Length(), 1f);
                        l.Add(new[] { d, x.Speed * 1.944f, e.Speed * 1.944f, Vector3.Dot(e.Velocity - x.Velocity, to / d), x.LoadFactor, e.LoadFactor,
                            SimMath.Angle(x.Forward, to) * SimMath.Rad2Deg, SimMath.Angle(e.Forward, to) * SimMath.Rad2Deg, x.Input.Designated == e.Id + 1 ? 100f : 0f, x.KnownContacts.Contains(e.Id) ? 100f : 0f, x.Position.Y, x.Input.Throttle * 100f });
                    }
                    foreach (var k in w.Events)
                    {
                        if (k.Type != SimEventType.Kill || k.ActorId < 0 || !k.Text.EndsWith("guns") || w.Get(k.TargetId).Team != mine) continue;
                        lock (rows) all++;
                        if (!log.TryGetValue((k.TargetId, k.ActorId), out var l) || l.Count < 17) continue;
                        var s = l.Skip(l.Count - 17).ToArray(); if (s[^1][6] > 60f) continue;
                        lock (rows) { rows.Add(s); if (s[^5][8] < 50f) second++; }
                    }
                });
                if (first >= 0 && res.Counts) lock (rows) { firsts[first]++; if (res.Winner == mine) wonAfter[first]++; }
            });
            Console.WriteLine($"first loss ours {firsts[0]}, won {wonAfter[0]} of them; theirs {firsts[1]}, won {wonAfter[1]} of them (fights that count)");
            for (int k = 0; k < 2; k++) Console.WriteLine($"{(k == 0 ? "our" : "their")} losses while the others were two: {tot[k, 0]}, by gun {100 * tot[k, 4] / tot[k, 0]:0}%; 5 s before: to one it was not fighting {100 * tot[k, 1] / tot[k, 0]:0}%, both on it {100 * tot[k, 2] / tot[k, 0]:0}%, both within 3 km {100 * tot[k, 3] / tot[k, 0]:0}%");
            Console.WriteLine($"{all} gun losses, {rows.Count} from behind, {second} of those to one it was not fighting 2 s before. Medians (fights and knows: % of them):");
            Console.WriteLine("s before  range  own kt  their kt  closing m/s  own g  their g  their angle off our tail  their nose off  fights it  knows of it  height  throttle");
            for (int t = 0; t < 17; t += 2)
            {
                float M(int c) => c is 8 or 9 ? rows.Average(r => r[t][c]) : rows.Select(r => r[t][c]).OrderBy(v => v).ElementAt(rows.Count / 2);
                Console.WriteLine($"{(16 - t) / 2f,8:0}  " + string.Join("  ", Enumerable.Range(0, 12).Select(c => $"{M(c),7:0.#}")));
            }
        }
    }
}
