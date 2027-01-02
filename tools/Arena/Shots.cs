using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Numerics;
using AllTheCircles.Sim;
using AllTheCircles.Sim.Flight;

namespace AllTheCircles.Arena
{
    /// <summary>Every missile of some 1v1s as a line of CSV: how it was fired, what it did to its target and how it ended.</summary>
    static class Shots
    {
        sealed class Shot { public int Side, Id; public float Lock, D, Tail, Nose, Heat, Speed, TSpeed, Alt, T0, Off0, Off5 = float.NaN; public int Jet, TJet, Flares, Used, N; public string End = "flying"; public float T1; }
        public static void Run(Entrant a, Entrant b, int seeds, int from, string file, Terrain terrain, string jets = null)
        {
            var bouts = new List<Bout>();
            for (int i = 0; i < seeds; i++) Card.Add(bouts, a, b, from + i, 1, jets);
            var lines = new string[bouts.Count];
            System.Threading.Tasks.Parallel.For(0, bouts.Count, i => lines[i] = One(bouts[i], i, terrain));
            File.WriteAllText(file, "fight,side,jet,tjet,n,t,lock,d,tail,nose,heat,speed,tspeed,alt,flares,used,time,off0,off5,end\n" + string.Concat(lines));
        }
        /// <summary>ARENA_TRACE=FILE: every SAM missile four times a second as well.</summary>
        static readonly TextWriter Trace = Environment.GetEnvironmentVariable("ARENA_TRACE") is { } f ? new StreamWriter(f) { AutoFlush = true } : null;

        static string One(Bout b, int at, Terrain terrain)
        {
            var w = Flier.Build(b, terrain);
            var shots = new Dictionary<int, Shot>(); var n = new int[2];
            float Off(Shot s) { var me = w.Aircraft[s.Side]; var t = w.Aircraft[1 - s.Side]; return (SimMath.Angle(t.Forward, me.Position - t.Position) - SimMath.Angle(me.Forward, t.Position - me.Position)) * SimMath.Rad2Deg; }
            while (w.State == MatchState.Running && w.Time < Flier.Longest)
            {
                w.Tick(SimConfig.Dt);
                foreach (var m in w.Missiles)
                {
                    if (shots.ContainsKey(m.Id)) continue;
                    if (m.ShooterId == SamSites.ShooterId)
                    {
                        var v = w.Get(m.TargetId); // a site's: side is the one it is NOT after, n is 0
                        shots[m.Id] = new Shot { Id = m.Id, Side = 1 - v.Team, Lock = m.Lock, D = Vector3.Distance(m.Position, v.Position), Heat = v.Heat, TSpeed = v.Speed, Alt = v.Position.Y, T0 = w.Time, Jet = -1, TJet = (int)v.Type, Flares = v.Flares, Off5 = 0 };
                        continue;
                    }
                    if (w.Get(m.ShooterId) is not { } me) continue;
                    var t = w.Get(m.TargetId); int side = me.Team; Vector3 to = t.Position - me.Position;
                    var s = shots[m.Id] = new Shot { Id = m.Id, Side = side, Lock = m.Lock, D = to.Length(), Tail = SimMath.Angle(t.Forward, to) * 57.3f, Nose = SimMath.Angle(me.Forward, to) * 57.3f, Heat = t.Heat, Speed = me.Speed, TSpeed = t.Speed, Alt = me.Position.Y, T0 = w.Time, Jet = (int)me.Type, TJet = (int)t.Type, Flares = t.Flares, N = ++n[side] };
                    s.Off0 = Off(s);
                }
                foreach (var s in shots.Values)
                {
                    if (float.IsNaN(s.Off5) && w.Time >= s.T0 + 5f) s.Off5 = Off(s);
                    if (s.End != "flying") continue;
                    var m = w.Missiles.FirstOrDefault(x => x.Id == s.Id);
                    s.T1 = w.Time; s.Used = s.Flares - w.Aircraft[1 - s.Side].Flares;
                    if (m == null) s.End = w.Aircraft[1 - s.Side].Alive ? "missed" : "kill"; else if (m.Beaten) s.End = m.Track == TrackKind.Flare ? "flared" : "turned";
                }
                if (Trace != null && w.Ticks % 15 == 0)
                    foreach (var m in w.Missiles)
                        if (m.ShooterId == SamSites.ShooterId && w.Get(m.TargetId) is { Alive: true } v)
                            lock (Trace) Trace.WriteLine(FormattableString.Invariant($"{at},{m.Id},{w.Time:0.00},{m.Age:0.00},{m.Lock:0},{Vector3.Distance(m.Position, v.Position):0},{Math.Min(m.TimeToImpact(v), 99f):0.0},{m.Speed:0},{v.Flares},{v.LoadFactor:0.0},{v.Speed:0},{v.Heat:0.00},{MissileFlight.NeededG(m.Velocity, MissileFlight.Guidance(m.Def, m.Position, m.Velocity, v.Position, v.Velocity) - new Vector3(0, SimMath.G, 0)):0.0},{v.Position.Y:0},{(m.Homing(v.Id) ? 1 : 0)},{SimMath.Angle(v.Forward, m.Position - v.Position) * 57.3f:0},{v.Incoming?.Id ?? -1},{(v.Input.Flares ? 1 : 0)}"));
                w.Events.Clear();
            }
            return string.Concat(shots.Values.Select(s => FormattableString.Invariant($"{at},{(at % 2 == 0 ? s.Side : 1 - s.Side)},{s.Jet},{s.TJet},{s.N},{s.T0:0.0},{s.Lock:0},{s.D:0},{s.Tail:0},{s.Nose:0},{s.Heat:0.00},{s.Speed:0},{s.TSpeed:0},{s.Alt:0},{s.Flares},{s.Used},{s.T1 - s.T0:0.00},{s.Off0:0},{s.Off5:0},{s.End}\n")));
        }
    }
}
