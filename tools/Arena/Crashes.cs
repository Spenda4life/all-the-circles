using System;
using System.Collections.Generic;
using System.Numerics;
using System.Threading.Tasks;
using AllTheCircles.Sim;
using AllTheCircles.Sim.Flight;

namespace AllTheCircles.Arena
{
    /// <summary>How A flies into the ground, 1v1: the last seconds of each jet of A that did, one line a second.</summary>
    static class Crashes
    {
        public static void Run(Entrant a, Entrant b, int seeds, int from, string jets, Terrain terrain, int seconds)
        {
            var bouts = new List<Bout>();
            for (int i = 0; i < seeds; i++) Card.Add(bouts, a, b, from + i, 1, jets);
            var said = new string[bouts.Count];
            Parallel.For(0, bouts.Count, new ParallelOptions { MaxDegreeOfParallelism = 2 }, i =>
            {
                int side = i % 2;
                var last = new Queue<string>(); float next = 0f;
                var r = Flier.Fly(bouts[i], terrain, false, w =>
                {
                    if (w.Time < next) return;
                    next = w.Time + 1f;
                    Aircraft p = w.Aircraft[side], q = w.Aircraft[1 - side];
                    var to = q.Position - p.Position;
                    last.Enqueue($"  {w.Time,5:0} spd {p.Speed / p.BestTurnSpeed,4:0.00} agl {p.Position.Y - w.Surface(p.Position),5:0} climb {p.Velocity.Y,5:0} g {p.LoadFactor,4:0.0} up {p.Up.Y,5:0.00} nose-path {SimMath.Angle(p.Forward, p.Velocity) * SimMath.Rad2Deg,3:0} d {to.Length(),5:0} off {SimMath.Angle(p.Forward, to) * SimMath.Rad2Deg,3:0} hp {p.Health,3:0} foe agl {q.Position.Y - w.Surface(q.Position),5:0} hp {q.Health,3:0}");
                    if (last.Count > seconds) last.Dequeue();
                });
                if (r.Crashes[side] > 0) said[i] = $"seed {bouts[i].Seed} seat {side}, {r.Time:0} s\n" + string.Join("\n", last);
            });
            int n = 0;
            foreach (var s in said) if (s != null) { n++; Console.WriteLine(s); }
            Console.WriteLine($"{n} of {bouts.Count} fights lost to the ground");
        }
    }
}
