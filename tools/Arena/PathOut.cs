using System;
using System.IO;
using AllTheCircles.Sim;
using AllTheCircles.Sim.Flight;

namespace AllTheCircles.Arena
{
    /// <summary>"path A B --jets X --from SEED --csv FILE": one fight's flight paths, ten lines a second, to draw.</summary>
    static class PathOut
    {
        public static void Run(Entrant a, Entrant b, string jets, int seed, string csv, Terrain terrain)
        {
            var l = new System.Collections.Generic.List<Bout>(); Card.Add(l, a, b, seed, 1, jets);
            var w = Flier.Build(l[0], terrain);
            using var f = new StreamWriter(csv);
            f.WriteLine("t,x0,y0,z0,fx0,fy0,fz0,v0,g0,h0,gun0,x1,y1,z1,fx1,fy1,fz1,v1,g1,h1,gun1,event");
            string note = "";
            while (w.State == MatchState.Running && w.Time < Flier.Longest)
            {
                w.Tick(SimConfig.Dt);
                foreach (var e in w.Events) if (e.Type == SimEventType.Kill || e.Type == SimEventType.MissileLaunched) note += e.Text.Replace(',', ' ') + ";";
                w.Events.Clear();
                if (w.Ticks % (SimConfig.TickRate / 10) != 0 && w.State == MatchState.Running) continue;
                string s = $"{w.Time:0.00}";
                foreach (var p in w.Aircraft) s += FormattableString.Invariant($",{p.Position.X:0.0},{p.Position.Y:0.0},{p.Position.Z:0.0},{p.Forward.X:0.000},{p.Forward.Y:0.000},{p.Forward.Z:0.000},{p.Speed:0.0},{p.LoadFactor:0.0},{p.Health:0},{(p.Input.FireGun ? 1 : 0)}");
                f.WriteLine(s + "," + note); note = "";
            }
            Console.WriteLine($"seed {seed}: won by {(w.Winner < 0 ? "nobody" : w.Winner == 0 ? a.Name : b.Name)} at {w.Time:0} s");
        }
    }
}
