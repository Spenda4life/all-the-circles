using System;

namespace AllTheCircles.Sim.Flight
{
    /// <summary>What the six coefficients depend on: the air, how much of the wing's flow is attached, the rates and the surfaces.</summary>
    public struct AeroState
    {
        public float Alpha, Beta, Mach;   // rad, rad
        public float Attached;            // share of the wing with attached flow, 1 to 0
        public float Stall;               // 0..1: how far the wing has let go (the stall proper, not the first separation)
        public float P, Q, R;             // pb/2V, qc/2V, rb/2V: + rolls right, pitches up, yaws right
        public float Aileron, Elevator, Rudder; // rad
        public float Brake;               // 0..1, the speed brake
        public float StoresDrag;
    }

    /// <summary>
    /// The aerodynamics of a jet, all of it: three force and three moment coefficients, each a sum of its static, rate and
    /// control terms. <see cref="FlightBody"/> multiplies them by dynamic pressure, wing area and span or chord. The flight
    /// computer solves the same three moments for its surfaces, so whatever is changed here it knows about.
    /// </summary>
    public sealed partial class Airframe
    {
        /// <summary>Lift, across the flow. The plot (<see cref="Lift"/>) in steady flight, more or less than it while the flow catches up.</summary>
        public float CL(in AeroState s) => Lift.Lift(s.Alpha, s.Attached) + CLq * s.Q + CLde * s.Elevator;

        /// <summary>Drag, along the flow.</summary>
        public float CD(in AeroState s) =>
            CD0 + s.StoresDrag + Wave(s.Mach) + LiftDrag(s.Alpha, s.Attached) + CDb2 * s.Beta * s.Beta + BrakeArea / WingArea * s.Brake;

        /// <summary>Side force, across the flow along the wings: + to the right.</summary>
        public float CY(in AeroState s) => CYb * MathF.Sin(s.Beta) + CYp * s.P + CYr * s.R + CYda * s.Aileron + CYdr * s.Rudder;

        /// <summary>Roll: + to the right.</summary>
        public float Cl(in AeroState s) =>
            Clb.At(s.Alpha) * MathF.Sin(s.Beta) * Left(0f, s.Stall) + Clp.At(s.Alpha) * s.P + Clr * s.R
            + AileronPower(s.Alpha, s.Stall) * s.Aileron + Cldr * s.Rudder;

        /// <summary>Pitch: + nose up.</summary>
        public float Cm(in AeroState s) =>
            Cm0 + Cma.At(s.Alpha) * MathF.Sin(s.Alpha) + Cmq.At(s.Alpha) * s.Q + ElevatorPower(s.Alpha, s.Stall) * s.Elevator;

        /// <summary>Yaw: + nose right.</summary>
        public float Cn(in AeroState s) =>
            Cnb.At(s.Alpha) * MathF.Sin(s.Beta) + Cnp * s.P + Cnr.At(s.Alpha) * s.R + Cnda * s.Aileron + Cndr.At(s.Alpha) * s.Rudder;

        /// <summary>The curves by their textbook names, in the order the F1 menu shows them.</summary>
        public static readonly string[] CurveNames = { "Cma", "Cmq", "Cmde", "Clb", "Clp", "Clda", "Cnb", "Cnr", "Cndr" };

        public Derivative Curve(string name) => name switch
        {
            "Cma" => Cma, "Cmq" => Cmq, "Cmde" => Cmde,
            "Clb" => Clb, "Clp" => Clp, "Clda" => Clda,
            "Cnb" => Cnb, "Cnr" => Cnr, "Cndr" => Cndr,
            _ => throw new ArgumentException(name),
        };

        // ------------------------------------------------------------------ their parts

        /// <summary><see cref="Clda"/> and <see cref="Cmde"/> at this angle of attack, in the wake of a wing that has let go this far (0 to 1).</summary>
        public float AileronPower(float alpha, float stall) => Clda.At(alpha) * Left(StallAileron, stall);
        public float ElevatorPower(float alpha, float stall) => Cmde.At(alpha) * Left(StallElevator, stall);

        private static float Left(float all, float stall) => 1f + (all - 1f) * stall;

        /// <summary>0..1: how far the flow has come off the leading edge (smoothstep).</summary>
        public float LeadingEdgeSeparation(float alpha)
        {
            float t = SimMath.Clamp01((Math.Abs(alpha) - LeadingEdgeStart) / Math.Max(LeadingEdgeFull - LeadingEdgeStart, 0.01f));
            return t * t * (3f - 2f * t);
        }

        /// <summary>
        /// Drag due to lift. The attached part of the wing's: the parabola, going toward CL tan(alpha), the force square to the
        /// wing, as the leading edge loses its suction. The separated part's: a flat plate's
        /// when all of it has gone, and little at first, when the separation is still a thin strip along the trailing edge.
        /// </summary>
        public float LiftDrag(float alpha, float attached)
        {
            float k = LiftCurve.AttachedLift(attached), sin = MathF.Sin(alpha);
            float cl = k * Lift.Slope * alpha;
            float parabola = InducedDrag * cl * cl;
            float square = Math.Max(parabola, Math.Abs(cl * MathF.Tan(Math.Min(Math.Abs(alpha), 1.2f))));
            return SimMath.Lerp(parabola, square, SuctionLost * LeadingEdgeSeparation(alpha)) + (1f - k) * (1f - k) * SeparatedDrag * sin * sin;
        }

        private float Wave(float mach) =>
            WaveDrag * SimMath.Clamp01((mach - 0.88f) / 0.25f) * (1f - 0.35f * SimMath.Clamp01((mach - 1.15f) / 0.8f));

        /// <summary>
        /// rad: about the angle of attack that makes the lift coefficient <paramref name="cl"/> in steady flight (with the clean
        /// drag's small share of the g). More than the wing can make gives an angle past the critical one: the flight
        /// computer's limits cut it.
        /// </summary>
        public float AngleFor(float cl)
        {
            float want = Math.Abs(cl), a = want / (Lift.Slope + CD0);
            for (int i = 0; i < 2; i++)
            {
                a = Math.Min(a, 1f);
                float now = Lift.Steady(a) + CD0 * a;
                if (now < 1e-4f) return 0f;
                a *= want / now;
            }
            return MathF.Sign(cl) * Math.Min(a, MathF.PI * 0.5f);
        }
    }
}
