using System;
using System.Numerics;
using AllTheCircles.Sim;
using AllTheCircles.Sim.Flight;

namespace AllTheCircles.Arena
{
    /// <summary>One 1v1 as numbers, to see what the bots do: for each jet speed (x best turn speed), height over the ground (m), nose off the other (deg), g, missiles and flares left, health.</summary>
    static class Trace
    {
        public static void Fly(Bout b, Terrain terrain, float every)
        {
            var w = Flier.Build(b, terrain);
            float next = 0f;
            Console.WriteLine($"seed {b.Seed}: {b.T0.Name} v {b.T1.Name}");
            Console.WriteLine("   time     d close dHeight dEnergy |  spd  agl  off    g  lock heat m fl  hp |  spd  agl  off    g  lock heat m fl  hp");
            while (w.State == MatchState.Running && w.Time < Flier.Longest)
            {
                w.Tick(SimConfig.Dt);
                Aircraft p = w.Aircraft[0], q = w.Aircraft[1];
                foreach (var e in w.Events) if (e.Type == SimEventType.MissileLaunched || e.Type == SimEventType.Kill) Console.WriteLine($"  {w.Time,5:0.0}  {e.Type} by {e.ActorId} {e.Text}");
                w.Events.Clear();
                if (w.Time < next) continue;
                Vector3 to = q.Position - p.Position; float d = to.Length();
                if (d > 9000f) { next = w.Time + 5f; continue; }
                next = w.Time + every;
                string One(Aircraft a, Vector3 way) => $"{a.Speed / a.BestTurnSpeed,5:0.00}{a.Clearance,5:0}{SimMath.Angle(a.Forward, way) * SimMath.Rad2Deg,5:0}{a.LoadFactor,5:0.0}{a.Lock,6:0}{a.Heat,5:0.0} {a.Missiles}{a.Flares,4}{a.Health,4:0}";
                Console.WriteLine($"  {w.Time,5:0.0} {d,5:0} {Vector3.Dot(p.Velocity - q.Velocity, to / d),5:0} {p.Altitude - q.Altitude,7:0} {p.EnergyHeight - q.EnergyHeight,7:0} |{One(p, to)} |{One(q, -to)}");
            }
            Console.WriteLine($"  won by {w.Winner} at {w.Time:0} s: {string.Join(", ", Array.ConvertAll(w.Aircraft.ToArray(), a => a.DeathCause ?? "alive"))}");
        }
    }
}
