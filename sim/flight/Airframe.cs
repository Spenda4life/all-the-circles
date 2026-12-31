using System;

namespace AllTheCircles.Sim.Flight
{
    /// <summary>
    /// What a jet physically is. Turn rate, top speed, climb and stall are never set directly: they follow from these.
    /// SI units, angles in radians. The default is a light fictional fighter: ordinary aerodynamics, but a wing loading of
    /// about 170 kg/m² (a real fighter is 350 or more), so it turns tightly at moderate speed.
    /// </summary>
    public sealed partial class Airframe
    {
        // Mass and size
        /// <summary>kg without weapons. There is no fuel in the game (owner, 2026-12-21): this is the old empty jet plus the 1,500 kg it used to start a match with.</summary>
        public float EmptyMass = 9100f;
        public float WingArea = 52f, Span = 11.5f, Chord = 5.2f;
        public float Length = 15f, Height = 3f; // m: with Span, the shape a gun round has to pass through (World.StepBullets)
        public float RollInertia = 14000f, PitchInertia = 75000f, YawInertia = 86000f; // kg m²

        // ------------------------------------------------------------------ the six aerodynamic coefficients (AeroCoefficients.cs)
        // Named as in the textbooks: Cma is Cm per radian of angle of attack (sin alpha), b is sideslip, p q r are the roll,
        // pitch and yaw rates made dimensionless (pb/2V, qc/2V, rb/2V), da de dr the aileron, elevator and rudder in radians.
        // Signs: + rolls right, + pitches up, + yaws right, for the moments, the rates and what each surface does. b is + with
        // the jet sliding to its right (air from the right). The nine main ones are polynomials in angle of attack
        // (<see cref="Derivative"/>; owner, 2026-12-29); a plain number is a flat one. The rest are one number each, and one at 0
        // is one the jets have never had: ready to be set.

        /// <summary>CL against angle of attack. The critical angle, the buffet and the stall are read off it.</summary>
        public LiftCurve Lift = new LiftCurve();
        public float CLq = 0f, CLde = 0f;

        public float CD0 = 0.016f;
        public float InducedDrag = 0.21f;    // K: drag due to lift = this * CL², while the leading edge keeps its suction
        public float WaveDrag = 0.012f;      // added through the sound barrier
        public float FastTurnDrag = 0f;      // more drag due to lift with speed: this * CL² * Mach⁴ (no more past Mach 1)
        public float WaveFrom = 0.88f, WaveOver = 0.25f; // Mach: where that starts, and over how much more it comes in
        /// <summary>Added to K (<see cref="InducedDrag"/>) by Mach 1.1, from Mach 0.8: a hard pull costs more near the speed of sound. 0: none (<see cref="RealJets"/> only).</summary>
        public float TransonicLift = 0f;
        public float CDb2 = 0.5f;            // per radian² of sideslip
        public float SeparatedDrag = 1.8f;   // a fully separated wing's: this times sin² alpha
        public float BrakeArea = 7f;         // m² of drag from the speed brake all the way out (PilotInput.Brake), the same for a big or a small wing

        public float CYb = -0.9f, CYp = 0f, CYr = 0f, CYda = 0f, CYdr = 0f;
        public Derivative Clb = -0.06f, Clp = -0.35f, Clda = 0.24f;                       // roll
        public float Clr = 0f, Cldr = 0f;
        public float Cm0 = 0f;                                                            // pitch: Cm0 + Cma sin(alpha)...
        public Derivative Cma = -0.25f, Cmq = -4.5f, Cmde = 0.85f;
        public Derivative Cnb = 0.14f, Cnr = -1.0f, Cndr = 0.12f;                         // yaw
        public float Cnp = 0f, Cnda = 0f;
        public float SurfaceLimit = 0.45f, SurfaceRate = 2.1f; // rad, rad/s: what the actuators can do

        /// <summary>rad/s: the tail's own actuator, where it is slower than the others; 0: as <see cref="SurfaceRate"/>.</summary>
        public float TailRate = 0f;
        public float ElevatorRate => TailRate > 0f ? TailRate : SurfaceRate;

