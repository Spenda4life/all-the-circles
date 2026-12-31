using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Text;
using System.Threading.Tasks;
using AllTheCircles.Sim;
using AllTheCircles.Sim.Flight;
using AllTheCircles.Sim.Net;

/// <summary>Rule trials (branch balance-rules): the balance benchmark's fights under each line of a trials file, "name | key = value; key = value".</summary>
static class RulesRun
{
    static readonly CultureInfo C = CultureInfo.InvariantCulture;
    sealed class M { public int Winner; public float Pass = -1f, Length; public int[] Jet, Team; public StringBuilder G = new(), K = new(), T = new(); public int[,] By = new int[2, 2]; public int[] Turn = new int[3]; public float[] Spd = new float[2]; public int SpdN; public int HeadOn, GunK, MisK, SamK, Other, Launch; }

    public static int Run(string file, int n2, int n1, int first, string dir)
    {
        BotLevels.Default = Environment.GetEnvironmentVariable("LEVEL") is { } l ? int.Parse(l) : 2;
        Directory.CreateDirectory(dir);
        foreach (var line in File.ReadAllLines(file))
        {
            if (line.Trim().Length == 0 || line[0] == '#') continue;
            var p = line.Split('|', 2);
            string name = p[0].Trim();
            if (File.Exists($"{dir}/{name}.txt")) continue;
            Tuning.Reset(); RuleProbe.Reset();
            foreach (var kv in (p.Length > 1 ? p[1] : "").Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
            {
                int eq = kv.LastIndexOf('=');
                string k = kv[..eq].Trim(); float v = float.Parse(kv[(eq + 1)..], C);
                if (k.StartsWith("X.")) { if (!RuleProbe.Set(k[2..], v)) throw new Exception("no " + k); continue; }
                var t = Tuning.All.FirstOrDefault(t => t.Key == k) ?? throw new Exception("no " + k);
                t.Set(v);
                if (Math.Abs(t.Get() - v) > t.Step * 0.51f) throw new Exception($"{k} is {t.Get()}, asked {v}");
            }
            var clock = System.Diagnostics.Stopwatch.StartNew();
            var sb = new StringBuilder();
            foreach (var (size, n) in new[] { (2, n2), (1, n1) })
            {
                if (n == 0) continue;
                var ms = Fly(size, n, first);
                sb.AppendLine(Line(name, size, ms));
                File.WriteAllText($"{dir}/{name}.{size}.gains.csv", "fight,by,on,byjet,onjet,kind,over,t,range,byspd,onspd,alive,winner,sum,turns,all,from\n" + string.Concat(ms.Select(m => m.G)));
                File.WriteAllText($"{dir}/{name}.{size}.kills.csv", "fight,by,on,byjet,onjet,how,aspect,t,range\n" + string.Concat(ms.Select(m => m.K)));
                if (Environment.GetEnvironmentVariable("TURNS") != null) File.WriteAllText($"{dir}/{name}.{size}.turns.csv", "fight,r,q,t,kind,range,rr,qr,rv,qv,ry,qy,rover,qover,rburn,qburn,roff,qoff\n" + string.Concat(ms.Select(m => m.T)));
                File.WriteAllText($"{dir}/{name}.{size}.fights.csv", "winnerjet,pass,length\n" + string.Concat(ms.Select(m => string.Create(C, $"{(m.Winner < 0 ? -1 : m.Jet[Array.IndexOf(m.Team, m.Winner)])},{m.Pass:0.0},{m.Length:0.0}\n"))));
            }
            File.WriteAllText($"{dir}/{name}.txt", sb.ToString());
            Console.Write(sb); Console.Error.WriteLine($"  {clock.Elapsed.TotalSeconds:0} s");
        }
        return 0;
    }

    static string Line(string name, int size, M[] ms)
    {
        double Pc(double a, double b) => b == 0 ? double.NaN : 100 * a / b;
        var d = ms.Where(m => m.Winner >= 0).ToArray();
        int win = d.Count(m => m.Jet[Array.IndexOf(m.Team, m.Winner)] == 0);
        int two = ms.Sum(m => m.By[0, 0] + m.By[1, 0]), one = ms.Sum(m => m.By[0, 1] + m.By[1, 1]);
        int k = Math.Max(1, ms.Sum(m => m.GunK + m.MisK + m.SamK + m.Other));
        double ts = ms.Sum(m => (double)m.Turn.Sum());
        return string.Create(C, $"{name,-26} {size}v{size} win {Pc(win, d.Length),4:0.0} two {Pc(ms.Sum(m => m.By[0, 0]), two),4:0.0} ({two}) one {Pc(ms.Sum(m => m.By[0, 1]), one),4:0.0} ({one}) | draws {ms.Length - d.Length} len {ms.Select(m => m.Length).OrderBy(x => x).ElementAt(ms.Length / 2):0} kills% gun {Pc(ms.Sum(m => m.GunK), k):0} (nose {Pc(ms.Sum(m => m.HeadOn), k):0}) mis {Pc(ms.Sum(m => m.MisK), k):0} sam {Pc(ms.Sum(m => m.SamK), k):0} crash {Pc(ms.Sum(m => m.Other), k):0} | turning two {Pc(ms.Sum(m => m.Turn[2]), ts):0} one {Pc(ms.Sum(m => m.Turn[0]), ts):0} | m/s {ms.Average(m => m.Spd[0] / Math.Max(1, m.SpdN)):0}/{ms.Average(m => m.Spd[1] / Math.Max(1, m.SpdN)):0} shots {ms.Average(m => m.Launch):0.0}");
    }

    static M[] Fly(int size, int n, int first)
    {
        var seeds = new List<int>(n);
        for (int seed = first; seeds.Count < n; seed++)
        {
            var jets = MatchSetup.Jets(SimRun.GameStart(seed, size));
            int a = jets.Take(size).Count(j => j == AircraftType.RateJet), b = jets.Skip(size).Count(j => j == AircraftType.RateJet);
            if (a + b == size && a % size == 0) seeds.Add(seed);
        }
        var res = new M[n];
        Parallel.For(0, n, k => res[k] = Watch(MatchSetup.Create(SimRun.GameStart(seeds[k], size), Terrain.Shared), k));
        return res;
    }

    static float Yaw(Aircraft j) => Vector3.Cross(j.Velocity, j.Acceleration).Y / Math.Max(j.Velocity.LengthSquared(), 1f) * SimMath.Rad2Deg;

    static M Watch(World w, int fight)
    {
        var jets = w.Aircraft.ToArray();
        int Jet(Aircraft a) => a.Type == AircraftType.RateJet ? 0 : 1;
        var m = new M { Jet = jets.Select(Jet).ToArray(), Team = jets.Select(j => j.Team).ToArray() };
        var pairs = (from a in jets from b in jets where a.Team == 0 && b.Team == 1 select (Jets: new[] { a, b }, Position: new PositionGains())).ToArray();
        var closing = new bool[pairs.Length];
        int tick = 0;
        while (w.State == MatchState.Running)
        {
            w.Tick(SimConfig.Dt); tick++;
            float since = m.Pass < 0f ? -1f : w.Time - m.Pass;
            foreach (var e in w.Events)
            {
                if (e.Type == SimEventType.MissileLaunched && e.ActorId >= 0) m.Launch++;
                if (e.Type != SimEventType.Kill) continue;
                Aircraft by = e.ActorId < 0 ? null : w.Get(e.ActorId), on = w.Get(e.TargetId);
                if (by == null) { bool sam = e.Text.Contains(World.SamKill); if (sam) m.SamK++; else m.Other++; m.K.Append(C, $"{fight},-1,{on.Id},-1,{Jet(on)},{(sam ? "sam" : "crash")},0,{since:0.0},0\n"); continue; }
                float asp = SimMath.Angle(on.Forward, by.Position - on.Position) * SimMath.Rad2Deg; bool gun = e.Text.EndsWith("guns");
                if (gun) { m.GunK++; if (asp < 60f) m.HeadOn++; } else m.MisK++;
                m.K.Append(C, $"{fight},{by.Id},{on.Id},{Jet(by)},{Jet(on)},{(gun ? "gun" : "missile")},{asp:0},{since:0.0},{Vector3.Distance(by.Position, on.Position):0}\n");
            }
            w.Events.Clear();
            for (int k = 0; k < pairs.Length; k++)
            {
                var p = pairs[k].Jets;
                if (!p[0].Alive || !p[1].Alive) continue;
                var gap = p[1].Position - p[0].Position;
                bool now = Vector3.Dot(p[1].Velocity - p[0].Velocity, gap) < 0f;
                if (m.Pass < 0f && closing[k] && !now && gap.Length() < 2000f) m.Pass = w.Time;
                closing[k] = now;
                if (m.Pass < 0f) continue;
                if (tick % 15 == 0 && gap.Length() < 3000f)
                {
                    float a = Yaw(p[0]), b = Yaw(p[1]);
                    m.Turn[Math.Abs(a) < 4f || Math.Abs(b) < 4f ? 1 : a > 0f == b > 0f ? 2 : 0]++;
                    m.Spd[Jet(p[0])] += p[0].Velocity.Length(); m.Spd[Jet(p[1])] += p[1].Velocity.Length(); m.SpdN++;
                    if (Environment.GetEnvironmentVariable("TURNS") != null)
                    {
                        Aircraft r = Jet(p[0]) == 0 ? p[0] : p[1], q = r == p[0] ? p[1] : p[0];
                        float Rate(Aircraft j) => (j.Acceleration - Vector3.Dot(j.Acceleration, j.Forward) * j.Forward).Length() / Math.Max(j.Velocity.Length(), 1f) * SimMath.Rad2Deg;
                        m.T.Append(C, $"{fight},{r.Id},{q.Id},{w.Time - m.Pass:0.0},{(Math.Abs(a) < 4f || Math.Abs(b) < 4f ? 0 : a > 0f == b > 0f ? 1 : -1)},{gap.Length():0},{Rate(r):0.0},{Rate(q):0.0},{r.Velocity.Length():0},{q.Velocity.Length():0},{r.Position.Y:0},{q.Position.Y:0},{(r.Input.OverPull ? 1 : 0)},{(q.Input.OverPull ? 1 : 0)},{(r.Body.Burner ? 1 : 0)},{(q.Body.Burner ? 1 : 0)},{SimMath.Angle(r.Forward, q.Position - r.Position) * SimMath.Rad2Deg:0},{SimMath.Angle(q.Forward, r.Position - q.Position) * SimMath.Rad2Deg:0}\n");
                    }
                }
                int had = pairs[k].Position.Gains.Count;
                pairs[k].Position.Tick(w.Time, p);
                if (pairs[k].Position.Gains.Count == had) continue;
                var g = pairs[k].Position.Gains[^1];
                Aircraft by = p[g.Jet], on = p[1 - g.Jet];
                if (g.Kind != 0) m.By[Jet(by), g.Kind > 0 ? 0 : 1]++;
                m.G.Append(C, $"{fight},{by.Id},{on.Id},{Jet(by)},{Jet(on)},{g.Kind},{(g.Overturn ? 1 : 0)},{w.Time - m.Pass:0.0},{gap.Length():0},{by.Velocity.Length():0},{on.Velocity.Length():0},{jets.Count(j => j.Alive)},{on.Kills},{g.Sum},{g.Turns},{g.All},{g.From}\n");
            }
        }
        m.Winner = w.Winner; m.Length = w.Time;
        return m;
    }
}
