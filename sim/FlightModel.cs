using System;
using System.Numerics;

namespace AllTheCircles.Sim
{
    /// <summary>
    /// Arcade energy-based flight model. Not aerodynamics: a handful of rules that reproduce
    /// the things BFM is built on.
    ///  - The velocity vector is always along the nose (no angle of attack, no sideslip).
    ///  - Climbing trades speed for height and diving trades it back (dv/dt = -g·sinγ), so total energy is conserved.
    ///  - Turn rate peaks at corner speed. Below it, the plane runs out of lift (rate ∝ v²),
    ///    so a jet that has spent its speed turns slower AND wider: it is there to be gunned.
    ///    Above it, the rate falls off gently, so arriving fast buys more turning before you run out of speed.
    ///  - Pulling hard bleeds speed (∝ load²). Nobody can hold a full pull at corner speed, burner or not.
    ///  - The engine cruises, burns or brakes. Each uses fuel, and an empty jet glides.
    ///  - Below stall speed the nose falls toward the ground.
    /// </summary>
    public static class FlightModel
    {
        /// <summary>Best available pitch rate (rad/s) at a given speed.</summary>
        public static float MaxTurnRate(AircraftDef def, float speed)
        {
            float wc = def.MaxTurnRate * SimMath.Deg2Rad;
            float corner = Math.Max(def.CornerSpeed, 1f);
            if (speed <= 0f) return 0f;
            float below = speed / corner;
            return speed < corner ? wc * below * below : wc * MathF.Pow(corner / speed, SimConfig.FastTurnLoss);
        }

        /// <summary>
        /// Thrust available (engines fade above the service ceiling, and stop without fuel). The burner is for straight lines:
        /// its extra push fades to nothing in a hard pull, so it can't hold up a turn.
        /// </summary>
        public static float Thrust(Aircraft a, float pull = 0f)
        {
            if (a.Fuel <= 0f || a.Engine == EngineState.Brake) return 0f;
            float altFactor = SimMath.Clamp(1f - (a.Position.Y - SimConfig.ServiceCeiling) / 4000f, 0.15f, 1f);
            float extra = a.Engine == EngineState.Burner ? (a.Def.BurnerThrust - a.Def.CruiseThrust) * (1f - SimMath.Clamp01(pull)) : 0f;
            return (a.Def.CruiseThrust + extra) * altFactor;
        }

        /// <summary>
        /// Drag that settles at the engine state's top speed. Above cruise without the burner it is gentle,
        /// so speed earned by height or burner lasts long enough to fight with.
        /// </summary>
        public static float Drag(AircraftDef d, EngineState e, float v)
        {
            float drag = d.DragK(e) * v * v;
            if (e == EngineState.Burner || v <= d.CruiseSpeed) return drag;
            return d.CruiseThrust + (drag - d.CruiseThrust) * SimConfig.CoastDrag;
        }

        public static void Step(Aircraft a, in ControlInput c, float dt)
        {
            AircraftDef d = a.Def;
            a.PrevPosition = a.Position;
            a.PrevRotation = a.Rotation;
            a.Engine = c.Engine == EngineState.Burner && a.Fuel <= 0f ? EngineState.Cruise : c.Engine;
            a.Fuel = Math.Max(0f, a.Fuel - (a.Engine == EngineState.Burner ? d.BurnerBurn : d.CruiseBurn) * dt);

            float v = a.Speed;
            float wMax = MaxTurnRate(d, v);
            float pitchCmd = SimMath.Clamp(c.Pitch, -1f, 1f);
            if (pitchCmd < 0) pitchCmd *= 0.5f; // negative G is weaker
            float pitchRate = pitchCmd * wMax;
            float yawRate = SimMath.Clamp(c.Yaw, -1f, 1f) * wMax * 0.15f;
            float rollAuthority = SimMath.Clamp(v / Math.Max(d.StallSpeed, 1f), 0.3f, 1f);
            float rollRate = SimMath.Clamp(c.Roll, -1f, 1f) * d.RollRate * SimMath.Deg2Rad * rollAuthority;

            // Body-frame rotation. Positive rotation about +X is nose DOWN and about +Z is roll LEFT,
            // so pitch-up and roll-right inputs are negated.
            Quaternion delta =
                Quaternion.CreateFromAxisAngle(SimMath.Right, -pitchRate * dt) *
                Quaternion.CreateFromAxisAngle(SimMath.Up, yawRate * dt) *
                Quaternion.CreateFromAxisAngle(SimMath.Forward, -rollRate * dt);
            a.Rotation = SimMath.RotateLocal(a.Rotation, delta);

            // Stall: the nose falls toward the ground.
            if (v < d.StallSpeed)
            {
                Vector3 f = a.Forward;
                Vector3 axis = Vector3.Cross(f, -SimMath.Up);
                if (axis.LengthSquared() > 1e-6f)
                {
                    float drop = 0.8f * (1f - v / d.StallSpeed);
                    a.Rotation = SimMath.RotateWorld(a.Rotation, Quaternion.CreateFromAxisAngle(Vector3.Normalize(axis), drop * dt));
                }
            }

            Vector3 fwd = a.Forward;
            float turn = Math.Abs(pitchRate) + Math.Abs(yawRate);
            a.TurnRate = turn;
            float n = turn * v / SimMath.G;
            a.LoadFactor = MathF.Sqrt(1f + n * n);

            // Speed: thrust - parasitic drag - induced bleed - gravity along the flight path.
            float wc = d.MaxTurnRate * SimMath.Deg2Rad;
            float ratio = v / Math.Max(d.CornerSpeed, 1f);
            float pull = wc > 1e-3f ? turn / wc * (ratio < 1f ? ratio : MathF.Pow(ratio, SimConfig.FastTurnLoss)) : 0f; // 1 = full pull
            float accel = Thrust(a, pull)
                          - Drag(d, a.Engine, v)
                          - (a.Engine == EngineState.Brake ? SimConfig.BrakeDrag : 0f)
                          - d.TurnBleed * pull * pull
                          - SimMath.G * fwd.Y;
            float newV = Math.Max(0f, v + accel * dt);
            a.Speed = newV;

            // Trapezoidal position update keeps climbs/dives energy-consistent.
            a.Position += fwd * ((v + newV) * 0.5f * dt);
        }
    }
}
