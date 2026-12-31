using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Numerics;
using AllTheCircles.Sim;
using AllTheCircles.Sim.Flight;

namespace AllTheCircles.Arena
{
    /// <summary>
    /// How fights are won: a CSV line for every jet lost (weapon, where the shot came from, how long the winner had worked for it) and one for every fight.
    /// ARENA_RULES="Missile.ArmTime=2,Lock.Nose=0.02" changes the game's own numbers for the run (WeaponDefs by name), to try a rule.
    /// </summary>
    static class Kills
    {
        public static void Rules()
        {
            foreach (var p in (Environment.GetEnvironmentVariable("ARENA_RULES") ?? "").Split(',', StringSplitOptions.RemoveEmptyEntries))
            {
                var kv = p.Split('='); var path = kv[0].Trim().Split('.');
                float v = float.Parse(kv[1], System.Globalization.CultureInfo.InvariantCulture);
                if (path[0] == "Clock") { foreach (var x in new[] { SimConfig.SamFirst, SimConfig.SamEvery }) for (int i = 0; i < x.Length; i++) x[i] *= v; continue; } // Clock.X=0.5: the SAM sites come up twice as fast
                if (path[0] == "Sim") { (typeof(SimConfig).GetField(path[1]) ?? throw new ArgumentException(p)).SetValue(null, v); continue; }
                object on = (typeof(WeaponDefs).GetField(path[0]) ?? throw new ArgumentException(p)).GetValue(null);
                (on.GetType().GetField(path[1]) ?? throw new ArgumentException(p)).SetValue(on, v);
            }
        }

        /// <summary>One fight of the list Run flies (by its number there) as positions ten times a second, for pictures.</summary>
        public static void Path(Entrant a, Entrant b, int size, int from, string jets, int fight, string file, Terrain terrain)
        {
            var bouts = new List<Bout>();
            for (int i = 0; bouts.Count <= fight; i++) Card.Add(bouts, a, b, from + i, size, jets);
            var w = Flier.Build(bouts[fight], terrain); var s = new System.Text.StringBuilder("t,kind,id,team,jet,x,y,z,fx,fz,alive,lock,health,speed,gun,to\n");
            while (w.State == MatchState.Running && w.Time < Flier.Longest)
            {
                w.Tick(SimConfig.Dt); w.Events.Clear();
                if (w.Ticks % 6 != 0 && w.State == MatchState.Running) continue;
                foreach (var x in w.Aircraft) s.Append(FormattableString.Invariant($"{w.Time:0.00},jet,{x.Id},{x.Team},{x.Type},{x.Position.X:0},{x.Position.Y:0},{x.Position.Z:0},{x.Forward.X:0.000},{x.Forward.Z:0.000},{(x.Alive ? 1 : 0)},{x.Lock:0},{x.Health:0},{x.Speed:0},{(x.Input.FireGun ? 1 : 0)},{x.DeathCause}\n"));
                foreach (var m in w.Missiles) s.Append(FormattableString.Invariant($"{w.Time:0.00},missile,{m.Id},{m.Team},-,{m.Position.X:0},{m.Position.Y:0},{m.Position.Z:0},0,0,{(m.Beaten ? 0 : 1)},{m.Lock:0},0,{m.Speed:0},0,\n"));
                foreach (var f in w.Flares) if (w.Ticks % 12 == 0) s.Append(FormattableString.Invariant($"{w.Time:0.00},flare,{f.Id},0,-,{f.Position.X:0},{f.Position.Y:0},{f.Position.Z:0},0,0,1,0,0,0,0,\n"));
            }
            File.WriteAllText(file, s.ToString());
        }

        sealed class Launch { public float D, Tail, Lock, T, Work; public int Before; }

        public static void Run(Entrant a, Entrant b, int size, int seeds, int from, string jets, string file, Terrain terrain, int threads)
        {
            var bouts = new List<Bout>();
            for (int i = 0; i < seeds; i++) Card.Add(bouts, a, b, from + i, size, jets);
            if (a.Name == b.Name) bouts = bouts.Where((_, i) => i % 2 == 0).ToList(); // the same bot in both seats flies the same fight twice
            var lines = new string[bouts.Count]; int next = 0;
            var ts = Enumerable.Range(0, threads > 0 ? threads : Environment.ProcessorCount).Select(_ => new System.Threading.Thread(() =>
            { for (int i; (i = System.Threading.Interlocked.Increment(ref next) - 1) < bouts.Count;) lines[i] = One(bouts[i], i, terrain); })).ToList();
            ts.ForEach(t => t.Start()); ts.ForEach(t => t.Join());
            File.WriteAllText(file, "row,fight,seed,a_side,line,t,pass,victim,victim_jet,killer_jet,how,d,tail,lock,flight,work,missiles_before,nose_off,winner,def_share\n" + string.Concat(lines));
        }

