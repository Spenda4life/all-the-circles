using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using AllTheCircles.Sim;
using AllTheCircles.Sim.Flight;

namespace AllTheCircles.Arena
{
    /// <summary>How A uses its gun chances: for each distance, the time with the nose within so many degrees of the aim point, the share of it firing, and the hits.</summary>
    static class GunLook
    {
        static readonly float[] Off = { 0.25f, 0.5f, 1, 2, 4, 8, 15 }, Far = { 152, 300, 450, 610, 800, 1200 };
        public static void Run(Entrant a, Entrant b, string jets, int seeds, int from, Terrain terrain)
        {
            var bouts = new List<Bout>();
            for (int i = 0; i < seeds; i++) Card.Add(bouts, a, b, from + i, 1, jets);
            var t = new double[Far.Length, Off.Length]; var fired = new double[Far.Length, Off.Length]; var rounds = new double[Far.Length]; var hits = new double[Far.Length];
            System.Threading.Tasks.Parallel.For(0, bouts.Count, i =>
            {
                var w = Flier.Build(bouts[i], terrain); int mine = i % 2;
                while (w.State == MatchState.Running && w.Time < Flier.Longest)
                {
                    w.Tick(SimConfig.Dt);
                    Aircraft p = w.Aircraft[mine], q = w.Aircraft[1 - mine];
                    float d = Vector3.Distance(p.Position, q.Position);
                    int f = Array.FindIndex(Far, x => d < x);
                    if (f >= 0) foreach (var e in w.Events) if (e.Type == SimEventType.GunHit && e.ActorId == p.Id) lock (hits) hits[f]++;
                    w.Events.Clear();
                    if (f < 0 || !p.Alive || !q.Alive) continue;
                    float off = SimMath.Angle(p.Forward, Gunnery.Aim(p, q, out _)) * SimMath.Rad2Deg;
                    int o = Array.FindIndex(Off, x => off < x);
                    if (o < 0) continue;
                    lock (t) { t[f, o] += SimConfig.Dt; if (p.Input.FireGun && !p.GunOverheated) { fired[f, o] += SimConfig.Dt; rounds[f] += SimConfig.Dt * WeaponDefs.Gun.RoundsPerSecond; } }
                }
            });
            Console.WriteLine($"{a.Name}, seconds a fight with the nose within (share of it firing):");
            Console.WriteLine("  within m " + string.Concat(Off.Select(x => $"{x + " deg",14}")) + "   rounds  hits  a round");
            for (int f = 0; f < Far.Length; f++)
                Console.WriteLine($"  {Far[f],8} " + string.Concat(Enumerable.Range(0, Off.Length).Select(o => $"{t[f, o] / bouts.Count,8:0.00} {100 * fired[f, o] / Math.Max(t[f, o], 1e-6),4:0}%")) + $"  {rounds[f] / bouts.Count,6:0.0} {hits[f] / bouts.Count,5:0.0} {100 * hits[f] / Math.Max(rounds[f], 1),5:0}%");
        }
    }
}
