using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Threading.Tasks;
using AllTheCircles.Sim;
using AllTheCircles.Sim.Flight;

namespace AllTheCircles.Arena
{
    /// <summary>
    /// Which mechanic tilts a fight: every loss as a line (when, who, to what, was the killer the one it was fighting, and both jets 5 s before), and a
    /// line for the fight's end. Read by circle/mech/mech.py. A SAM kill is written down like any other loss: leave those fights out there.
    /// ARENA_FIRST=1 stops at the first loss.
    /// </summary>
    internal static class Mech
    {
        private static readonly bool First = Environment.GetEnvironmentVariable("ARENA_FIRST") == "1";

        public static void Run(Entrant a, Entrant b, int rates, int radii, int seeds, int from, string csv, Terrain terrain)
        {
            var lines = new string[2 * seeds][];
            Parallel.For(0, 2 * seeds, new ParallelOptions { MaxDegreeOfParallelism = Environment.ProcessorCount }, i =>
            {
                int seed = from + i / 2, rate = i % 2; // the rate jets' team
                var w = Flier.Build(rate == 0 ? new Bout { Seed = seed, Size = Math.Max(rates, radii), T0 = a, T1 = b, J0 = 0, J1 = 1, N0 = rates, N1 = radii }
                    : new Bout { Seed = seed, Size = Math.Max(rates, radii), T0 = b, T1 = a, J0 = 1, J1 = 0, N0 = radii, N1 = rates }, terrain);
                var outs = new List<string>(); float pass = -1f, last = float.MaxValue; int lost = 0;
                var log = w.Aircraft.ToDictionary(x => x.Id, _ => new List<(float Speed, float Height, int On, float Load, float Flares)>()); // twice a second
                var spd = new double[2, 4]; // by side: s alive after the pass, then the sums of speed, height, and share of the time an enemy is behind it within 3 km
                string F(float v) => v.ToString("0.#", CultureInfo.InvariantCulture);
                while (w.State == MatchState.Running && w.Time < Flier.Longest)
                {
                    w.Tick(SimConfig.Dt);
                    if (pass < 0f) { float d = float.MaxValue; foreach (var x in w.Aircraft) foreach (var y in w.Aircraft) if (x.Team < y.Team) d = Math.Min(d, Vector3.Distance(x.Position, y.Position)); if (last < 1500f && d > last) pass = w.Time; last = d; }
                    if (w.Ticks % 30 == 0) foreach (var x in w.Aircraft) if (x.Alive)
                    {
                        log[x.Id].Add((x.Speed, x.Position.Y, x.Input.Designated - 1, x.LoadFactor, x.Flares));
                        if (pass < 0f) continue;
                        int s = x.Team == rate ? 0 : 1; bool chased = false;
                        foreach (var e in w.Aircraft) if (e.Alive && e.Team != x.Team && Vector3.Distance(e.Position, x.Position) < 3000f && SimMath.Angle(x.Forward, x.Position - e.Position) < 1.05f && SimMath.Angle(e.Forward, x.Position - e.Position) < 0.7f) chased = true;
                        spd[s, 0]++; spd[s, 1] += x.Speed; spd[s, 2] += x.Position.Y; if (chased) spd[s, 3]++;
                    }
                    foreach (var e in w.Events) if (e.Type == SimEventType.Kill)
                    {
                        var x = w.Get(e.TargetId); if (x == null) continue; lost++;
                        var k = e.ActorId >= 0 ? w.Get(e.ActorId) : null;
                        string how = x.DeathCause == World.SamKill ? "sam" : k != null ? e.Text.EndsWith("guns") ? "gun" : "missile" : e.Text.Contains("collided") ? "midair" : "ground";
                        var l = log[x.Id]; var z = l.Count > 10 ? l[^11] : l.LastOrDefault(); var kz = k != null && log[k.Id].Count > 10 ? log[k.Id][^11] : default;
                        outs.Add(string.Join(",", "L", seed, rate, lost, x.Team == rate ? 0 : 1, how, F(w.Time), F(pass), k == null ? -1 : z.On == k.Id ? 1 : 0, F(z.Speed), F(z.Height), F(kz.Speed), F(kz.Height), F(z.Flares), x.Missiles, k == null ? -1 : F(SimMath.Angle(x.Forward, x.Position - k.Position) * SimMath.Rad2Deg),
                            w.Aircraft.Count(q => q.Alive && q.Team == rate), w.Aircraft.Count(q => q.Alive && q.Team != rate)));
                    }
                    w.Events.Clear();
                    if (First && lost > 0) break;
                }
                outs.Add(string.Join(",", "E", seed, rate, w.Winner < 0 ? -1 : w.Winner == rate ? 0 : 1, F(w.Time), F(pass), string.Join(",", Enumerable.Range(0, 2).SelectMany(s => Enumerable.Range(0, 4).Select(c => F((float)(c == 0 ? spd[s, 0] / 2 : spd[s, c] / Math.Max(spd[s, 0], 1) * (c == 3 ? 100 : 1))))))));
                lines[i] = outs.ToArray();
            });
            if (csv != null) File.WriteAllLines(csv, lines.SelectMany(x => x)); else foreach (var l in lines.SelectMany(x => x)) Console.WriteLine(l);
        }
    }
}
