using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using AllTheCircles.Sim;
using AllTheCircles.Sim.Flight;

namespace AllTheCircles.Arena
{
    /// <summary>
    /// "behind A B --jets X": what A does with a tail it has won, in whole 1v1s. While it is offensive (<see cref="Advantage.Of"/>), a line for each distance:
    /// seconds a fight, nose off them, closing, speeds, heat, missiles left and lock; what comes of each spell behind them; and how the fights end.
    /// </summary>
    static class Behind
    {
        private static readonly float[] Far = { 600f, 900f, 1200f, 1800f, 3000f };
        private static readonly string[] Cols = { "s/fight", "off", "closing", "speedA", "speedB", "gA", "gB", "heatA", "burnA", "heatB", "missiles", "none left", "lock", "tone", "higher", "energy" };

        public static void Run(Entrant a, Entrant b, string jets, int seeds, int from, Terrain terrain)
        {
            var bouts = new List<Bout>();
            for (int i = 0; i < seeds; i++) Card.Add(bouts, a, b, from + i, 1, jets);
            var sum = new double[Far.Length, Cols.Length]; var ends = new SortedDictionary<string, int>[] { new(), new() };
            var hurt = new List<double[]>[] { new(), new() }; // each spell of gun hits on A, and on B: where the two were as it began and 3 s before
            var spell = new List<(float Lasts, float Near)>(); double won = 0, fights = bouts.Count, fired = 0; object sync = new object();
            System.Threading.Tasks.Parallel.For(0, bouts.Count, i =>
            {
                var w = Flier.Build(bouts[i], terrain); int mine = i % 2; Aircraft p = w.Aircraft[mine], q = w.Aircraft[1 - mine];
                var s = new double[Far.Length, Cols.Length]; var mySpells = new List<(float, float)>(); float on = 0f, near = 9e9f; int shots = 0;
                string end = null; int by = -1; var past = new Queue<double[]>(); var hp = new[] { p.Health, q.Health }; var hitAt = new[] { -9f, -9f }; var myHurt = new[] { new List<double[]>(), new List<double[]>() };
                while (w.State == MatchState.Running && w.Time < Flier.Longest)
                {
                    w.Tick(SimConfig.Dt);
                    foreach (var e in w.Events)
                    {
                        if (e.Type == SimEventType.MissileLaunched && e.ActorId == p.Id && Advantage.Of(p, q) > 0) shots++;
                        if (e.Type != SimEventType.Kill || end != null) continue;
                        by = e.TargetId == p.Id ? 1 : 0; float along = SimMath.Angle(p.Forward, q.Forward) * SimMath.Rad2Deg;
                        end = e.ActorId >= 0 ? (e.Text.EndsWith("guns") ? "gun " : "missile ") + (along < 60f ? "behind" : along > 120f ? "head on" : "side") : w.Get(e.TargetId).DeathCause == World.SamKill ? "SAM" : "ground or collision";
                    }
                    w.Events.Clear();
                    if (!p.Alive || !q.Alive) break;
                    Vector3 to = q.Position - p.Position; float d = to.Length();
                    past.Enqueue(new double[] { d, SimMath.Angle(p.Forward, to) * SimMath.Rad2Deg, SimMath.Angle(q.Forward, -to) * SimMath.Rad2Deg, p.Speed / p.BestTurnSpeed, q.Speed / q.BestTurnSpeed, p.LoadFactor, q.LoadFactor, Vector3.Dot(p.Velocity - q.Velocity, to / d) });
                    if (past.Count > 3f / SimConfig.Dt) past.Dequeue();
                    for (int z = 0; z < 2; z++)
                    {
                        float h = (z == 0 ? p : q).Health; if (h >= hp[z]) { hp[z] = h; continue; }
                        if (w.Time - hitAt[z] > 2f) myHurt[z].Add(past.Last().Concat(past.Peek()).Append(0).ToArray());
                        myHurt[z][^1][^1] += hp[z] - h; hitAt[z] = w.Time; hp[z] = h;
                    }
                    if (Advantage.Of(p, q) <= 0) { if (on > 1f) mySpells.Add((on, near)); on = 0f; near = 9e9f; continue; }
                    on += SimConfig.Dt; near = Math.Min(near, d);
                    int k = Array.FindIndex(Far, x => d < x); if (k < 0) continue;
                    float lck = p.LockTargetId == q.Id ? p.Lock : 0f;
                    double E(Aircraft x) => x.Position.Y + x.Speed * x.Speed / (2f * SimMath.G);
                    double[] v = { 1, SimMath.Angle(p.Forward, to) * SimMath.Rad2Deg, Vector3.Dot(p.Velocity - q.Velocity, to / d), p.Speed / p.BestTurnSpeed, q.Speed / q.BestTurnSpeed, p.LoadFactor, q.LoadFactor,
                        p.Heat, p.Engine == EngineState.Burner ? 1 : 0, q.Heat, p.Missiles, p.Missiles == 0 ? 1 : 0, lck, lck >= WeaponDefs.Lock.Tone ? 1 : 0, p.Position.Y - q.Position.Y, E(p) - E(q) };
                    for (int c = 0; c < v.Length; c++) s[k, c] += v[c] * SimConfig.Dt;
                }
                if (on > 1f) mySpells.Add((on, near));
                lock (sync)
                {
                    won += w.Winner < 0 ? 0.5 : w.Winner == mine ? 1 : 0; fired += shots; for (int k = 0; k < 2; k++) hurt[k].AddRange(myHurt[k]); spell.AddRange(mySpells);
                    if (by >= 0) ends[by][end] = ends[by].GetValueOrDefault(end) + 1;
                    for (int k = 0; k < Far.Length; k++) for (int c = 0; c < Cols.Length; c++) sum[k, c] += s[k, c];
                }
            });
            Console.WriteLine($"{a.Name} v {b.Name}, {jets}, {fights} fights: wins {100 * won / fights:0.0} ±{98 / Math.Sqrt(fights):0.0}");
            for (int k = 0; k < 2; k++) Console.WriteLine($"   {"AB"[k]} wins by: " + string.Join(", ", ends[k].Select(x => $"{x.Key} {x.Value}")));
            Console.WriteLine("   behind, m " + string.Join(" ", Cols.Select(c => $"{c,9}")));
            for (int k = 0; k < Far.Length; k++)
                Console.WriteLine($"   to {Far[k],6} " + string.Join(" ", Enumerable.Range(0, Cols.Length).Select(c => $"{(c == 0 ? sum[k, 0] / fights : sum[k, c] / Math.Max(sum[k, 0], 1e-6)),9:0.00}")));
            string[] what = { "range", "A off B", "B off A", "speedA", "speedB", "gA", "gB", "closing" };
            for (int k = 0; k < 2; k++)
            {
                Console.WriteLine($"   hits on {"AB"[k]}: {hurt[k].Count / fights:0.0} spells a fight, {hurt[k].Select(x => x[^1]).DefaultIfEmpty().Average():0} of health each; middle one as it begins | 3 s before: " + (hurt[k].Count == 0 ? "" : string.Join("  ", Enumerable.Range(0, 8).Select(c => $"{what[c]} {Mid(hurt[k], c):0.0} | {Mid(hurt[k], c + 8):0.0}"))));
                foreach (var g in hurt[k].GroupBy(x => x[9] < 60 && x[10] > 120 ? "A was behind B" : x[10] < 60 && x[9] > 120 ? "B was behind A" : x[9] < 60 && x[10] < 60 ? "nose to nose" : x[9] < 60 ? "only A's nose on" : x[10] < 60 ? "only B's nose on" : "neither nose on").OrderByDescending(g => g.Sum(x => x[^1])))
                    Console.WriteLine($"      3 s before, {g.Key}: {100 * g.Sum(x => x[^1]) / hurt[k].Sum(x => x[^1]):0}% of the damage in {g.Count()} spells");
            }
            static double Mid(List<double[]> l, int c) => l.Select(x => x[c]).OrderBy(v => v).ElementAt(l.Count / 2);
            Console.WriteLine($"   spells behind over 1 s: {spell.Count / fights:0.0} a fight, {spell.Select(x => x.Lasts).DefaultIfEmpty().Average():0.0} s, nearest under 600 m in {100.0 * spell.Count(x => x.Near < 600f) / Math.Max(spell.Count, 1):0}%; missiles fired from there {fired / fights:0.0} a fight");
        }
    }
}
