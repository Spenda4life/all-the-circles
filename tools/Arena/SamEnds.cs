using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using AllTheCircles.Sim;
using AllTheCircles.Sim.Flight;

namespace AllTheCircles.Arena
{
    /// <summary>1v1s that go on into the SAM sites' time, a line of CSV each: both jets as the first site fired at either, and who the sites killed.</summary>
    static class SamEnds
    {
        public static void Run(Entrant a, Entrant b, int seeds, int from, string jets, string file, Terrain terrain)
        {
            var bouts = new List<Bout>();
            for (int i = 0; i < seeds; i++) Card.Add(bouts, a, b, from + i, 1, jets);
            var lines = new string[bouts.Count];
            System.Threading.Tasks.Parallel.For(0, bouts.Count, i => lines[i] = One(bouts[i], i, terrain));
            File.WriteAllText(file, "fight,a,t0,first,fl0,fl1,ms0,ms1,v0,v1,alt0,alt1,d,haven,shots0,shots1,in0,in1,used0,used1,tend,samdead,winner\n" + string.Concat(lines));
        }
        static string One(Bout b, int at, Terrain terrain)
        {
            var w = Flier.Build(b, terrain); string start = null; var shots = new int[2]; var inside = new float[2]; var seen = new HashSet<int>(); var fl = new int[2];
            int dead = -1;
            while (w.State == MatchState.Running && w.Time < Flier.Longest)
            {
                w.Tick(SimConfig.Dt);
                var x = w.Aircraft[0]; var y = w.Aircraft[1];
                foreach (var m in w.Missiles)
                    if (m.ShooterId == SamSites.ShooterId && seen.Add(m.Id))
                    {
                        int s = w.Get(m.TargetId).Team; shots[s]++;
                        if (start != null) continue;
                        fl[0] = x.Flares; fl[1] = y.Flares;
                        start = FormattableString.Invariant($"{at},{at % 2},{w.Time:0},{s},{x.Flares},{y.Flares},{x.Missiles},{y.Missiles},{x.Speed:0},{y.Speed:0},{x.Altitude:0},{y.Altitude:0},{System.Numerics.Vector3.Distance(x.Position, y.Position):0},{(SamSites.Haven(w, w.Time + SimConfig.SamWarn, out _) ? 1 : 0)}");
                    }
                foreach (var j in w.Aircraft) if (j.SamTime > 0f) inside[j.Team] += SimConfig.Dt;
                foreach (var e in w.Events) if (e.Type == SimEventType.Kill && w.Get(e.TargetId).DeathCause == World.SamKill) dead = w.Get(e.TargetId).Team;
                w.Events.Clear();
            }
            return start == null ? "" : FormattableString.Invariant($"{start},{shots[0]},{shots[1]},{inside[0]:0.0},{inside[1]:0.0},{fl[0] - w.Aircraft[0].Flares},{fl[1] - w.Aircraft[1].Flares},{w.Time:0},{dead},{w.Winner}\n");
        }
    }
}
