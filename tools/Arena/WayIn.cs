using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using AllTheCircles.Sim;
using AllTheCircles.Sim.Flight;

namespace AllTheCircles.Arena
{
    /// <summary>"wayin A B": what each brings to the first pass of a 1v1 (height, speed, lock, heat, who sees whom), and what the lower and the slower win.</summary>
    static class WayIn
    {
        sealed class One { public float Up, Agl, Alt, Speed, Share, Heat, Lock, Low, Hidden, Missiles; public bool Won, First; }

        public static void Run(Entrant a, Entrant b, int seeds, int from, Terrain terrain)
        {
            var bouts = new List<Bout>();
            for (int i = 0; i < seeds; i++) Card.Add(bouts, a, b, from + i, 1);
            var got = new One[bouts.Count, 2];
            System.Threading.Tasks.Parallel.For(0, bouts.Count, i =>
            {
                var w = Flier.Build(bouts[i], terrain); int mine = i % 2; bool met = false;
                var o = new[] { new One(), new One() }; var jets = new[] { w.Aircraft[0], w.Aircraft[1] };
                float t0 = 0f; int first = -1;
                while (w.State == MatchState.Running && w.Time < Flier.Longest)
                {
                    w.Tick(SimConfig.Dt);
                    if (first < 0) foreach (var e in w.Events) if (e.Type == SimEventType.GunHit || e.Type == SimEventType.Kill && e.ActorId >= 0) { first = e.ActorId; break; }
                    w.Events.Clear();
                    if (met) continue;
                    t0 += SimConfig.Dt;
                    float d = Vector3.Distance(jets[0].Position, jets[1].Position);
                    for (int k = 0; k < 2; k++)
                    {
                        if (jets[k].Altitude - w.Surface(jets[k].Position) < SimConfig.RadarFloor) o[k].Low += SimConfig.Dt; // under the radar's floor
                        if (d < SimConfig.RadarRange && !jets[1 - k].KnownContacts.Contains(jets[k].Id)) o[k].Hidden += SimConfig.Dt;
                    }
                    if (d > 2500f) continue;
                    met = true;
                    for (int k = 0; k < 2; k++)
                    {
                        var j = jets[k]; var x = o[k];
                        x.Alt = j.Altitude; x.Up = j.Altitude - jets[1 - k].Altitude; x.Agl = j.Altitude - w.Surface(j.Position); x.Speed = j.Speed; x.Share = j.Speed / j.BestTurnSpeed; x.Heat = j.Heat; x.Lock = j.Lock; x.Missiles = j.Missiles;
                        x.Low /= t0;
                    }
                }
                if (!met) return;
                for (int k = 0; k < 2; k++) { o[k].Won = w.Winner == k; o[k].First = first == jets[k].Id; got[i, k == mine ? 0 : 1] = o[k]; }
            });
            for (int s = 0; s < 2; s++)
            {
                var l = Enumerable.Range(0, bouts.Count).Where(i => got[i, s] != null).Select(i => got[i, s]).ToList();
                string M(Func<One, float> f) => $"{l.Average(f):0.##}";
                Console.WriteLine($"{(s == 0 ? a : b).Name}: {l.Count} first passes; at 2.5 km: height {M(x => x.Alt)} m ({M(x => x.Agl)} over the ground), above the other {M(x => x.Up)}, speed {M(x => x.Speed)} m/s, {M(x => x.Share)} x best turn speed, heat {M(x => x.Heat)}, lock {M(x => x.Lock)}, missiles left {M(x => x.Missiles)}; "
                    + $"before it: under the radar floor {100 * l.Average(x => x.Low):0}% of the time, unseen inside radar range {M(x => x.Hidden)} s; first blood {100.0 * l.Count(x => x.First) / l.Count:0}%, wins {100.0 * l.Count(x => x.Won) / l.Count:0}%");
            }
            var all = new List<(One X, One Y)>();
            for (int i = 0; i < bouts.Count; i++) if (got[i, 0] != null) { all.Add((got[i, 0], got[i, 1])); all.Add((got[i, 1], got[i, 0])); }
            void Bins(string what, Func<One, float> f, params float[] at)
            {
                Console.Write($"  wins by {what}:");
                for (int k = 0; k <= at.Length; k++) { var g = all.Where(p => (k == 0 || f(p.X) >= at[k - 1]) && (k == at.Length || f(p.X) < at[k])).ToList(); Console.Write($"  {(k == 0 ? "under " + at[0] : k == at.Length ? "over " + at[^1] : $"{at[k - 1]} to {at[k]}")}: {(g.Count == 0 ? 0 : 100.0 * g.Count(p => p.X.Won) / g.Count):0}% of {g.Count}"); }
                Console.WriteLine();
            }
            Bins("height over the other (m)", x => x.Up, -3000, -1000, -200, 200, 1000, 3000);
            Bins("speed over its best turn speed", x => x.Share, 0.9f, 1.2f, 1.5f, 1.8f);
            Bins("heat", x => x.Heat, 1.05f, 1.5f, 2.2f);
            Bins("lock on the other", x => x.Lock, 1f, 20f, 60f);
        }
    }
}
