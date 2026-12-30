using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using AllTheCircles.Sim;
using AllTheCircles.Sim.Flight;

namespace AllTheCircles.Arena
{
    /// <summary>How team fights are won: "anatomy A B --size 2": who had whom designated at each kill, how many were near, and what the first kill is worth.</summary>
    static class Anatomy
    {
        public static void Run(Entrant a, Entrant b, int size, int seeds, int from, Terrain terrain)
        {
            var bouts = new List<Bout>();
            for (int i = 0; i < seeds; i++) Card.Add(bouts, a, b, from + i, size);
            var rows = new List<(int side, bool gun, int state, int us, int them, float range, bool unseen, bool first)>[bouts.Count];
            var firsts = new (int side, bool won, float t)[bouts.Count];
            var open = new float[bouts.Count, 2]; // s with an enemy inside 5 km, outnumbering or outnumbered there, for A
            var sight = new float[bouts.Count, 2]; // s before the first kill with an enemy on the picture, for A and for B
            System.Threading.Tasks.Parallel.For(0, bouts.Count, i =>
            {
                var w = Flier.Build(bouts[i], terrain); int mine = i % 2;
                var l = rows[i] = new List<(int, bool, int, int, int, float, bool, bool)>();
                firsts[i] = (-1, false, 0);
                var told = new Dictionary<int, int>(); var knew = new Dictionary<int, HashSet<int>>();
                while (w.State == MatchState.Running && w.Time < Flier.Longest)
                {
                    foreach (var j in w.Aircraft) if (j.Alive) { told[j.Id] = j.Input.Designated - 1; knew[j.Id] = new HashSet<int>(j.KnownContacts); }
                    w.Tick(SimConfig.Dt);
                    foreach (var e in w.Events)
                    {
                        if (e.Type != SimEventType.Kill || e.ActorId < 0) continue;
                        var k = w.Get(e.ActorId); var v = w.Get(e.TargetId);
                        if (k.Team == v.Team) continue;
                        int us = w.Aircraft.Count(x => x.Alive && x.Team == k.Team && Vector3.Distance(x.Position, v.Position) < 5000f);
                        int them = 1 + w.Aircraft.Count(x => x.Alive && x != v && x.Team == v.Team && Vector3.Distance(x.Position, v.Position) < 5000f);
                        int st = told[v.Id] == k.Id ? 0 : told[v.Id] < 0 ? 2 : 1;
                        bool first = firsts[i].side < 0;
                        if (first) firsts[i] = (k.Team == mine ? 0 : 1, false, w.Time);
                        l.Add((k.Team == mine ? 0 : 1, e.Text.EndsWith("guns"), st, us, them, Vector3.Distance(k.Position, v.Position), !knew[v.Id].Contains(k.Id), first));
                    }
                    w.Events.Clear();
                    if (w.Ticks % 30 == 0 && firsts[i].side < 0)
                    {
                        // Before the first kill: how long each side holds the other on its picture.
                        foreach (var j in w.Aircraft) if (j.Alive && j.KnownContacts.Count > 0) sight[i, j.Team == mine ? 0 : 1] += 0.5f / size;
                    }
                    if (w.Ticks % 30 == 0) foreach (var j in w.Aircraft)
                    {
                        if (!j.Alive || j.Team != mine) continue;
                        int f = w.Aircraft.Count(x => x.Alive && x.Team == mine && Vector3.Distance(x.Position, j.Position) < 5000f), h = w.Aircraft.Count(x => x.Alive && x.Team != mine && Vector3.Distance(x.Position, j.Position) < 5000f);
                        if (h == 0 || f == h) continue;
                        open[i, f > h ? 0 : 1] += 0.5f;
                    }
                }
                if (firsts[i].side >= 0) firsts[i].won = w.Winner == (firsts[i].side == 0 ? mine : 1 - mine);
            });
            foreach (int side in new[] { 0, 1 })
            {
                var k = rows.SelectMany(x => x).Where(x => x.side == side).ToList();
                if (k.Count == 0) continue;
                string P(Func<(int side, bool gun, int state, int us, int them, float range, bool unseen, bool first), bool> f) => $"{100.0 * k.Count(f) / k.Count,3:0}%";
                var fs = firsts.Where(x => x.side == side).ToList();
                Console.WriteLine($"{(side == 0 ? a : b).Name}: {k.Count} kills, gun {P(x => x.gun)}; the victim was on its killer {P(x => x.state == 0)}, on another {P(x => x.state == 1)}, on no one {P(x => x.state == 2)}, never saw it {P(x => x.unseen)}; "
                    + $"we were more there {P(x => x.us > x.them)}, even {P(x => x.us == x.them)}, fewer {P(x => x.us < x.them)}; first kill {fs.Count}, then won {100.0 * fs.Count(x => x.won) / Math.Max(fs.Count, 1):0}%, at {(fs.Count > 0 ? fs.Select(x => x.t).OrderBy(x => x).ElementAt(fs.Count / 2) : 0):0} s");
                foreach (bool gun in new[] { true, false }) { var g = k.Where(x => x.gun == gun).ToList(); if (g.Count > 0) Console.WriteLine($"     by {(gun ? "gun" : "missile")}: on its killer {100.0 * g.Count(x => x.state == 0) / g.Count:0}%, on another {100.0 * g.Count(x => x.state == 1) / g.Count:0}%, first kills {g.Count(x => x.first)}, median range {g.Select(x => x.range).OrderBy(x => x).ElementAt(g.Count / 2):0} m"); }
            }
            double more = 0, fewer = 0; for (int i = 0; i < bouts.Count; i++) { more += open[i, 0]; fewer += open[i, 1]; }
            double sa = 0, sb = 0; for (int i = 0; i < bouts.Count; i++) { sa += sight[i, 0]; sb += sight[i, 1]; }
            Console.WriteLine($"before the first kill {a.Name} has an enemy on its picture {sa / bouts.Count:0} s, {b.Name} {sb / bouts.Count:0} s");
            Console.WriteLine($"{a.Name}: jet-seconds a match with more of us near {more / bouts.Count:0}, with fewer {fewer / bouts.Count:0}");
        }
    }
}
