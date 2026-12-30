using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using AllTheCircles.Sim;
using AllTheCircles.Sim.Flight;

namespace AllTheCircles.Arena
{
    /// <summary>What a bot costs the computer: each call of its Think timed, in 1v1s of it against itself, one at a time on one core.</summary>
    static class ThinkTime
    {
        sealed class Timed : IPilot
        {
            public IPilot Of; public List<double> Us;
            public void Think(World w, Aircraft a, float dt, ref ControlInput i) { long t = Stopwatch.GetTimestamp(); Of.Think(w, a, dt, ref i); Us.Add((Stopwatch.GetTimestamp() - t) * 1e6 / Stopwatch.Frequency); }
        }

        public static void Run(Entrant e, int seeds, int from, Terrain terrain)
        {
            foreach (var (j0, j1) in new[] { (0, 0), (0, 1), (1, 1) })
            {
                var us = new List<double>(); double flown = 0;
                for (int s = -2; s < seeds; s++)
                {
                    if (s == 0) { us.Clear(); flown = 0; } // the first two warm the code up
                    var w = Flier.Build(new Bout { Seed = from + s, Size = 1, T0 = e, T1 = e, J0 = j0, J1 = j1 }, terrain);
                    foreach (var a in w.Aircraft) a.Pilot = new Timed { Of = a.Pilot, Us = us };
                    while (w.State == MatchState.Running && w.Time < 200f) { w.Tick(SimConfig.Dt); w.Events.Clear(); }
                    flown += w.Time * 2;
                }
                us.Sort();
                Console.WriteLine($"{e.Name} {(j0 == 0 ? "rate" : "radius")} v {(j1 == 0 ? "rate" : "radius")}: {us.Sum() / flown / 1000:0.00} ms of one core a second for each bot ({us.Sum() / flown / 10000:0.00}%); one call: median {us[us.Count / 2]:0} us, 99% under {us[(int)(us.Count * 0.99)]:0}, 99.9% {us[(int)(us.Count * 0.999)]:0}");
            }
        }
    }
}
