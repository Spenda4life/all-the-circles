using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using AllTheCircles.Sim;
using AllTheCircles.Sim.Flight;

namespace AllTheCircles.Arena
{
    /// <summary>"passes A B --jets RR": how each gun kill of a 1v1 came about: after how many passes, and how the two stood in the seconds before it.</summary>
    static class Passes
    {
        private static readonly float[] Back = { 6f, 4f, 3f, 2f, 1f, 0f };
        private struct Shot { public float T, Range, Off, Aspect, Mine, Theirs; } // the killer's nose off the victim, the victim's off the killer (deg), speeds
        private sealed class Row { public int Side, Passed; public bool HeadOn; public float At; public Shot[] Before; }

        public static void Run(Entrant a, Entrant b, string jets, int seeds, int from, Terrain terrain)
        {
            var bouts = new List<Bout>();
            for (int i = 0; i < seeds; i++) Card.Add(bouts, a, b, from + i, 1, jets);
            var rows = new Row[bouts.Count];
            System.Threading.Tasks.Parallel.For(0, bouts.Count, i =>
            {
                var w = Flier.Build(bouts[i], terrain); int mine = i % 2, passes = 0; float was = -1f;
                var p = w.Aircraft[0]; var q = w.Aircraft[1];
                var log = new List<Shot[]>();
                Shot Of(Sim.Aircraft s, Sim.Aircraft t)
                {
                    Vector3 to = SimMath.SafeNormalize(t.Position - s.Position, Vector3.UnitZ);
                    return new Shot { T = w.Time, Range = Vector3.Distance(s.Position, t.Position), Off = SimMath.Angle(s.Forward, to) * SimMath.Rad2Deg, Aspect = SimMath.Angle(t.Forward, -to) * SimMath.Rad2Deg, Mine = s.Speed, Theirs = t.Speed };
                }
                while (w.State == MatchState.Running && w.Time < Flier.Longest && rows[i] == null)
                {
                    log.Add(new[] { Of(p, q), Of(q, p) });
                    float closing = Vector3.Dot(q.Velocity - p.Velocity, p.Position - q.Position);
                    if (was > 0f && closing <= 0f && Vector3.Distance(p.Position, q.Position) < 1500f) passes++;
                    was = closing;
                    w.Tick(SimConfig.Dt);
                    foreach (var e in w.Events)
                    {
                        if (e.Type != SimEventType.Kill || e.ActorId < 0 || !e.Text.EndsWith("guns")) continue;
                        int k = e.ActorId == p.Id ? 0 : 1;
                        var before = Back.Select(s => log[Math.Max(0, log.Count - 1 - (int)(s / SimConfig.Dt))][k]).ToArray();
                        rows[i] = new Row { Side = w.Get(e.ActorId).Team == mine ? 0 : 1, Passed = passes, HeadOn = before[^1].Aspect < 60f, At = w.Time, Before = before };
                    }
                    w.Events.Clear();
                }
            });
            foreach (int side in new[] { 0, 1 }) foreach (bool head in new[] { true, false })
            {
                var k = rows.Where(x => x != null && x.Side == side && x.HeadOn == head).ToList();
                if (k.Count == 0) continue;
                Console.WriteLine($"{(side == 0 ? a : b).Name}: {k.Count} gun kills of {bouts.Count} {(head ? "head on" : "from the side or behind")}, after passes 0 / 1 / 2 / 3 / more: {string.Join(" / ", Enumerable.Range(0, 5).Select(n => k.Count(x => n < 4 ? x.Passed == n : x.Passed >= 4)))}, median {Mid(k.Select(x => x.At)):0} s");
                Console.WriteLine("    s before:          " + string.Join("", Back.Select(s => $"{s,7:0}")));
                void Line(string name, Func<Shot, float> f) => Console.WriteLine($"    {name,-19}" + string.Join("", Back.Select((_, j) => $"{Mid(k.Select(x => f(x.Before[j]))),7:0}")));
                Line("range m", s => s.Range); Line("killer's nose off", s => s.Off); Line("victim's nose off", s => s.Aspect); Line("killer's speed m/s", s => s.Mine); Line("victim's speed m/s", s => s.Theirs);
            }
        }
        private static float Mid(IEnumerable<float> x) { var l = x.OrderBy(v => v).ToList(); return l[l.Count / 2]; }
    }
}