        // ------------------------------------------------------------------ flow separation
        /// <summary>
        /// rad: where the flow starts to come off the wing's leading edge, and where all of it has (12°, 20°). It rolls up into
        /// a vortex that keeps the lift, but the leading edge loses its suction: the force tilts back from across the flow toward
        /// square to the wing (<see cref="SuctionLost"/> of the way), so drag due to lift grows from <see cref="InducedDrag"/> CL²
        /// toward CL tan(alpha). Over-pulling costs speed here, and the light buffet is this (issue #116).
        /// </summary>
        public float LeadingEdgeStart = 0.21f, LeadingEdgeFull = 0.349f;
        public float SuctionLost = 0.75f;
        /// <summary>
        /// The hysteresis. The flow leaves the wing bit by bit past the critical angle, as the plot sags; at <see cref="BreakAngle"/>
        /// (35°) what is left lets go by itself, over <see cref="BreakTime"/>: the stall. It comes back only when alpha and
        /// sideslip are under <see cref="ReattachAngle"/> (12°, so the jet flies on without a jolt), with the speed over
        /// <see cref="RecoverSpeed"/> x the 1 g stall speed or <see cref="LongestHang"/> gone by, and no sooner than
        /// <see cref="StallMinTime"/>. That wait is longer than a real wing's, and is what makes the quick, nose-low recovery.
        /// </summary>
        public float BreakAngle = 0.61f, ReattachAngle = 0.21f; // rad
        public float BreakTime = 0.2f;          // s
        public float RecoverSpeed = 1.3f;       // enough to fly, not to fight
        public float StallMinTime = 1.2f;       // s
        public float LongestHang = 3f;          // s: nose up on its burner a jet would otherwise hang for many, too slow to count as flying
        /// <summary>
        /// Chords the jet flies while the flow catches up with a change (Goman and Khrabrov's tau 1), and by how many a rising
        /// angle of attack puts separation off (tau 2). A real wing's are about 4. At 0 the flow follows the plot at once: any
        /// more gives a quick pull 5 to 10% more lift inside the alpha limit, which is balance.
        /// </summary>
        public float SeparationLag = 0f, SeparationDelay = 0f;

        // What separation does to the jet: the tail and ailerons sit in the wing's dead wake (this share of their power left once
        // the wing has let go), one wing lets go first (WingDrop, a roll) and the nose falls toward the ground (StallPitchBreak,
        // to StallDive). Nothing has to be done to get out: about two seconds after the wing drops the jet is nose low and
        // flying again (owner's ask, 2026-12-22).
        public float StallElevator = 0.1f, StallAileron = 0.3f;
        public float WingDrop = 0.095f;          // roll moment coefficient of the wing that goes first...
        public float WingDropTime = 0.5f;       // s: ...dying away over about this long
        public float StallPitchBreak = 0.4f;    // moment coefficient that drops the nose toward the ground...
        public float StallDive = 0.8f;          // rad (46°): ...until it is about this far below the horizon

        // Engine
        /// <summary>A real engine's table in place of the numbers below; null: those (<see cref="RealJets"/> only).</summary>
        public EngineMap Engine;
        public float DryThrust = 62000f, BurnerThrust = 138000f; // N at sea level
        public float SpoolTime = 0.9f;                            // s
        /// <summary>
        /// Shares of the dry thrust and of what the burner adds that the engine makes standing still; both grow with the Mach
        /// number to all of it at <see cref="RamMach"/> (ram recovery). The burner gains much more from ram air than the dry
        /// engine does, so slow on the burner the jet has far less thrust to hold a hard turn with (issue #116), while a slow
        /// jet on dry power keeps most of its own.
        /// </summary>
        public float StaticDryShare = 0.7f, StaticBurnerShare = 0f, RamMach = 0.75f;
        /// <summary>
        /// What the burner adds on top while the wing flies clean, as a share of its full self at the peak, half of
        /// <see cref="RamMach"/>: holding it climbs and speeds up (owner, 2026-12-22). It fades from
        /// <see cref="BoostFadeAlpha"/> to nothing at <see cref="LeadingEdgeStart"/>, so a hard turn costs what it did.
        /// </summary>
        public float BurnerBoost = 0.75f;
        public float BoostFadeAlpha = 0.105f; // rad (6°)

        /// <summary>A separate copy to change (the harness's jet variants); this one stays as it is.</summary>
        public Airframe Clone()
        {
            var f = (Airframe)MemberwiseClone();
            f.Lift = Lift.Clone();
            f.Clb = Clb.Clone(); f.Clp = Clp.Clone(); f.Clda = Clda.Clone();
            f.Cma = Cma.Clone(); f.Cmq = Cmq.Clone(); f.Cmde = Cmde.Clone();
            f.Cnb = Cnb.Clone(); f.Cnr = Cnr.Clone(); f.Cndr = Cndr.Clone();
            return f;
        }
    }

    /// <summary>The base jet (<see cref="AircraftType.Base"/>): what the harness's variants and the tests start from. The game's two jets don't use it (<see cref="JetAero"/>).</summary>
    public static class FlightDefaults
    {
        public static readonly Airframe Frame = new Airframe();
        public static readonly FlyByWire Fbw = new FlyByWire();
    }

