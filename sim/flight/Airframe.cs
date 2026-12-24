namespace AllTheCircles.Sim.Flight
{
    /// <summary>
    /// What a jet physically is. Turn rate, top speed, climb and stall are never set directly: they follow from these.
    /// SI units, angles in radians. The default is a light fictional fighter: ordinary aerodynamics, but a wing loading of
    /// about 170 kg/m² (a real fighter is 350 or more), so it turns tightly at moderate speed.
    /// </summary>
    public sealed class Airframe
    {
        // Mass and size
        /// <summary>kg without weapons. There is no fuel in the game (owner, 2026-12-21): this is the old empty jet plus the 1,500 kg it used to start a match with.</summary>
        public float EmptyMass = 9100f;
        public float WingArea = 52f, Span = 11.5f, Chord = 5.2f;
        public float Length = 15f, Height = 3f; // m: with Span, the shape a gun round has to pass through (World.StepBullets)
        public float RollInertia = 14000f, PitchInertia = 75000f, YawInertia = 86000f; // kg m²

        // Lift and drag
        public float LiftSlope = 3.6f;       // CL per radian
        public float StallAngle = 0.47f;     // the lift curve breaks here (27°)
        public float ZeroLiftDrag = 0.016f;
        public float InducedDrag = 0.21f;    // CD = CD0 + this * CL²
        /// <summary>
        /// Past this angle the wing starts to lose its leading-edge suction: the force tilts back from across the flow toward
        /// square to the wing, and drag due to lift grows from <see cref="InducedDrag"/> CL² toward CL tan(alpha), all of it by
        /// <see cref="SuctionLossFull"/>. Over-pulling costs speed here, and the buffet starts with it (issue #116).
        /// </summary>
        public float SuctionLossStart = 0.21f, SuctionLossFull = 0.384f; // rad (12°, 22°)
        public float WaveDrag = 0.012f;      // added through the sound barrier
        public float BrakeArea = 7f;         // m² of drag from the speed brake all the way out (PilotInput.Brake), the same for a big or a small wing
        public float SideSlope = 0.9f;       // side force per radian of sideslip
        public float SideDrag = 0.5f;        // per radian² of sideslip

        // The stall (hysteresis): past StallAngle the flow separates and stays separated until alpha and sideslip are back
        // under RecoverAlpha (so the jet flies on without a jolt) with the speed over RecoverSpeed x the 1 g stall speed, and
        // no sooner than StallMinTime (the flow takes a while to come back). Separated, the wing makes StallLift of a flat
        // plate's lift, the tail and ailerons sit in its dead wake (StallElevator, StallAileron of their power), one wing lets
        // go at once (WingDrop, a roll) and the nose falls toward the ground (StallPitchBreak, to StallDive). Nothing has to
        // be done to get out: about two seconds after the wing drops the jet is nose low and flying again (owner's ask,
        // 2026-12-22).
        public float StallLift = 0.3f;          // share of the flat plate's lift while separated
        public float StallElevator = 0.1f, StallAileron = 0.3f; // share of their power left
        public float WingDrop = 0.06f;          // roll moment coefficient of the wing that goes first...
        public float WingDropTime = 0.5f;       // s: ...dying away over about this long
        public float StallPitchBreak = 0.4f;    // moment coefficient that drops the nose toward the ground...
        public float StallDive = 0.8f;          // rad (46°): ...until it is about this far below the horizon
        public float RecoverAlpha = 0.21f;      // rad (12°): the flow comes back under this, alpha and sideslip...
        public float RecoverSpeed = 1.3f;       // ...once faster than this x the 1 g stall speed: enough to fly, not to fight
        public float StallMinTime = 1f;       // s: and never sooner than this

        // Stability and damping (moment coefficients)
        public float PitchStability = -0.25f, PitchDamping = -4.5f;
        public float YawStability = 0.14f, YawDamping = -1.0f;
        public float RollFromSlip = -0.06f, RollDamping = -0.35f;

        // Control surfaces: moment coefficient per radian, and what the actuators can do
        public float ElevatorPower = 0.85f, AileronPower = 0.24f, RudderPower = 0.12f;
        public float SurfaceLimit = 0.45f, SurfaceRate = 2.1f; // rad, rad/s

        // Engine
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
        /// <see cref="BoostFadeAlpha"/> to nothing at <see cref="SuctionLossStart"/>, so a hard turn costs what it did.
        /// </summary>
        public float BurnerBoost = 0.75f;
        public float BoostFadeAlpha = 0.105f; // rad (6°)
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
        /// <summary>rad: with the limiter off, the stall horn starts this early, short of the alpha limit, and runs faster to the stall (21°).</summary>
        public float StallWarnAlpha = 0.367f;
        /// <summary>rad: the alpha limit with the limiter off (<see cref="PilotInput.OverPull"/>), deep past the stall (70°).</summary>
        public float OverAlpha = 1.22f;
        /// <summary>The g limit with the limiter off, times <see cref="MaxG"/>: fast, a held pull trades speed for a harder turn
        /// (owner, 2026-12-22). Only as far as the wing gives it short of the stall, at <see cref="MaxAlpha"/>.</summary>
        public float OverG = 1.5f;
        public float RollRate = 4.9f;       // rad/s at full stick
        public float PitchSharpness = 5.5f; // 1/s: how eagerly alpha follows the stick
        public float RateSharpness = 14f;   // 1/s: inner loop
        public float PitchBrakeShare = 0.5f; // of the elevator's full pitch acceleration that a change of alpha plans to stop with
        public float RollSharpness = 9f;
        public float SlipSharpness = 3.2f;  // 1/s: how hard stray sideslip is steered out (times 1.5, up to SlipCorrectionRate)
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
