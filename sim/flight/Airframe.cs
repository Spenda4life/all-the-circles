namespace AllTheCircles.Sim.Flight
{
    /// <summary>
    /// What a jet physically is. Turn rate, top speed, climb and stall are never set directly: they follow from these.
    /// SI units, angles in radians. The default is a light fictional fighter: ordinary aerodynamics, but a wing loading of
    /// about 170 kg/m² (a real fighter is 350 or more), so it turns tightly at moderate speed.
    /// </summary>
    public sealed class Airframe
    {
        public string Name = "Light fighter";

        // Mass and size
        public float EmptyMass = 7600f, MaxFuel = 2400f; // kg
        public float WingArea = 52f, Span = 11.5f, Chord = 5.2f;
        public float Length = 15f, Height = 3f; // m: with Span, the shape a gun round has to pass through (World.StepBullets)
        public float RollInertia = 14000f, PitchInertia = 75000f, YawInertia = 86000f; // kg m²

        // Lift and drag
        public float LiftSlope = 3.6f;       // CL per radian
        public float StallAngle = 0.47f;     // the lift curve breaks here (27°)
        public float ZeroLiftDrag = 0.016f;
        public float InducedDrag = 0.21f;    // CD = CD0 + this * CL²
        public float WaveDrag = 0.012f;      // added through the sound barrier
        public float SideSlope = 0.9f;       // side force per radian of sideslip
        public float SideDrag = 0.5f;        // per radian² of sideslip

        // Stability and damping (moment coefficients)
        public float PitchStability = -0.25f, PitchDamping = -4.5f;
        public float YawStability = 0.14f, YawDamping = -1.0f;
        public float RollFromSlip = -0.06f, RollDamping = -0.35f;

        // Control surfaces: moment coefficient per radian, and what the actuators can do
        public float ElevatorPower = 0.85f, AileronPower = 0.24f, RudderPower = 0.09f;
        public float SurfaceLimit = 0.45f, SurfaceRate = 2.1f; // rad, rad/s

        // Engine
        public float DryThrust = 62000f, BurnerThrust = 138000f; // N at sea level
        public float SpoolTime = 0.9f;                            // s
        public float DryFuelFlow = 1.5f, BurnerFuelFlow = 8.5f;   // kg/s at full dry and full burner
        /// <summary>Heat a seeker sees from the burner on top of full dry power (1 = full dry from dead astern): a bigger plume is brighter.</summary>
        public float BurnerHeat = 3f;

        /// <summary>A separate copy to change (the harness's jet variants); the shared default stays as it is.</summary>
        public Airframe Clone() => (Airframe)MemberwiseClone();
    }

    /// <summary>The shared jet the flight test flies and the dev menu edits. Tests make their own.</summary>
    public static class FlightDefaults
    {
        public static readonly Airframe Frame = new Airframe();
        public static readonly FlyByWire Fbw = new FlyByWire();
    }

    /// <summary>What the flight computer will ask of the airframe. These shape the feel, not the physics.</summary>
    public sealed class FlyByWire
    {
        public float MaxG = 9f, MinG = -3f;
        public float MaxAlpha = 0.42f, MinAlpha = -0.17f; // rad: short of the stall
        public float RollRate = 4.9f;       // rad/s at full stick
        public float PitchSharpness = 5.5f; // 1/s: how eagerly alpha follows the stick
        public float RateSharpness = 14f;   // 1/s: inner loop
        public float PitchBrakeShare = 0.5f; // of the elevator's full pitch acceleration that a change of alpha plans to stop with
        public float RollSharpness = 9f;
        public float SlipSharpness = 3.2f;  // 1/s: how quickly sideslip follows the yaw request, on a critically damped curve
        public float StickExpo = 1.6f;      // 1 = linear, higher = finer near the centre
        public float StickSmoothing = 0.045f; // s

        // Pseudo-yaw (the shoulder buttons)
        public float SlipLimit = 0.16f;     // rad of sideslip at a full hold, at low speed
        public float SlipRampUp = 0.5f, SlipRampDown = 0.3f; // s from none to full and back
        public float SlipReferenceSpeed = 150f; // above this the limit shrinks with dynamic pressure
        public float SlipCorrectionRate = 0.3f; // rad/s: the fastest the nose swings to take out stray sideslip
        public float RudderShare = 0.6f;    // of full rudder that roll coordination may plan on using
        public float MinRollAccel = 1.5f;   // rad/s²: rolls always start at least this briskly
        public float MinCoupledRoll = 0.7f; // rad/s: the roll rate kept however hard the jet is pitching
        public float CouplingShare = 0.6f;  // of full rudder that rolling while pulling may use up (inertia coupling)
        public float YawFadeQ = 500f;       // Pa: below this the sideslip loop fades out (fully on at twice this)

        // Assists
        public float LevelStrength = 1.2f;  // 1/s; 0 holds whatever bank you leave
        public float LevelMaxBank = 0.75f;  // rad: banks steeper than this are yours to keep
        public float CruiseThrottle = 0.36f; // of dry thrust, with both triggers released

        /// <summary>A separate copy to change (the harness's jet variants); the shared default stays as it is.</summary>
        public FlyByWire Clone() => (FlyByWire)MemberwiseClone();
    }
}
