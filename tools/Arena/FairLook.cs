using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using System.Threading;
using AllTheCircles.Sim;
using AllTheCircles.Sim.Flight;

namespace AllTheCircles.Arena
{
    /// <summary>What a person could not do, counted in A's fights against B: the stick, the over-pulls, enemies fought unseen, and how well the gun shoots.</summary>
    static class FairLook
    {
        private static readonly string[] Names =
        {
            "seconds a fight", "stick steps a second faster than 8 half throws/s", "stick flips from one side to the other in one tick, a minute",
            "limiter off, % of the time", "own sight past 0.4 dark, %", "past 0.625, %", "limiter off while past 0.625, %",
            "designating an enemy no sensor has, %", "the same past 2 NM, %", "fighting one a player would not have (behind ground, no radar), %", "the same inside 2 NM, %", "rounds a fight", "hits a fight", "hits of 100 rounds", "nose off the exact lead when firing, deg", "range when firing, m",
            "getting out of the other's way, times a fight", "the other getting out of its way, times a fight", "of the passes where either did, it did so first or alone, %",
        };

        public static void Run(Entrant a, Entrant b, int seeds, int from, string jets, Terrain terrain, int threads)
        {
            var bouts = new List<Bout>();
            for (int s = 0; s < seeds; s++) Card.Add(bouts, a, b, from + s, 1, jets);
            var sum = new double[24]; int next = 0; double most = 0;
            var ts = Enumerable.Range(0, threads > 0 ? threads : Environment.ProcessorCount).Select(_ => new Thread(() =>
            {
                for (int i; (i = Interlocked.Increment(ref next) - 1) < bouts.Count;)
                {
                    int team = i % 2; var m = new double[24]; bool was1 = false, was2 = false; float met = -10f; float dark = 0f, darkest = 0f; ControlInput was = default; int fired = 0;
                    Flier.Fly(bouts[i], terrain, false, w =>
                    {
                        foreach (var e in w.Events) if (e.Type == SimEventType.GunHit && e.ActorId >= 0 && w.Get(e.ActorId).Team == team) m[10]++;
                        Aircraft p = w.Aircraft.First(x => x.Team == team), q = w.Aircraft.First(x => x.Team != team);
                        fired = p.RoundsFired;
                        if (!p.Alive || !q.Alive) return;
                        var now = p.Input;
                        m[0]++;
                        bool d1 = p.Pilot is Gens.P12.BotBrain x1 && x1.Dodging, d2 = q.Pilot is Gens.P12.BotBrain x2 && x2.Dodging;
                        if (d1 && !was1) m[16]++;
                        if (d2 && !was2) m[17]++;
                        if (d1 || d2) { if (w.Time - met > 3f) { m[18]++; if (d1) m[19]++; } met = w.Time; }
                        was1 = d1; was2 = d2;
                        float dp = Math.Abs(now.Pitch - was.Pitch), dr = Math.Abs(now.Roll - was.Roll);
                        if (Math.Max(dp, dr) > 8.01f * SimConfig.Dt) m[1]++;
                        if (now.Roll * was.Roll < 0f && dr > 1f || now.Pitch * was.Pitch < 0f && dp > 1f) m[2]++;
                        was = now;
                        dark = Blackout.Step(dark, p.LoadFactor, p.Body.Fbw, SimConfig.Dt);
                        darkest = Math.Max(darkest, dark);
                        if (now.OverPull) m[3]++;
                        if (dark > 0.4f) m[4]++;
                        if (dark > 0.625f) { m[5]++; if (now.OverPull) m[6]++; }
                        if (now.Designated == q.Id + 1 && !p.KnownContacts.Contains(q.Id)) { m[7]++; if (Vector3.Distance(p.Position, q.Position) > 3704f) m[8]++; }
                        if (now.Designated == q.Id + 1 && !Gens.P12.Eyes.Shown(w, team, q)) { m[14]++; if (Vector3.Distance(p.Position, q.Position) < 3704f) m[15]++; }
                        if (now.FireGun && !p.GunOverheated) { m[11]++; m[20] += p.GunLock; if (p.GunLock > 0.5f) m[21]++; m[12] += SimMath.Angle(p.Forward, Gunnery.Aim(p, q, out float _)) * SimMath.Rad2Deg; m[13] += Vector3.Distance(p.Position, q.Position); }
                    });
                    m[9] = fired;
                    lock (sum) { for (int k = 0; k < sum.Length; k++) sum[k] += m[k]; most = Math.Max(most, darkest); }
                }
            })).ToList();
            ts.ForEach(t => t.Start()); ts.ForEach(t => t.Join());
            double ticks = sum[0], n = bouts.Count;
            double[] show =
            {
                ticks * SimConfig.Dt / n, 60 * sum[1] / ticks, 3600 * sum[2] / ticks, 100 * sum[3] / ticks, 100 * sum[4] / ticks, 100 * sum[5] / ticks, 100 * sum[6] / ticks,
                100 * sum[7] / ticks, 100 * sum[8] / ticks, 100 * sum[14] / ticks, 100 * sum[15] / ticks, sum[9] / n, sum[10] / n, 100 * sum[10] / Math.Max(1, sum[9]), sum[12] / Math.Max(1, sum[11]), sum[13] / Math.Max(1, sum[11]), sum[16] / n, sum[17] / n, 100 * sum[19] / Math.Max(1, sum[18]),
            };
            Console.WriteLine($"{a.Name} v {b.Name}{(jets == null ? "" : " " + jets)}, {n} fights; darkest its own sight got {most:0.00}");
            Console.WriteLine($"  auto aim while firing: locked on {100 * sum[20] / Math.Max(1, sum[11]):0.0}% on average, more than half {100 * sum[21] / Math.Max(1, sum[11]):0.0}% of the time");
            for (int k = 0; k < show.Length; k++) Console.WriteLine($"  {Names[k],-66} {show[k],8:0.00}");
        }
    }
}
