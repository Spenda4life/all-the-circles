using System;
using System.Collections.Generic;
using System.Threading;
using AllTheCircles.Sim;
using AllTheCircles.Sim.Flight;

namespace AllTheCircles.Arena
{
    /// <summary>
    /// Whether A reaches into B other than by flying: each fight is flown twice, the second time with A's recorded stick played back
    /// by a pilot that thinks nothing. B must then do exactly the same, tick for tick; anything A changes behind B's back shows.
    /// </summary>
    static class LeakCheck
    {
        private sealed class Tape : IPilot
        {
            public List<ControlInput> Moves; private int _at;
            public void Think(World world, Aircraft self, float dt, ref ControlInput input) { if (_at < Moves.Count) input = Moves[_at++]; }
        }

        public static void Run(Entrant a, Entrant b, int seeds, int from, string jets, Terrain terrain, int threads)
        {
            var bouts = new List<Bout>();
            for (int s = 0; s < seeds; s++) Card.Add(bouts, a, b, from + s, 1, jets);
            int next = 0, differ = 0; long ticks = 0;
            var ts = new Thread[threads > 0 ? threads : Environment.ProcessorCount];
            for (int k = 0; k < ts.Length; k++) (ts[k] = new Thread(() =>
            {
                for (int i; (i = Interlocked.Increment(ref next) - 1) < bouts.Count;)
                {
                    int mine = i % 2; var ours = new List<ControlInput>(); var theirs = new List<ControlInput>();
                    var w = Flier.Build(bouts[i], terrain);
                    while (w.State == MatchState.Running && w.Time < Flier.Longest) { w.Tick(SimConfig.Dt); ours.Add(w.Aircraft[mine].Input); theirs.Add(w.Aircraft[1 - mine].Input); w.Events.Clear(); }
                    var v = Flier.Build(bouts[i], terrain);
                    v.Aircraft[mine].Pilot = new Tape { Moves = ours };
                    bool same = true; int t = 0;
                    while (v.State == MatchState.Running && v.Time < Flier.Longest && same)
                    {
                        v.Tick(SimConfig.Dt); v.Events.Clear();
                        same = t < theirs.Count && (!v.Aircraft[1 - mine].Alive || v.Aircraft[1 - mine].Input.Equals(theirs[t])); t++;
                    }
                    if (!same || t != theirs.Count || v.Winner != w.Winner) Interlocked.Increment(ref differ);
                    Interlocked.Add(ref ticks, t);
                }
            })).Start();
            foreach (var t in ts) t.Join();
            Console.WriteLine($"{b.Name} against {a.Name} and against its stick played back: " + (differ == 0 ? $"the same stick on all {ticks} ticks of {bouts.Count} fights" : $"{differ} of {bouts.Count} fights differ"));
        }
    }
}
