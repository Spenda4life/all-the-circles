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
    /// Defence (Michael, 2026-12-30: more basic fighter maneuvers). Good bots rarely get behind each other, so a whole match says little about
    /// what one does with an enemy on its tail. Here it starts there, as pilots train it: the "perch", an enemy 1,500 to 9,000 ft behind, 10 to
    /// 45 deg off the tail, its nose on. <see cref="Run"/> counts how long the one in front lives and whether it gets out of it, and how.
    /// ARENA_PERCH (see Card.Add) makes "vs" and "tune" fly the same starts; ARENA_PERCH_ARMS=guns takes the missiles off both.
    /// </summary>
    static class Chased
    {
        public static readonly string Seat = Environment.GetEnvironmentVariable("ARENA_PERCH") is { Length: > 0 } s ? s : null;
        private static readonly bool GunsOnly = Environment.GetEnvironmentVariable("ARENA_PERCH_ARMS") == "guns";
        public static readonly (string Name, float From, float To)[] Ranges = { ("close (450-900 m)", 450f, 900f), ("middle (900-1,800 m)", 900f, 1800f), ("far (1,800-2,750 m)", 1800f, 2750f) };

        public static int Band(int seed) => (int)((uint)seed % 3);

        public static World Start(Bout b, Terrain terrain)
        {
            var spot = StartSpots.Of(b.Seed);
            var w = World.CreateMatch(new[] { (AircraftType)b.J0 }, new[] { (AircraftType)b.J1 }, b.Seed, terrain.At(spot), spot.Heading);
            var r = new SimRandom(b.Seed * 31 + 7);
            for (int i = 0; i < 4; i++) r.NextUInt();
            var band = Ranges[Band(b.Seed)];
            float range = r.Range(band.From, band.To), tail = r.Range(10f, 45f) * SimMath.Deg2Rad * (r.Value() < 0.5f ? -1f : 1f), way = r.Range(-MathF.PI, MathF.PI), up = r.Range(-0.1f, 0.1f);
            float room = r.Range(1800f, 5000f), fastFront = r.Range(0.9f, 1.4f), fastBack = r.Range(1f, 1.5f);
            Vector3 heading = SimMath.Yaw(SimMath.Forward, way);
            Vector3 back = SimMath.SafeNormalize(SimMath.Yaw(-heading, tail) + new Vector3(0f, up, 0f), -heading);
            float ground = 0f;
            for (float d = -3000f; d <= 5000f; d += 250f) ground = Math.Max(ground, w.Surface(heading * d));
            var front = new Vector3(0f, ground + room, 0f);
            int def = b.Front - 1;
            for (int team = 0; team < 2; team++)
            {
                var a = w.Aircraft[team];
                a.Body.Reset(team == def ? front : front + back * range, team == def ? heading : -back, a.BestTurnSpeed * (team == def ? fastFront : fastBack));
                a.UpdateStores();
                a.PrevPosition = a.Position; a.PrevRotation = a.Rotation; a.Clearance = a.Position.Y - w.Surface(a.Position);
                if (GunsOnly) a.Missiles = 0;
            }
            Sensors.Update(w);
            return w;
        }

        /// <summary>What happened to the one in front.</summary>
        private sealed class Tale
        {
            public bool Won, Lost, HitGround, MidAir, BySam, ByGun, ByMissile, KillGun, KillMissile;
            public float Ended;
            public float Died = float.MaxValue;     // s
            public float Neutral = float.MaxValue;  // s until nobody was behind it for 3 s on end
            public float Offensive = float.MaxValue; // s until it was itself behind them for 2 s on end
            public int Overshoots;                  // times the one behind slid past its wing line inside 1 km
            public float Def, Off, Near;            // s
            public float Slow;                      // s under 100 kt
            public float Speed;                     // x best turn speed, mean over the first 20 s
        }

        private static Tale Fly(Bout b, Terrain terrain)
        {
            var w = Flier.Build(b, terrain);
            int d = b.Front - 1;
            var t = new Tale(); float free = 0f, on = 0f, sum = 0f; int n = 0; bool aft = true;
            while (w.State == MatchState.Running && w.Time < Flier.Longest)
            {
                w.Tick(SimConfig.Dt);
                Aircraft me = w.Aircraft[d], foe = w.Aircraft[1 - d];
                foreach (var e in w.Events)
                {
                    if (e.Type != SimEventType.Kill) continue;
                    bool mine = e.TargetId == me.Id;
                    if (mine && t.Died == float.MaxValue) t.Died = w.Time;
                    if (e.ActorId >= 0) { bool gun = e.Text.EndsWith("guns"); if (mine) { t.ByGun |= gun; t.ByMissile |= !gun; } else { t.KillGun |= gun; t.KillMissile |= !gun; } }
                    else if (e.Text.Contains("collided with")) t.MidAir = true;
                    else if (mine) { if (me.DeathCause == World.SamKill) t.BySam = true; else t.HitGround = true; }
                }
                w.Events.Clear();
                if (!me.Alive || !foe.Alive) continue;
                if (me.Speed < 51.4f) t.Slow += SimConfig.Dt;
                if (w.Time < 20f) { sum += me.Speed / me.BestTurnSpeed; n++; }
                Vector3 to = foe.Position - me.Position; float far = to.Length();
                int at = Advantage.Of(me, foe);
                free = at < 0 ? 0f : free + SimConfig.Dt; on = at > 0 ? on + SimConfig.Dt : 0f;
                if (free > 3f && t.Neutral == float.MaxValue) t.Neutral = w.Time - 3f;
                if (on > 2f && t.Offensive == float.MaxValue) t.Offensive = w.Time - 2f;
                // Past the wing line going forward, the two flying roughly the same way: an overshoot, not a head-on pass.
                float along = Vector3.Dot(to, SimMath.SafeNormalize(me.Velocity, me.Forward));
                if (along > 30f) { if (aft && far < 1000f && SimMath.Angle(me.Velocity, foe.Velocity) < 1.4f) t.Overshoots++; aft = false; } else if (along < -30f) aft = true;
                if (far > Advantage.Near) continue;
                t.Near += SimConfig.Dt; if (at > 0) t.Off += SimConfig.Dt; else if (at < 0) t.Def += SimConfig.Dt;
            }
            t.Ended = w.Time; t.Won = w.Winner == d; t.Lost = w.Winner == 1 - d; t.Speed = n > 0 ? sum / n : 0f;
            return t;
        }

        /// <summary>The fights in which the one in front turned it round best, as paths to draw: FILE gets a line ten times a second for each jet.</summary>
        public static void Paths(Entrant a, Entrant b, int seeds, int from, string jets, string file, Terrain terrain)
        {
            var bouts = new List<Bout>();
            for (int i = 0; i < seeds; i++) { int k = bouts.Count; Card.Add(bouts, a, b, from + i, 1, jets); for (int j = k; j < bouts.Count; j++) { var x = bouts[j]; x.Front = 1 + (j - k) % 2; bouts[j] = x; } }
            var tales = new Tale[bouts.Count];
            System.Threading.Tasks.Parallel.For(0, bouts.Count, i => tales[i] = Fly(bouts[i], terrain));
            var good = Enumerable.Range(0, bouts.Count).Where(i => tales[i].Won && tales[i].KillGun && tales[i].Overshoots > 0 && tales[i].Offensive < 60f).OrderBy(i => tales[i].Ended).ToList();
            Console.WriteLine($"{good.Count} of {bouts.Count}: overshoot, then behind them, then a gun kill");
            foreach (var i in good.Take(12)) Console.WriteLine($"   seed {bouts[i].Seed} front {bouts[i].Front} jets {bouts[i].J0}{bouts[i].J1}: neutral {tales[i].Neutral:0.0} s, behind them {tales[i].Offensive:0.0} s, over {tales[i].Ended:0.0} s, overshoots {tales[i].Overshoots}, {Ranges[Band(bouts[i].Seed)].Name}");
            if (Environment.GetEnvironmentVariable("PERCH_LOST") == "1") good = Enumerable.Range(0, bouts.Count).Where(i => tales[i].Lost && tales[i].Died < 25f).ToList(); // the other way about: how it dies
            if (good.Count == 0 || file == null) return;
            foreach (var i in good.Take(8))
            {
                var o = new List<string> { "t,who,x,y,z,ux,uy,uz,fx,fy,fz,speed,best,g,gun,health,move,ground" };
                var w = Flier.Build(bouts[i], terrain); int d = bouts[i].Front - 1;
                while (w.State == MatchState.Running)
                {
                    w.Tick(SimConfig.Dt);
                    if (w.Ticks % (SimConfig.TickRate / 10) == 0)
                        for (int k = 0; k < 2; k++)
                        {
                            var j = w.Aircraft[k == 0 ? d : 1 - d];
                            string mv = j.Pilot is AllTheCircles.Gens.P12.BotBrain p && w.Time - p.FlownAt < 0.05f ? p.Flown.ToString() : "";
                            o.Add(FormattableString.Invariant($"{w.Time:0.00},{k},{j.Position.X:0.0},{j.Position.Y:0.0},{j.Position.Z:0.0},{j.Up.X:0.000},{j.Up.Y:0.000},{j.Up.Z:0.000},{j.Forward.X:0.000},{j.Forward.Y:0.000},{j.Forward.Z:0.000},{j.Speed:0.0},{j.BestTurnSpeed:0.0},{j.LoadFactor:0.0},{(j.Input.FireGun ? 1 : 0)},{j.Health:0},{mv},{w.Surface(j.Position):0}"));
                        }
                    w.Events.Clear();
                }
                File.WriteAllLines($"{file}-{bouts[i].Seed}-{bouts[i].Front}.csv", o);
            }
        }

        public static void Run(Entrant a, Entrant b, int seeds, int from, string jets, string csv, Terrain terrain, int threads)
        {
            var bouts = new List<Bout>();
            for (int i = 0; i < seeds; i++)
            {
                int k = bouts.Count;
                Card.Add(bouts, a, b, from + i, 1, jets);
                for (int j = k; j < bouts.Count; j++) { var x = bouts[j]; x.Front = 1 + (j - k) % 2; bouts[j] = x; }
            }
            var tales = new Tale[bouts.Count]; int next = 0;
            var ts = Enumerable.Range(0, threads > 0 ? threads : Environment.ProcessorCount).Select(_ => new System.Threading.Thread(() => { for (int i; (i = System.Threading.Interlocked.Increment(ref next) - 1) < bouts.Count;) tales[i] = Fly(bouts[i], terrain); })).ToList();
            ts.ForEach(t => t.Start()); ts.ForEach(t => t.Join());
            Console.WriteLine($"{a.Name} with {b.Name} behind it{(GunsOnly ? ", guns only" : "")}, {bouts.Count} fights");
            Console.WriteLine("                          n  wins       lives: 15 s  30 s  60 s | gets out  (after)  gets behind  overshoots | lost by gun missile ground mid-air SAM | won by gun missile | def:off  speed  under 100 kt");
            void Line(string name, IEnumerable<int> which)
            {
                var x = which.Select(i => tales[i]).ToList(); if (x.Count == 0) return;
                double P(Func<Tale, bool> of) => 100.0 * x.Count(of) / x.Count;
                double win = x.Average(t => t.Won ? 1.0 : t.Lost ? 0.0 : 0.5), err = 196 * Math.Sqrt(win * (1 - win) / x.Count);
                var outs = x.Where(t => t.Neutral < 1e6f).Select(t => t.Neutral).OrderBy(t => t).ToList();
                double near = Math.Max(x.Sum(t => t.Near), 1f);
                Console.WriteLine($"   {name,-20} {x.Count,4}  {100 * win,4:0.0} ±{err,-4:0.0}        {P(t => t.Died > 15f),4:0}  {P(t => t.Died > 30f),4:0}  {P(t => t.Died > 60f),4:0} |  {P(t => t.Neutral < 1e6f),4:0}   {(outs.Count > 0 ? outs[outs.Count / 2] : 0),4:0} s     {P(t => t.Offensive < 1e6f),4:0}       {x.Average(t => t.Overshoots),5:0.00}   |        {P(t => t.ByGun),4:0}   {P(t => t.ByMissile),4:0}  {P(t => t.HitGround),4:0}   {P(t => t.MidAir),4:0}  {P(t => t.BySam),4:0} |     {P(t => t.KillGun),4:0}   {P(t => t.KillMissile),4:0}  | {100 * x.Sum(t => t.Def) / near:0}:{100 * x.Sum(t => t.Off) / near:0}  {x.Average(t => t.Speed):0.00}  in {P(t => t.Slow > 3f):0} of 100");
                if (csv != null) File.AppendAllText(csv, FormattableString.Invariant($"{a.Name.Replace(',', ' ')},{b.Name.Replace(',', ' ')},{(GunsOnly ? "guns" : "all")},{name.Replace(',', ' ')},{x.Count},{100 * win:0.0},{P(t => t.Died > 30f):0.0},{P(t => t.Neutral < 1e6f):0.0},{P(t => t.Offensive < 1e6f):0.0}\n"));
            }
            var all = Enumerable.Range(0, bouts.Count).ToList();
            Line("all", all);
            for (int k = 0; k < 3; k++) { int band = k; Line(Ranges[k].Name, all.Where(i => Band(bouts[i].Seed) == band)); }
            foreach (var (name, mine, theirs) in new[] { ("rate v rate", 0, 0), ("radius v radius", 1, 1), ("rate v radius", 0, 1), ("radius v rate", 1, 0) })
                Line(name, all.Where(i => (i % 2 == 0 ? bouts[i].J0 : bouts[i].J1) == mine && (i % 2 == 0 ? bouts[i].J1 : bouts[i].J0) == theirs));
        }
    }
}