        static string One(Bout bout, int at, Terrain terrain)
        {
            var w = Flier.Build(bout, terrain); int n = w.Aircraft.Count;
            var shots = new Dictionary<int, Launch>(); var fired = new int[2]; var s = new System.Text.StringBuilder();
            var work = new Dictionary<(int, int), float>(); // seconds a jet has been offensive on that enemy so far
            var gunAt = new Dictionary<(int, int), (float, float)>();
            float pass = -1f, last = float.MaxValue;
            string line = string.Concat(w.Aircraft.Where(x => x.Team == 0).Select(x => x.Type == AircraftType.RateJet ? 'R' : 'X')) + "v" + string.Concat(w.Aircraft.Where(x => x.Team == 1).Select(x => x.Type == AircraftType.RateJet ? 'R' : 'X'));
            float near = 0, off0 = 0, off1 = 0;
            float Deg(Vector3 p, Vector3 q) => SimMath.Angle(p, q) * SimMath.Rad2Deg;
            while (w.State == MatchState.Running && w.Time < Flier.Longest)
            {
                w.Tick(SimConfig.Dt);
                foreach (var m in w.Missiles)
                {
                    if (shots.ContainsKey(m.Id) || m.ShooterId == SamSites.ShooterId) continue;
                    var me = w.Get(m.ShooterId); var t = w.Get(m.TargetId); Vector3 to = t.Position - me.Position;
                    shots[m.Id] = new Launch { D = to.Length(), Tail = Deg(t.Forward, to), Lock = m.Lock, T = w.Time, Work = work.GetValueOrDefault((me.Id, t.Id)), Before = fired[me.Team]++ };
                }
                foreach (var e in w.Events)
                {
                    if (e.Type != SimEventType.Kill) continue;
                    var v = w.Get(e.TargetId); var k = e.ActorId >= 0 ? w.Get(e.ActorId) : null;
                    string how = k != null ? e.Text.EndsWith("guns") ? "gun" : "missile" : e.Text.Contains("collided") ? "midair" : v.DeathCause == World.SamKill ? "sam" : "ground";
                    float d = 0, tail = 0, lk = 0, fl = 0, wk = 0, nose = 0; int bef = 0;
                    if (k != null)
                    {
                        Vector3 to = v.Position - k.Position; d = to.Length(); tail = Deg(v.Forward, to); nose = Deg(k.Forward, to); wk = work.GetValueOrDefault((k.Id, v.Id));
                        if (how == "missile")
                        {
                            // the missile that burst on it this tick: the dead one nearest to it
                            var m = gone.Where(x => !x.Alive && x.TargetId == v.Id && x.ShooterId == k.Id).OrderBy(x => Vector3.Distance(x.Position, v.Position)).FirstOrDefault();
                            if (m != null && shots.TryGetValue(m.Id, out var l)) { d = l.D; tail = l.Tail; lk = l.Lock; fl = w.Time - l.T; wk = l.Work; bef = l.Before; }
                        }
                    }
                    s.Append(FormattableString.Invariant($"kill,{at},{bout.Seed},{at % 2},{line},{w.Time:0.0},{pass:0.0},{v.Team},{v.Type},{(k != null ? k.Type.ToString() : "-")},{how},{d:0},{tail:0},{lk:0},{fl:0.00},{wk:0.0},{bef},{nose:0},,\n"));
                }
                w.Events.Clear();
                gone.Clear(); foreach (var m in w.Missiles) if (m.ShooterId != SamSites.ShooterId) gone.Add(m);
                float dmin = float.MaxValue;
                foreach (var p in w.Aircraft) foreach (var q in w.Aircraft) if (p.Alive && q.Alive && p.Team < q.Team) dmin = Math.Min(dmin, Vector3.Distance(p.Position, q.Position));
                if (pass < 0f && last < 1500f && dmin > last) pass = w.Time;
                last = dmin;
                if (w.Ticks % 6 == 0)
                    foreach (var p in w.Aircraft) foreach (var q in w.Aircraft)
                        if (p.Alive && q.Alive && p.Team != q.Team && Vector3.DistanceSquared(p.Position, q.Position) < Advantage.Near * Advantage.Near)
                        {
                            near += 0.1f;
                            if (Advantage.Of(p, q) > 0) { work[(p.Id, q.Id)] = work.GetValueOrDefault((p.Id, q.Id)) + 6 * SimConfig.Dt; if (p.Team == 0) off0 += 0.2f; else off1 += 0.2f; }
                        }
            }
            s.Append(FormattableString.Invariant($"fight,{at},{bout.Seed},{at % 2},{line},{w.Time:0.0},{pass:0.0},,,,end,,,,,{fired[0] + fired[1]},,,{w.Winner},{(near > 0 ? (off0 + off1) / near : 0):0.000}\n"));
            return s.ToString();
        }
        [ThreadStatic] static List<Missile> _gone;
        static List<Missile> gone => _gone ??= new List<Missile>();
    }
}
