using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using AllTheCircles.Gens.L1;
using AllTheCircles.Sim;
using AllTheCircles.Sim.Flight;

namespace AllTheCircles.Arena
{
    /// <summary>Fits how the look ahead pictures a roll and a pull (Ghost's numbers in L1) to jets flown for real from random starts in a turning fight.</summary>
    static class GhostFit
    {
        sealed class Mover : IPilot
        {
            public Foresight.Move Move; public Aircraft Foe; public Cfg C;
            public void Think(World w, Aircraft me, float dt, ref ControlInput input)
            {
                input = new ControlInput();
                Cfg.Now = C;
                Vector3 f = SimMath.SafeNormalize(me.Velocity, me.Forward);
                Foresight.Direct(Move, me.Position, me.Velocity, f, me.Speed, me.BestTurnSpeed, me.LoadFactor, Foe.Position, Foe.Velocity, Foe.Acceleration, Foe.Position - me.Position, C, me.Body.Fbw.MaxG,
                    out Vector3 want, out bool pull, out float g, out bool burner);
                float maxG = g < 0f ? Math.Max(1.2f, Gens.L1.Autopilot.LiftG(me, Gens.L1.BotBrain.EnergyAlpha(me))) : g;
                Gens.L1.Autopilot.Steer(me, pull ? SimMath.SafeNormalize(want + f * 0.3f, want) : want, ref input, maxG, false);
                Gens.L1.Autopilot.HoldSpeed(me, burner ? 1000f : me.BestTurnSpeed * 1.05f, ref input, burner);
            }
        }
        struct Case { public Ghost G, F; public Foresight.Move Mv; public Vector3[] V, N, P; public float[] A, L; }

        public static void Run(int starts)
        {
            var c = Entrant.Parse("L1@tuned/S11.txt").Set.Part(null).Fill(new Cfg());
            Cfg.Now = c;
            foreach (var type in new[] { AircraftType.RateJet, AircraftType.RadiusJet })
            {
                var cases = new List<Case>();
                foreach (Foresight.Move mv in Enum.GetValues(typeof(Foresight.Move)))
                {
                    if (mv > Foresight.Move.Keep) continue;
                    for (int s = 0; s < starts; s++)
                    {
                        var r = new SimRandom(s * 77 + 5 + (int)mv * 1000);
                        var w = new World(1);
                        var foe = w.Spawn(AircraftType.RateJet, 1, new Vector3(r.Range(-1000, 1000), 5000 + r.Range(-600, 600), r.Range(-1000, 1000)), SimMath.Yaw(SimMath.Forward, r.Range(-3, 3)), 200f, null);
                        foe.Frozen = true;
                        var me = w.Spawn(type, 0, new Vector3(0, 5000, 0), SimMath.Yaw(SimMath.Forward, r.Range(-3, 3)), r.Range(130, 300), new Mover { Move = (Foresight.Move)r.Range(0f, 18f), Foe = foe, C = c });
                        for (int i = 0; i < 90; i++) w.Tick(SimConfig.Dt);
                        ((Mover)me.Pilot).Move = mv;
                        var k = new Case { G = new Ghost(me, true), F = new Ghost(foe, false), Mv = mv, V = new Vector3[8], N = new Vector3[8], P = new Vector3[8], A = new float[8], L = new float[8] };
                        k.F.V = foe.Velocity;
                        for (int q = 0; q < 8; q++) { for (int i = 0; i < 15; i++) w.Tick(SimConfig.Dt); k.V[q] = me.Velocity; k.N[q] = me.Forward; k.P[q] = me.Position; k.A[q] = me.Body.Alpha; k.L[q] = me.Body.G; }
                        cases.Add(k);
                    }
                }
                double[] Off(float lag, int sub)
                {
                    var e = new double[12];
                    foreach (var k in cases)
                    {
                        var g = k.G; g.Lag = lag; var f = k.F;
                        for (int q = 0; q < 8; q++)
                        {
                            for (int u = 0; u < sub; u++) Foresight.Test(ref g, f, k.Mv, c, 0.25f / sub);
                            if (q is 1 or 3 or 5 or 7) { int o = q / 2; e[o] += SimMath.Angle(g.V, k.V[q]) * SimMath.Rad2Deg; e[4 + o] += SimMath.Angle(g.Nose, k.N[q]) * SimMath.Rad2Deg; e[8 + o] += Vector3.Distance(g.P, k.P[q]); }
                        }
                    }
                    return e.Select(x => x / cases.Count).ToArray();
                }
                string Show(double[] e) => "path deg " + string.Join(" ", e.Take(4).Select(x => $"{x:0.0}")) + "  nose deg " + string.Join(" ", e.Skip(4).Take(4).Select(x => $"{x:0.0}")) + "  place m " + string.Join(" ", e.Skip(8).Select(x => $"{x:0}")) + "   (after 0.5, 1, 1.5, 2 s)";
                Console.WriteLine($"{type}, P12's:            {Show(Off(0f, 1))}");
                var rnd = new Random(3);
                float[] best = { Ghost.RollK, Ghost.RollMost, Ghost.RollLag, Ghost.PullLag, Ghost.Mid }; double top = double.MaxValue;
                void Set(float[] x) { Ghost.RollK = x[0]; Ghost.RollMost = x[1]; Ghost.RollLag = x[2]; Ghost.PullLag = x[3]; Ghost.Mid = x[4]; }
                for (int t = 0; t < 250; t++)
                {
                    var x = best.Select((b, i) => t == 0 ? b : (float)(b * Math.Exp((rnd.NextDouble() - 0.5) * (t < 100 ? 1.2 : 0.4)))).ToArray();
                    x[4] = Math.Clamp(x[4], 0f, 2f);
                    Set(x);
                    double v = Off(1f, 1).Take(8).Sum();
                    if (v < top) { top = v; best = x; }
                }
                Set(best);
                foreach (var grp in cases.GroupBy(k => k.Mv))
                {
                    double up = 0, side = 0, abs = 0, al = 0, ld = 0, sp = 0; var errs = new List<double>();
                    foreach (var k in grp)
                    {
                        var g = k.G; g.Lag = 1f;
                        for (int q = 0; q < 8; q++) { Foresight.Test(ref g, k.F, k.Mv, c, 0.125f); }
                        Vector3 n = g.Nose; float a = SimMath.Angle(n, k.N[3]) * SimMath.Rad2Deg; abs += a; errs.Add(a);
                        up += Vector3.Dot(k.N[3] - n, g.U) * 57.3; side += Math.Abs(Vector3.Dot(k.N[3] - n, Vector3.Cross(g.U, g.F))) * 57.3;
                        al += (g.Alpha - k.A[3]) * 57.3; ld += g.Load - k.L[3]; sp += g.Speed - k.V[3].Length();
                    }
                    int m = grp.Count(); errs.Sort();
                    Console.WriteLine($"   {grp.Key,-9} nose off {abs / m,5:0.0} (median {errs[m / 2]:0.0}, 90% {errs[m * 9 / 10]:0.0})  real further round the pull by {up / m,5:0.0}  sideways {side / m,4:0.0}  ghost alpha more by {al / m,5:0.0}  g more by {ld / m,5:0.0} speed {sp / m,4:0}");
                }
                Console.WriteLine($"   fitted {string.Join(" ", best.Select(b => $"{b:0.000}"))}: {Show(Off(1f, 1))}\n   in half steps: {Show(Off(1f, 2))}, fifths {Show(Off(1f, 5))}");
            }
        }
    }
}
