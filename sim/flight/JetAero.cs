namespace AllTheCircles.Sim.Flight
{
    /// <summary>
    /// The game's two jets, each complete: every number of its airframe, its aerodynamics, its engine and its flight computer is
    /// its own (owner, 2026-12-25), so changing one never moves the other. What each number means is in <see cref="Airframe"/>
    /// and <see cref="FlyByWire"/>; the F1 menu has the same numbers under each jet's own pages. They started as one airframe,
    /// so where the two agree nobody has tuned them apart yet.
    /// </summary>
    public static class JetAero
    {
        private static Derivative C(float at0, float at20, float at40, float at60) => new Derivative(at0, at20, at40, at60);

        // ------------------------------------------------------------------ the rate jet
        // Campaign branch only: the thrust cut that is being tried (Michael, 2026-12-30 22:17), until its size is picked.
        private static readonly float Trial = float.Parse(System.Environment.GetEnvironmentVariable("ARENA_THRUST") ?? "0.8", System.Globalization.CultureInfo.InvariantCulture);

        /// <summary>Small wing, big engine, 10.5 g: sweeps the nose round fastest on a wide circle. Wins two-circle fights.</summary>
        public static Airframe RateJet() => new Airframe
        {
            // Lift, CL: the plot against angle of attack, whose peak is the critical angle
            Lift = new LiftCurve
            {
                Slope = 3.6f, SeparatedLift = 0.315f,
                // 12, 16, 18, 20, 22, 24, 26, 28, 30, 35, 40 and 50 degrees
                Points = new[] { 0.7537f, 1.0032f, 1.1247f, 1.2378f, 1.3275f, 1.3680f, 1.3202f, 1.2008f, 1.0866f, 1.0095f, 1.0370f, 1.0341f },
            },
            CLq = 0f, CLde = 0f,
            // Mass and size (kg, m, kg m²)
            EmptyMass = 11375f, WingArea = 37.6f, Span = 11.5f, Chord = 5.2f, Length = 15f, Height = 3f, RollInertia = 17500f,
            PitchInertia = 93750f, YawInertia = 107500f,
            // Drag, CD
            CD0 = 0.016f, InducedDrag = 0.135f, WaveDrag = 0.012f, CDb2 = 0.5f, SeparatedDrag = 1.8f, BrakeArea = 7f,
            // The main derivatives, at 0, 20, 40 and 60 degrees of angle of attack, a cubic through them: fitted to the F-16's
            // (NASA TP-1538), scaled to the number this jet had at every angle before, now its value at 0 (docs/decisions.md)
            // Side force, CY
            CYb = -0.9f, CYp = 0f, CYr = 0f, CYda = 0f, CYdr = 0f,
            // Roll, Cl
            Clb = C(-0.06f, -0.1f, -0.06f, -0.055f), Clp = C(-0.35f, -0.31f, -0.2f, -0.2f), Clr = 0f,
            Clda = C(0.24f, 0.21f, 0.09f, 0.04f), Cldr = 0f,
            // Pitch, Cm
            Cm0 = 0f, Cma = C(-0.25f, -0.215f, -0.245f, -0.295f), Cmq = C(-4.5f, -5.3f, -8.2f, -9.8f), Cmde = C(0.85f, 0.84f, 0.61f, 0.15f),
            // Yaw, Cn
            Cnb = C(0.14f, 0.09f, -0.115f, -0.04f), Cnp = 0f, Cnr = C(-1.0f, -1.3f, -1.7f, -0.6f), Cnda = 0f,
            Cndr = C(0.24f, 0.24f, 0.17f, 0.02f),
            // Control surfaces (rad, rad/s)
            SurfaceLimit = 0.45f, SurfaceRate = 2.1f,
            // Flow separation and the stall
            LeadingEdgeStart = 0.21f, LeadingEdgeFull = 0.349f, SuctionLost = 0.64f, BreakAngle = 0.61f, ReattachAngle = 0.21f,
            BreakTime = 0.2f, RecoverSpeed = 1.3f, StallMinTime = 1.2f, LongestHang = 3f, SeparationLag = 0f, SeparationDelay = 0f,
            StallElevator = 0.1f, StallAileron = 0.3f, WingDrop = 0.085f, WingDropTime = 0.5f, StallPitchBreak = 0.42f,
            StallDive = 0.8f,
            // Engine (N at sea level)
            DryThrust = 101700f * Trial, BurnerThrust = 226350f * Trial, SpoolTime = 0.9f, StaticDryShare = 0.7f, StaticBurnerShare = 0f,
            RamMach = 0.75f, BurnerBoost = 0.75f, BoostFadeAlpha = 0.105f,
        };

        public static FlyByWire RateJetComputer() => new FlyByWire
        {
            MaxG = 10.5f, MinG = -3f, PullShare = 0.75f, MaxAlpha = 0.42f, WorkAlpha = 0.42f, MinAlpha = -0.17f, StallWarnAlpha = 0.367f, OverAlpha = 1.22f, OverG = 1.5f,
            RollRate = 6.37f, PastLimitRate = 0.13f, PitchSharpness = 5.5f, RateSharpness = 14f, PitchBrakeShare = 0.5f, SharpFrom = 20f, SlowSharpness = 0.35f,
            RollSharpness = 9f, SlipSharpness = 3.2f, StallControl = 1f, StickExpo = 1.6f, StickSmoothing = 0.045f,
            SlipCorrectionRate = 0.3f, YawBrakeShare = 0.5f, RudderShare = 0.75f, MinRollAccel = 1.5f, MinCoupledRoll = 0.7f,
            CouplingShare = 0.5f, MinRollPull = 0.3f, YawFadeQ = 500f, LevelStrength = 1.2f, LevelMaxBank = 0.75f,
            CruiseThrottle = 0.36f,
        };

        // ------------------------------------------------------------------ the radius jet
        /// <summary>Big wing, smaller engine, 6.5 g: turns on the tightest circle, slower. Wins one-circle fights.</summary>
        public static Airframe RadiusJet() => new Airframe
        {
            // Lift, CL: the plot against angle of attack, whose peak is the critical angle
            Lift = new LiftCurve
            {
                Slope = 3.6f, SeparatedLift = 0.315f,
                // 12, 16, 18, 20, 22, 24, 26, 28, 30, 35, 40 and 50 degrees
                Points = new[] { 0.7537f, 1.0032f, 1.1247f, 1.2350f, 1.3150f, 1.3750f, 1.4150f, 1.4450f, 1.4700f, 1.5000f, 1.4500f, 1.1500f },
            },
            CLq = 0f, CLde = 0f,
            // Mass and size (kg, m, kg m²)
            EmptyMass = 11750f, WingArea = 64.22f, Span = 11.5f, Chord = 5.2f, Length = 15f, Height = 3f, RollInertia = 17500f,
            PitchInertia = 93750f, YawInertia = 107500f,
            // Drag, CD
            CD0 = 0.016f, InducedDrag = 0.273f, WaveDrag = 0.012f, CDb2 = 0.5f, SeparatedDrag = 1.8f, BrakeArea = 7f,
            // The main derivatives, at 0, 20, 40 and 60 degrees, set as the rate jet's are but to the F/A-18's (HARV flight tests).
            // Not Cma: the Hornet's falls so steeply past 30 degrees that the elevator could not take this jet to its stall
            // Side force, CY
            CYb = -0.9f, CYp = 0f, CYr = 0f, CYda = 0f, CYdr = 0f,
            // Roll, Cl
            Clb = C(-0.06f, -0.075f, -0.055f, -0.045f), Clp = C(-0.35f, -0.305f, -0.205f, -0.14f), Clr = 0f,
            Clda = C(0.24f, 0.195f, 0.085f, 0.06f), Cldr = 0f,
            // Pitch, Cm
            Cm0 = 0f, Cma = C(-0.25f, -0.25f, -0.28f, -0.5f), Cmq = C(-4.5f, -6.8f, -8.8f, -2f), Cmde = C(0.85f, 0.82f, 0.62f, 0.19f),
            // Yaw, Cn
            Cnb = C(0.175f, 0.115f, -0.16f, -0.62f), Cnp = 0f, Cnr = C(-1.25f, -1.3f, -1.45f, -1.55f), Cnda = 0f,
            Cndr = C(0.15f, 0.11f, 0.065f, 0.1f),
            // Control surfaces (rad, rad/s)
            SurfaceLimit = 0.45f, SurfaceRate = 2.1f,
            // Flow separation and the stall
            LeadingEdgeStart = 0.21f, LeadingEdgeFull = 0.349f, SuctionLost = 0.6f, BreakAngle = 0.716f, ReattachAngle = 0.21f,
            BreakTime = 0.2f, RecoverSpeed = 1.3f, StallMinTime = 1.8f, LongestHang = 3f, SeparationLag = 0f, SeparationDelay = 0f,
            StallElevator = 0.1f, StallAileron = 0.3f, WingDrop = 0.095f, WingDropTime = 0.5f, StallPitchBreak = 0.44f,
            StallDive = 0.8f,
            // Engine (N at sea level)
            DryThrust = 67650f, BurnerThrust = 150600f, SpoolTime = 0.9f, StaticDryShare = 0.7f, StaticBurnerShare = 0f,
            RamMach = 0.75f, BurnerBoost = 1.75f, BoostFadeAlpha = 0.105f,
        };

        public static FlyByWire RadiusJetComputer() => new FlyByWire
        {
            MaxG = 6.5f, MinG = -3f, PullShare = 0.57f, MaxAlpha = 0.524f, WorkAlpha = 0.42f, MinAlpha = -0.17f, StallWarnAlpha = 0.471f, OverAlpha = 1.22f, OverG = 1.5f,
            RollRate = 4.9f, PastLimitRate = 0.13f, PitchSharpness = 5.5f, RateSharpness = 14f, PitchBrakeShare = 0.5f, SharpFrom = 20f, SlowSharpness = 0.35f,
            RollSharpness = 9f, SlipSharpness = 3.2f, StallControl = 1f, StickExpo = 1.6f, StickSmoothing = 0.045f,
            SlipCorrectionRate = 0.3f, YawBrakeShare = 0.5f, RudderShare = 0.75f, MinRollAccel = 1.5f, MinCoupledRoll = 0.7f,
            CouplingShare = 0.65f, MinRollPull = 0.3f, YawFadeQ = 500f, LevelStrength = 1.2f, LevelMaxBank = 0.75f,
            CruiseThrottle = 0.36f,
        };
    }
}
