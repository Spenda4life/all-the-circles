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

    /// <summary>What the coefficients share at one <see cref="AeroState"/> whatever its rates and surfaces: a step asks for it once, not for each.</summary>
    public readonly struct AeroPoint
    {
        public readonly float SinAlpha, SinBeta, Lift;
        public readonly float Clb, Clp, AileronPower, Cma, Cmq, Cmde, ElevatorPower, Cnb, Cnr, Cndr;

        public AeroPoint(Airframe f, in AeroState s)
        {
            SinAlpha = MathF.Sin(s.Alpha);
            SinBeta = MathF.Sin(s.Beta);
            Lift = f.Lift.Lift(s.Alpha, s.Attached);
            float t = Derivative.Steps(s.Alpha);
            Clb = f.Clb.Along(t); Clp = f.Clp.Along(t); AileronPower = f.Clda.Along(t) * Airframe.Left(f.StallAileron, s.Stall);
            Cma = f.Cma.Along(t); Cmq = f.Cmq.Along(t); Cmde = f.Cmde.Along(t); ElevatorPower = Cmde * Airframe.Left(f.StallElevator, s.Stall);
            Cnb = f.Cnb.Along(t); Cnr = f.Cnr.Along(t); Cndr = f.Cndr.Along(t);
        }
    }

    /// <summary>
    /// The aerodynamics of a jet, all of it: three force and three moment coefficients, each a sum of its static, rate and
    /// control terms. <see cref="FlightBody"/> multiplies them by dynamic pressure, wing area and span or chord. The flight
    /// computer solves the same three moments for its surfaces, so whatever is changed here it knows about.
    /// </summary>
    public sealed partial class Airframe
    {
        /// <summary>Lift, across the flow. The plot (<see cref="Lift"/>) in steady flight, more or less than it while the flow catches up.</summary>
        public float CL(in AeroState s) => CL(s, Lift.Lift(s.Alpha, s.Attached));
        // The flight's own calls hand over what the coefficients share, worked out once for the step.
        internal float CL(in AeroState s, float lift) => lift + CLq * s.Q + CLde * s.Elevator;

        /// <summary>Drag, along the flow.</summary>
        public float CD(in AeroState s) => CD(s, MathF.Sin(s.Alpha));
        internal float CD(in AeroState s, float sinAlpha) =>
            CD0 + s.StoresDrag + Wave(s.Mach) + FastTurnDrag * FastTurn(s.Alpha, s.Attached) * MachFourth(s.Mach) + FastPull(s) + LiftDrag(s.Alpha, s.Attached, sinAlpha) + CDb2 * s.Beta * s.Beta + BrakeArea / WingArea * s.Brake;

        /// <summary>Side force, across the flow along the wings: + to the right.</summary>
        public float CY(in AeroState s) => CY(s, new AeroPoint(this, s));
        internal float CY(in AeroState s, in AeroPoint at) => CYb * at.SinBeta + CYp * s.P + CYr * s.R + CYda * s.Aileron + CYdr * s.Rudder;

        /// <summary>Roll: + to the right.</summary>
        public float Cl(in AeroState s) => Cl(s, new AeroPoint(this, s));
        internal float Cl(in AeroState s, in AeroPoint at) =>
            at.Clb * at.SinBeta * Left(0f, s.Stall) + at.Clp * s.P + Clr * s.R
            + at.AileronPower * s.Aileron + Cldr * s.Rudder;

        /// <summary>Pitch: + nose up.</summary>
        public float Cm(in AeroState s) => Cm(s, new AeroPoint(this, s));
        internal float Cm(in AeroState s, in AeroPoint at) =>
            Cm0 + at.Cma * at.SinAlpha + at.Cmq * s.Q + at.ElevatorPower * s.Elevator;

        /// <summary>Yaw: + nose right.</summary>
        public float Cn(in AeroState s) => Cn(s, new AeroPoint(this, s));
        internal float Cn(in AeroState s, in AeroPoint at) =>
            at.Cnb * at.SinBeta + Cnp * s.P + at.Cnr * s.R + Cnda * s.Aileron + at.Cndr * s.Rudder;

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

        /// <summary>The share of a surface's power left in the wake of a wing that has let go this far (0 to 1): <paramref name="all"/> when all of it has.</summary>
        internal static float Left(float all, float stall) => 1f + (all - 1f) * stall;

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
        public float LiftDrag(float alpha, float attached) => LiftDrag(alpha, attached, MathF.Sin(alpha));
        private float LiftDrag(float alpha, float attached, float sin)
        {
            float k = LiftCurve.AttachedLift(attached), edge = LeadingEdgeSeparation(alpha);
            float cl = k * Lift.Slope * alpha;
            float parabola = InducedDrag * cl * cl;
            float square = edge == 0f ? parabola : Math.Max(parabola, Math.Abs(cl * MathF.Tan(Math.Min(Math.Abs(alpha), 1.2f))));
            return SimMath.Lerp(parabola, square, SuctionLost * edge) + (1f - k) * (1f - k) * SeparatedDrag * sin * sin;
        }

        /// <summary>
        /// CL² of the attached flow, what the drag of a fast turn grows with. The air over a wing that lifts hard goes past
        /// the speed of sound long before the jet does, and the shock costs drag, so a hard pull is dear at speed and a slow
        /// one is not (docs/decisions.md).
        /// </summary>
        internal float FastTurn(float alpha, float attached)
        {
            float cl = LiftCurve.AttachedLift(attached) * Lift.Slope * alpha;
            return cl * cl;
        }
        internal static float MachFourth(float mach) { float m = Math.Min(mach, 1f); m *= m; return m * m; }
        private float FastPull(in AeroState s)
        {
            if (TransonicLift == 0f || s.Mach < 0.8f) return 0f;
            float cl = LiftCurve.AttachedLift(s.Attached) * Lift.Slope * s.Alpha;
            return TransonicLift * Transonic(s.Mach) * cl * cl;
        }
        /// <summary>0 to 1 from Mach 0.8 to 1.1.</summary>
        internal static float Transonic(float mach) { float t = SimMath.Clamp01((mach - 0.8f) / 0.3f); return t * t * (3f - 2f * t); }

        private float Wave(float mach) =>
            WaveDrag * SimMath.Clamp01((mach - WaveFrom) / WaveOver) * (1f - 0.35f * SimMath.Clamp01((mach - 1.15f) / 0.8f));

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
