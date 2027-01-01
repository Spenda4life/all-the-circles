using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using AllTheCircles.Sim;
using AllTheCircles.Sim.Flight;

namespace AllTheCircles.Arena
{
    /// <summary>
    /// "merge A B --jets R": what happens in and after each pass of a 1v1: which circle the two fly, who gets the position out of it, how the fight ends.
    /// A pass: closing turns to opening inside 1,500 m. One circle: over the next 5 s the two turn opposite ways round (nose to nose on one circle); two circles: the
    /// same way round. Gain: the first to have its nose 60 deg nearer the other than the other's is to it, within 3 km, for 0.75 s, before the next pass or for 20 s.
    /// </summary>
    static class Merge
    {
        private static readonly string[] Ways = { "missile nose to nose", "missile other", "gun nose to nose", "gun side", "gun behind", "SAM", "ground", "collision", "time" };

        public static void Run(Entrant a, Entrant b, string jets, int seeds, int from, Terrain terrain)
        {
            var bouts = new List<Bout>();
            for (int i = 0; i < seeds; i++) Card.Add(bouts, a, b, from + i, 1, jets);
            var ends = new int[2, Ways.Length]; double won = 0, dead = 0; var passes = 0; var never = 0; var lasts = new List<float>();
            var n = new int[2, 2]; var gain = new int[2, 2, 3]; var share = new double[2]; var after = new double[2]; var off = new double[2]; var room = new double[2]; var climb = new double[2]; int late = 0;
            object sync = new object(); var gained = new int[3, 2]; var kept = new int[3, 2]; // as in Style.cs, A then B
            System.Threading.Tasks.Parallel.For(0, bouts.Count, i =>
            {
                var w = Flier.Build(bouts[i], terrain); int mine = i % 2;
                Aircraft p = w.Aircraft[mine], q = w.Aircraft[1 - mine]; var jet = new[] { p, q }; var g = new PositionGains();
                var shot = new Dictionary<int, bool>(); // the last missile of each: nose to nose?
                float last = float.MaxValue, first = -1f, pass = -100f; int count = 0, end = 8, by = -1;
                var turn = new Vector3[2]; var v0 = new Vector3[2]; var up = new float[2]; float[] ahead = new float[2], e0 = new float[2], s0 = new float[2]; int circle = -1, got = 2; bool open = false; float[] o2 = new float[2]; float r2 = 0f;
                void Close() // the time after a pass is over
                {
                    if (!open) return; open = false;
                    if (circle < 0) return;
                    lock (sync) { int f = count == 1 ? 0 : 1; n[f, circle]++; gain[f, circle, got]++; if (f == 0) for (int k = 0; k < 2; k++) climb[k] += up[k]; if (f == 0) late++; }
                }
                while (w.State == MatchState.Running && w.Time < Flier.Longest)
                {
                    w.Tick(SimConfig.Dt);
                    float along = SimMath.Angle(p.Forward, q.Forward) * SimMath.Rad2Deg;
                    foreach (var e in w.Events)
                    {
                        if (e.Type == SimEventType.MissileLaunched && e.ActorId >= 0) shot[e.ActorId] = SimMath.Angle(w.Get(e.TargetId).Forward, w.Get(e.ActorId).Position - w.Get(e.TargetId).Position) < 1.05f;
                        if (e.Type != SimEventType.Kill || end != 8) continue;
                        by = e.TargetId == p.Id ? 1 : 0;
                        var cause = w.Get(e.TargetId).DeathCause;
                        end = e.ActorId >= 0 ? (e.Text.EndsWith("guns") ? along > 120f ? 2 : along < 60f ? 4 : 3 : shot.GetValueOrDefault(e.ActorId) ? 0 : 1) : e.Text.Contains("collided") ? 7 : cause == World.SamKill ? 5 : 6;
                    }
                    w.Events.Clear();
                    if (!p.Alive || !q.Alive) { g.Dead(w.Time, p.Alive ? 0 : q.Alive ? 1 : -1); break; }
                    if (first >= 0f) g.Tick(w.Time, jet);
                    Vector3 to = q.Position - p.Position; float d = to.Length();
                    if (d < 1000f && last >= 1000f && w.Time - pass > 3f)
                    {
                        o2[0] = SimMath.Angle(p.Velocity, to) * SimMath.Rad2Deg; o2[1] = SimMath.Angle(q.Velocity, -to) * SimMath.Rad2Deg;
                        Vector3 rel = Vector3.Normalize(p.Velocity - q.Velocity); r2 = (to - rel * Vector3.Dot(to, rel)).Length();
                    }
                    if (d < 1500f && d > last && Vector3.Dot(p.Velocity - q.Velocity, to) < 0f && w.Time - pass > 4f && along > 90f)
                    {
                        Close();
                        pass = w.Time; count++; open = true; circle = -1; got = 2; ahead[0] = ahead[1] = 0f;
                        if (first < 0f) { first = w.Time; lock (sync) { passes++; for (int k = 0; k < 2; k++) { share[k] += jet[k].Speed / jet[k].BestTurnSpeed; off[k] += o2[k]; } room[0] += r2; } }
                        for (int k = 0; k < 2; k++) { turn[k] = Vector3.Zero; v0[k] = Vector3.Normalize(jet[k].Velocity); up[k] = 0f; }
                    }
                    last = d;
                    if (!open) continue;
                    if (w.Time - pass <= 5f)
                        for (int k = 0; k < 2; k++) { var v = Vector3.Normalize(jet[k].Velocity); turn[k] += Vector3.Cross(v0[k], v); up[k] += v.Y * SimConfig.Dt / 5f; v0[k] = v; }
                    else if (circle < 0) circle = Vector3.Dot(turn[0], turn[1]) > 0f ? 1 : 0;
                    float na = SimMath.Angle(p.Forward, to), nb = SimMath.Angle(q.Forward, -to);
                    for (int k = 0; k < 2; k++)
                    {
                        float lead = (k == 0 ? nb - na : na - nb) * SimMath.Rad2Deg;
                        ahead[k] = lead > 60f && d < 3000f ? ahead[k] + SimConfig.Dt : 0f;
                        if (got == 2 && ahead[k] > 0.75f) got = k;
                    }
                    if (w.Time - pass > 20f) Close();
                }
                Close();
                lock (sync)
                {
                    for (int x = 0; x < g.Gains.Count; x++) { var y = g.Gains[x]; gained[y.Kind + 1, y.Jet]++; if (g.Held[x] >= 3f) kept[y.Kind + 1, y.Jet]++; }
                    won += w.Winner < 0 ? 0.5 : w.Winner == mine ? 1 : 0; if (by >= 0) ends[by, end]++; else dead++;
                    if (first < 0f) never++; else lasts.Add(w.Time - first);
                }
            });
            string Pc(double x, double all) => $"{100 * x / Math.Max(all, 1):0}%";
            Console.WriteLine($"{a.Name} v {b.Name}, {jets}, {bouts.Count} fights: wins {100 * won / bouts.Count:0.0} ±{98 / Math.Sqrt(bouts.Count):0.0}; over before a pass {Pc(never, bouts.Count)}; after the first pass a fight lasts {(lasts.Count > 0 ? lasts.OrderBy(x => x).ElementAt(lasts.Count / 2) : 0):0} s (median)");
            for (int k = 0; k < 2; k++) Console.WriteLine($"   {(k == 0 ? "A" : "B")} wins by: " + string.Join(", ", Enumerable.Range(0, Ways.Length).Where(x => ends[k, x] > 0).Select(x => $"{Ways[x]} {ends[k, x]}")));
            Console.WriteLine($"   first pass: at 1 km passing {room[0] / Math.Max(passes, 1):0} m apart, nose off A {off[0] / Math.Max(passes, 1):0} B {off[1] / Math.Max(passes, 1):0} deg; speed over best turn speed A {share[0] / Math.Max(passes, 1):0.00} B {share[1] / Math.Max(passes, 1):0.00}; slope of the path in the 5 s after A {climb[0] / Math.Max(late, 1):0.00} B {climb[1] / Math.Max(late, 1):0.00}");
            string Of(int[,] t, int c) => $"{Pc(t[c, 0], t[c, 0] + t[c, 1])} of {t[c, 0] + t[c, 1]}";
            Console.WriteLine($"   position gained by A (PositionGains): two-circle {Of(gained, 2)}, one-circle {Of(gained, 0)}, neither {Of(gained, 1)}; held 3 s: two-circle {Of(kept, 2)}, one-circle {Of(kept, 0)}, neither {Of(kept, 1)}");
            for (int f = 0; f < 2; f++) for (int c = 0; c < 2; c++)
                Console.WriteLine($"   {(f == 0 ? "first pass " : "later ones ")} {(c == 0 ? "one circle " : "two circles")} {n[f, c],4}: position to A {Pc(gain[f, c, 0], n[f, c])}, to B {Pc(gain[f, c, 1], n[f, c])}, to neither {Pc(gain[f, c, 2], n[f, c])}");
        }
    }
}