    /// <summary>What the flight computer will ask of the airframe. These shape the feel, not the physics.</summary>
    public sealed class FlyByWire
    {
        public float MaxG = 9f, MinG = -3f;
        /// <summary>The one normal pull (owner, 2026-12-30): how deep a full stick or the pull key goes, as a share of this jet's own
        /// critical angle (<see cref="LiftCurve.CriticalAngle"/>), so it follows the lift plot. See <see cref="FlightBody.PullLimit"/>.</summary>
        public float PullShare = 1f;
        /// <summary>rad: the edge of the wing's useful lift, short of the stall. With the limiter off the pull gets here as quickly as
        /// ever and only creeps on past it; the buffet, the horn and the vapour are set by it. The normal pull stops at <see cref="PullShare"/>.</summary>
        public float MaxAlpha = 0.42f;
        public float MinAlpha = -0.17f; // rad
        /// <summary>
        /// rad: past this angle of attack the g limit falls, 0.322 g a degree and from 5.4° further on 1.322 (the F-16's limiter,
        /// NASA TP-1538), so a slow jet can't have both. 0: no such limiter.
        /// </summary>
        public float GAlphaFrom = 0f;
        public float GLimitAt(float alpha)
        {
            float past = Math.Max(alpha - GAlphaFrom, 0f) * SimMath.Rad2Deg;
            return MaxG - 0.322f * Math.Min(past, 5.4f) - 1.322f * Math.Max(past - 5.4f, 0f);
        }
        /// <summary>rad: the deepest pull that is worth holding. A jet whose limit lies deeper has the rest for a shot or a dodge:
        /// it swings the nose but costs far more speed than it turns the path. The best turn speed and the bots go by this one.</summary>
        public float WorkAlpha = 0.42f;
        /// <summary>rad: with the limiter off, the stall horn starts this early, short of the alpha limit, and runs faster to the stall (21°).</summary>
        public float StallWarnAlpha = 0.367f;
        /// <summary>rad: the alpha limit with the limiter off (<see cref="PilotInput.OverPull"/>), deep past the stall (70°).</summary>
        public float OverAlpha = 1.22f;
        /// <summary>The g limit with the limiter off, times <see cref="MaxG"/>: fast, a held pull trades speed for a harder turn
        /// (owner, 2026-12-22). Only as far as the wing gives it short of the stall, at <see cref="MaxAlpha"/>.</summary>
        public float OverG = 1.5f;
        public float RollRate = 4.9f;       // rad/s at full stick
        /// <summary>rad/s (7.5°/s): how fast a full pull still moves the nose once past the alpha limit with the limiter off, so there is time to feel the buffet and let go.</summary>
        public float PastLimitRate = 0.13f;
        public float PitchSharpness = 5.5f; // 1/s: how eagerly alpha follows the stick
        public float RateSharpness = 14f;   // 1/s: inner loop
        public float PitchBrakeShare = 0.5f; // of the elevator's full pitch acceleration that a change of alpha plans to stop with
        /// <summary>
        /// rad/s²: the pitch acceleration a full elevator must be able to make for the nose to answer at its full sharpness
        /// (<see cref="PitchSharpness"/>, <see cref="RateSharpness"/>). Slower than that both fall with it, down to
        /// <see cref="SlowSharpness"/> of themselves, so the nose doesn't bounce when the tail is weak. 0: as sharp at any speed.
        /// </summary>
        public float SharpFrom = 0f, SlowSharpness = 0.35f;
        public float RollSharpness = 9f;
        public float SlipSharpness = 3.2f;  // 1/s: how hard stray sideslip is steered out (times 1.5, up to SlipCorrectionRate)
        /// <summary>1: the flight computer goes on flying a stalled jet, with whatever power the tail and ailerons have left. 0: the stick moves them directly.</summary>
        public float StallControl = 1f;
        public float StickExpo = 1.6f;      // 1 = linear, higher = finer near the centre
        public float StickSmoothing = 0.045f; // s

        // Coordination: there is no yaw input, so the sideslip loop always steers to zero
        public float SlipCorrectionRate = 0.3f; // rad/s: the fastest the nose swings to take out stray sideslip
        public float YawBrakeShare = 0.5f;  // of the rudder's full yaw acceleration that taking out sideslip plans to stop with
        public float RudderShare = 0.75f;   // of full rudder that starting and stopping rolls may use, with the steady load
        public float MinRollAccel = 1.5f;   // rad/s²: rolls always start at least this briskly
        public float MinCoupledRoll = 0.7f; // rad/s: the roll rate kept however hard the jet is pitching
        public float CouplingShare = 0.65f; // of full rudder a steady roll may load (yaw damping and inertia coupling)
        public float MinRollPull = 0.3f;    // share of the pull kept while it gives way to a roll the rudder can't coordinate
        public float YawFadeQ = 500f;       // Pa: below this the sideslip loop fades out (fully on at twice this)

        // Assists
        public float LevelStrength = 1.2f;  // 1/s; 0 holds whatever bank you leave
        public float LevelMaxBank = 0.75f;  // rad: banks steeper than this are yours to keep
        public float CruiseThrottle = 0.36f; // of dry thrust, with both triggers released

        /// <summary>A separate copy to change (the harness's jet variants); the shared default stays as it is.</summary>
        public FlyByWire Clone() => (FlyByWire)MemberwiseClone();
    }
}
