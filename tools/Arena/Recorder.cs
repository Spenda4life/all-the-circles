using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using AllTheCircles.Gens.P9;
using AllTheCircles.Sim;
using AllTheCircles.Sim.Flight;

namespace AllTheCircles.Arena
{
    /// <summary>
    /// Fights for learn.py: once a second, each jet's picture of the fight (Net.Read) with how it ended for it. A row is 32
    /// floats: pairing (0 RR, 1 RX, 2 XR, 3 XX), the picture, score (1 won), seconds left, 1 if a SAM or the ground ended it.
    /// </summary>
    static class Recorder
    {
        public static void Run(List<Entrant> all, int seeds, int from, string jets, string file, Terrain terrain, int threads)
        {
            var bouts = new List<Bout>();
            for (int s = 0; s < seeds; s++) // each against a random other, or itself
            {
                var r = new Random(from + s);
                Card.Add(bouts, all[r.Next(all.Count)], all[r.Next(all.Count)], from + s, 1, jets);
            }
            using var to = new BufferedStream(File.Create(file), 1 << 20);
            int next = 0; long rows = 0;
            var ts = Enumerable.Range(0, threads > 0 ? threads : Environment.ProcessorCount).Select(_ => new Thread(() =>
            {
                for (int i; (i = Interlocked.Increment(ref next) - 1) < bouts.Count;)
                {
                    var seen = new List<float[]>();
                    var res = Flier.Fly(bouts[i], terrain, false, w =>
                    {
                        if (w.Ticks % 60 != 0) return;
                        foreach (var a in w.Aircraft)
                            foreach (var b in w.Aircraft)
                            {
                                if (a.Team == b.Team || !a.Alive || !b.Alive) continue;
                                if (System.Numerics.Vector3.Distance(a.Position, b.Position) > 6000f) continue;
                                var row = new float[32];
                                row[0] = (a.Type == AircraftType.RateJet ? 0 : 2) + (b.Type == AircraftType.RateJet ? 0 : 1);
                                Net.Read(w, a, b, row.AsSpan(1, Net.In));
                                row[29] = a.Team; row[30] = w.Time;
                                seen.Add(row);
                            }
                    });
                    if (res.Winner < 0) continue;
                    lock (to)
                        foreach (var row in seen)
                        {
                            row[29] = res.Winner == (int)row[29] ? 1f : 0f; row[30] = res.Time - row[30];
                            row[31] = res.Sams.Sum() + res.Crashes.Sum() > 0 ? 1f : 0f;
                            to.Write(MemoryMarshal.AsBytes(row.AsSpan())); rows++;
                        }
                }
            })).ToList();
            ts.ForEach(t => t.Start()); ts.ForEach(t => t.Join());
            Console.WriteLine($"{bouts.Count} fights, {rows} rows");
        }
    }
}
