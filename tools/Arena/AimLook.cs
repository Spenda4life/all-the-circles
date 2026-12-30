using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using AllTheCircles.Sim;
using AllTheCircles.Sim.Flight;

namespace AllTheCircles.Arena
{
    /// <summary>How near the aim point A holds its nose nose to nose, by distance: how far off right and up (deg), whether that is a steady lag or a swing, and the rounds and hits.</summary>
    static class AimLook
    {
        public static void Run(Entrant a, Entrant b, string jets, int seeds, int from, Terrain terrain)
        {
            var bouts = new List<Bout>();
            for (int i = 0; i < seeds; i++) Card.Add(bouts, a, b, from + i, 1, jets);
            const int Bins = 7; // 200 m each
            var s = new double[Bins, 9];
            System.Threading.Tasks.Parallel.For(0, bouts.Count, i =>
            {
                var w = Flier.Build(bouts[i], terrain); int m = i % 2;
                while (w.State == MatchState.Running && w.Time < 90f)
                {
                    w.Tick(SimConfig.Dt);
                    Aircraft p = w.Aircraft[m], q = w.Aircraft[1 - m];
                    float d = Vector3.Distance(p.Position, q.Position); int k = (int)(d / 200f);
                    int hit = w.Events.Count(e => e.Type == SimEventType.GunHit && e.ActorId == p.Id);
                    w.Events.Clear();
                    if (k >= Bins || !p.Alive || !q.Alive || SimMath.Angle(p.Forward, q.Position - p.Position) > 0.35f || SimMath.Angle(q.Forward, p.Position - q.Position) > 0.35f) continue;
                    Vector3 lead = Gunnery.Aim(p, q, out _), l = Vector3.Transform(lead, Quaternion.Conjugate(p.Rotation));
                    double x = Math.Atan2(l.X, l.Z) * 57.3, y = Math.Atan2(l.Y, l.Z) * 57.3;
                    lock (s) { s[k, 0]++; s[k, 1] += x; s[k, 2] += y; s[k, 3] += x * x; s[k, 4] += y * y; s[k, 5] += hit; s[k, 6] += Math.Abs(p.LoadFactor); s[k, 7] += Math.Abs(q.LoadFactor); if (Math.Sqrt(x * x + y * y) < 0.3) s[k, 8]++; }
                }
            });
            Console.WriteLine($"{a.Name} v {b.Name} {jets}, nose to nose: m, s a fight, lead right of the nose deg (mean, rms), above it (mean, rms), share within 0.3 deg, hits a second, g ours, theirs");
            for (int k = 0; k < Bins; k++) { double n = Math.Max(s[k, 0], 1); Console.WriteLine($"  {k * 200,5}  {s[k, 0] / 60 / bouts.Count:0.00} s   {s[k, 1] / n,5:0.00} {Math.Sqrt(s[k, 3] / n),5:0.00}   {s[k, 2] / n,5:0.00} {Math.Sqrt(s[k, 4] / n),5:0.00}   {100 * s[k, 8] / n,3:0}%  {s[k, 5] / n * 60,5:0.0}   {s[k, 6] / n:0.0} {s[k, 7] / n:0.0}"); }
        }
    }
}
