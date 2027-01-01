using System;
using System.Linq;
using System.Numerics;
using AllTheCircles.Gens.P12;
using Foresight = AllTheCircles.Gens.P12.Foresight;
using Ghost = AllTheCircles.Gens.P12.Ghost;
using AllTheCircles.Sim;
using AllTheCircles.Sim.Flight;

namespace AllTheCircles.Arena
{
    /// <summary>How well a pilot's picture of its own jet (Ghost) matches the jet: each move flown for real and in the head from the same random starts.</summary>
    static class GhostCheck
    {
        sealed class Mover : IPilot
        {
            public Foresight.Move Move; public Aircraft Foe; public Cfg C = new Cfg();
            public void Think(World w, Aircraft me, float dt, ref ControlInput input)
            {
                input = new ControlInput();
                Cfg.Now = C;
                Vector3 f = SimMath.SafeNormalize(me.Velocity, me.Forward);
                Foresight.Direct(Move, me.Position, me.Velocity, f, me.Speed, me.BestTurnSpeed, me.LoadFactor, Foe.Position, Foe.Velocity, Foe.Acceleration, Foe.Position - me.Position, C, me.Body.Fbw.MaxG,
                    out Vector3 want, out bool pull, out float g, out bool burner);
                float maxG = g < 0f ? Math.Max(1.2f, Gens.P12.Autopilot.LiftG(me, Gens.P12.BotBrain.EnergyAlpha(me))) : g;
                Gens.P12.Autopilot.Steer(me, pull ? SimMath.SafeNormalize(want + f * 0.3f, want) : want, ref input, maxG, false);
                input.HoldTurn = Gens.P12.BotBrain.Gates;
                Gens.P12.Autopilot.HoldSpeed(me, burner ? 1000f : me.BestTurnSpeed * 1.05f, ref input, burner);
            }
        }

        public static void Run(int starts)
        {
            var c = new Cfg();
            Console.WriteLine("jet     move        after s: off by m (of flown)  path off deg   speed off m/s (signed)");
            foreach (var type in new[] { AircraftType.RateJet, AircraftType.RadiusJet })
                foreach (Foresight.Move mv in Enum.GetValues(typeof(Foresight.Move)))
                {
                    var off = new double[3]; var turn = new double[3]; var sp = new double[3]; var tr = new double[3];
                    for (int s = 0; s < starts; s++)
                    {
                        var r = new SimRandom(s * 77 + 5);
                        var w = new World(1);
                        var foe = w.Spawn(AircraftType.RateJet, 1, new Vector3(r.Range(-1500, 1500), 5000 + r.Range(-800, 800), r.Range(-1500, 1500)), SimMath.Yaw(SimMath.Forward, r.Range(-3, 3)), 200f, null);
                        foe.Frozen = true;
                        var me = w.Spawn(type, 0, new Vector3(0, 5000, 0), SimMath.Yaw(SimMath.Forward, r.Range(-3, 3)), r.Range(130, 330), new Mover { Move = (Foresight.Move)r.Range(0f, 18f), Foe = foe });
                        for (int i = 0; i < 90; i++) w.Tick(SimConfig.Dt);
                        ((Mover)me.Pilot).Move = mv;
                        var g = new Ghost(me, true); var f = new Ghost(foe, false);
                        f.V = foe.Velocity; Vector3 from = me.Position;
                        for (int k = 0; k < 3; k++)
                        {
                            for (int i = 0; i < 60; i++) w.Tick(SimConfig.Dt);
                            for (int i = 0; i < (int)MathF.Round(1f / c.PlanStep); i++) Foresight.Test(ref g, f, mv, c, c.PlanStep);
                            off[k] += Vector3.Distance(g.P, me.Position); turn[k] += SimMath.Angle(g.V, me.Velocity) * SimMath.Rad2Deg; sp[k] += g.Speed - me.Speed;
                            tr[k] += Vector3.Distance(from, me.Position);
                        }
                    }
                    Console.WriteLine($"{(type == 0 ? "rate" : "radius"),-7} {mv,-10} " + string.Join("  ", off.Select((x, k) => $"{x / starts,4:0}/{tr[k] / starts,-4:0}")) + "    " + string.Join(" ", turn.Select(x => $"{x / starts,4:0}")) + "    " + string.Join(" ", sp.Select(x => $"{x / starts,5:0}")));
                }
        }
    }
}
