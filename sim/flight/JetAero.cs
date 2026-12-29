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
        // ------------------------------------------------------------------ the rate jet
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
            CD0 = 0.016f, InducedDrag = 0.17f, WaveDrag = 0.012f, CDb2 = 0.5f, SeparatedDrag = 1.8f, BrakeArea = 7f,
            // Side force, CY
            CYb = -0.9f, CYp = 0f, CYr = 0f, CYda = 0f, CYdr = 0f,
            // Roll, Cl
            Clb = -0.06f, Clp = -0.35f, Clr = 0f, Clda = 0.24f, Cldr = 0f,
            // Pitch, Cm
            Cm0 = 0f, Cma = -0.25f, Cmq = -4.5f, Cmde = 0.85f,
            // Yaw, Cn
            Cnb = 0.14f, Cnp = 0f, Cnr = -1.0f, Cnda = 0f, Cndr = 0.24f,
            // Control surfaces (rad, rad/s)
            SurfaceLimit = 0.45f, SurfaceRate = 2.1f,
            // Flow separation and the stall
            LeadingEdgeStart = 0.21f, LeadingEdgeFull = 0.349f, SuctionLost = 0.75f, BreakAngle = 0.61f, ReattachAngle = 0.21f,
            BreakTime = 0.2f, RecoverSpeed = 1.3f, StallMinTime = 1.2f, LongestHang = 3f, SeparationLag = 0f, SeparationDelay = 0f,
            StallElevator = 0.1f, StallAileron = 0.3f, WingDrop = 0.095f, WingDropTime = 0.5f, StallPitchBreak = 0.4f,
            StallDive = 0.8f,
            // Engine (N at sea level)
            DryThrust = 113000f, BurnerThrust = 251500f, SpoolTime = 0.9f, StaticDryShare = 0.7f, StaticBurnerShare = 0f,
            RamMach = 0.75f, BurnerBoost = 0.75f, BoostFadeAlpha = 0.105f,
        };

        public static FlyByWire RateJetComputer() => new FlyByWire
        {
            MaxG = 10.5f, MinG = -3f, MaxAlpha = 0.42f, WorkAlpha = 0.42f, MinAlpha = -0.17f, StallWarnAlpha = 0.367f, OverAlpha = 1.22f, OverG = 1.5f,
            RollRate = 6.37f, PastLimitRate = 0.13f, PitchSharpness = 5.5f, RateSharpness = 14f, PitchBrakeShare = 0.5f,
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
            EmptyMass = 11750f, WingArea = 60.84f, Span = 11.5f, Chord = 5.2f, Length = 15f, Height = 3f, RollInertia = 17500f,
            PitchInertia = 93750f, YawInertia = 107500f,
            // Drag, CD
            CD0 = 0.016f, InducedDrag = 0.273f, WaveDrag = 0.012f, CDb2 = 0.5f, SeparatedDrag = 1.8f, BrakeArea = 7f,
            // Side force, CY
            CYb = -0.9f, CYp = 0f, CYr = 0f, CYda = 0f, CYdr = 0f,
            // Roll, Cl
            Clb = -0.06f, Clp = -0.35f, Clr = 0f, Clda = 0.24f, Cldr = 0f,
            // Pitch, Cm
            Cm0 = 0f, Cma = -0.25f, Cmq = -4.5f, Cmde = 0.85f,
            // Yaw, Cn
            Cnb = 0.175f, Cnp = 0f, Cnr = -1.25f, Cnda = 0f, Cndr = 0.15f,
            // Control surfaces (rad, rad/s)
            SurfaceLimit = 0.45f, SurfaceRate = 2.1f,
            // Flow separation and the stall
            LeadingEdgeStart = 0.21f, LeadingEdgeFull = 0.349f, SuctionLost = 0.6f, BreakAngle = 0.716f, ReattachAngle = 0.21f,
            BreakTime = 0.2f, RecoverSpeed = 1.3f, StallMinTime = 1.8f, LongestHang = 3f, SeparationLag = 0f, SeparationDelay = 0f,
            StallElevator = 0.1f, StallAileron = 0.3f, WingDrop = 0.095f, WingDropTime = 0.5f, StallPitchBreak = 0.4f,
            StallDive = 0.8f,
            // Engine (N at sea level)
            DryThrust = 61500f, BurnerThrust = 136900f, SpoolTime = 0.9f, StaticDryShare = 0.7f, StaticBurnerShare = 0f,
            RamMach = 0.75f, BurnerBoost = 1.75f, BoostFadeAlpha = 0.105f,
        };

        public static FlyByWire RadiusJetComputer() => new FlyByWire
        {
            MaxG = 6.5f, MinG = -3f, MaxAlpha = 0.524f, WorkAlpha = 0.42f, MinAlpha = -0.17f, StallWarnAlpha = 0.471f, OverAlpha = 1.22f, OverG = 1.5f,
            RollRate = 4.9f, PastLimitRate = 0.13f, PitchSharpness = 5.5f, RateSharpness = 14f, PitchBrakeShare = 0.5f,
            RollSharpness = 9f, SlipSharpness = 3.2f, StallControl = 1f, StickExpo = 1.6f, StickSmoothing = 0.045f,
            SlipCorrectionRate = 0.3f, YawBrakeShare = 0.5f, RudderShare = 0.75f, MinRollAccel = 1.5f, MinCoupledRoll = 0.7f,
            CouplingShare = 0.65f, MinRollPull = 0.3f, YawFadeQ = 500f, LevelStrength = 1.2f, LevelMaxBank = 0.75f,
            CruiseThrottle = 0.36f,
        };
    }
}
