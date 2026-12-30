using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using AllTheCircles.Sim;
using AllTheCircles.Sim.Flight;

namespace AllTheCircles.Arena
{
    /// <summary>
    /// "salvo A B ...": how many of 100 jets die to 1 to 4 missiles, 3.5 s apart, from ahead or dead astern, by range and lock.
    /// The entrants fly it, and two scripted pilots: "flares" only holds the button, "turn" also turns hard across the missile
    /// and takes the limiter off for the last 2 s. The shooter is a marker that keeps its place and never fires a gun.
    /// </summary>
    static class Salvo
    {
        sealed class Script : IPilot
        {
            public bool Turns; private float _side;
            public void Think(World w, Aircraft me, float dt, ref ControlInput input)
            {
                input.Throttle = 0.6f;
                var m = w.Missiles.Where(x => x.Alive && x.Homing(me.Id)).OrderBy(x => x.TimeToImpact(me)).FirstOrDefault();
                Vector3 want = SimMath.SafeNormalize(SimMath.Flat(me.Velocity), SimMath.Forward);
                if (m != null && w.Time > 1f) // a second to see it
                {
                    float t = m.TimeToImpact(me);
                    input.Flares = t < 4f && me.Flares > 0;
                    if (Turns && t < 4f)
                    {
                        Vector3 from = SimMath.SafeNormalize(SimMath.Flat(m.Position - me.Position), me.Forward);
                        if (_side == 0f) _side = Vector3.Dot(SimMath.Yaw(from, MathF.PI * 0.5f), me.Forward) >= 0f ? 1f : -1f;
                        want = SimMath.Yaw(want, _side * 1.4f); // keeps turning
                        input.OverPull = t < 2f;
                    }
                }
                Autopilot.Steer(me, want, ref input, 9f);
            }
        }

        public static void Run(List<Entrant> all, int seeds, int from, Terrain terrain)
        {
            var who = all.Select(e => (e.ToString(), (Func<int, IPilot>)(s => e.Make(s)))).ToList();
            who.Add(("flares, straight on", s => new Script()));
            who.Add(("flares and hard turn", s => new Script { Turns = true }));
            foreach (var (name, make) in who)
                foreach (var jet in new[] { AircraftType.RateJet, AircraftType.RadiusJet })
                {
                    Console.WriteLine($"{name}, {(jet == AircraftType.RateJet ? "rate" : "radius")} jet: killed of 100 by 1 / 2 / 3 / 4 missiles");
                    foreach (bool ahead in new[] { true, false })
                        foreach (float d in new[] { 800f, 1500f, 3000f, 4500f })
                        {
                            var cells = new List<string>();
                            foreach (float l in new[] { 35f, 75f, 150f })
                            {
                                var n = new int[4];
                                System.Threading.Tasks.Parallel.For(0, 4 * seeds, i => { if (Dies(make, jet, ahead, d, l, i / seeds + 1, from + i % seeds)) System.Threading.Interlocked.Increment(ref n[i / seeds]); });
                                cells.Add($"lock {l,3:0}: " + string.Join(" ", n.Select(x => $"{100f * x / seeds,3:0}")));
                            }
                            Console.WriteLine($"   {(ahead ? "ahead " : "astern")} {d,5:0} m   {string.Join("   ", cells)}");
                        }
                }
        }

        static bool Dies(Func<int, IPilot> make, AircraftType jet, bool ahead, float d, float strength, int missiles, int seed)
        {
            var w = new World(seed); var dice = new SimRandom(seed);
            float speed = dice.Range(170f, 230f), high = dice.Range(2500f, 4500f), off = dice.Range(-0.25f, 0.25f);
            Vector3 way = SimMath.Yaw(SimMath.Forward, ahead ? off : MathF.PI + off), at = new Vector3(0, high, 0);
            var me = w.Spawn(jet, 1, at, SimMath.Forward, speed, make(seed));
            var them = w.Spawn(AircraftType.RadiusJet, 0, at + way * d, -way, speed, null);
            them.Frozen = true;
            void Fly(float s) { for (float t = 0f; t < s && me.Alive; t += SimConfig.Dt) w.Tick(SimConfig.Dt); }
            for (int i = 0; i < missiles && me.Alive; i++)
            {
                // Every missile comes from the same side and range as the first, however the jet has turned since.
                them.Position = them.PrevPosition = me.Position + way * d;
                w.Missiles.Add(new Missile
                {
                    Id = 901 + i, Def = WeaponDefs.Missile, ShooterId = them.Id, Team = 0, TargetId = me.Id, TrackId = me.Id, Track = TrackKind.Aircraft,
                    Position = them.Position, PrevPosition = them.Position, Velocity = -way * speed, Mass = WeaponDefs.Missile.LaunchMass, Lock = strength,
                });
                Fly(3.5f);
            }
            Fly(20f);
            return !me.Alive;
        }
    }
}
