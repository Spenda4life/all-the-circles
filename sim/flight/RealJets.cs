namespace AllTheCircles.Sim.Flight
{
    /// <summary>
    /// A trial (owner, 2026-12-31): the two jets as the real F-16C Block 50 and F/A-18C, from wind tunnel, flight test and Navy
    /// data, in place of the rate jet and the radius jet. Only with the environment variable REAL_JETS=1; the game's own jets
    /// are untouched. Fuel is 60% and the missiles' weight and drag are in the jet's own, as in the Navy's figures.
    /// Sources and what is estimated: docs/real-jets.md.
    /// </summary>
    public static class RealJets
    {
        private static readonly string Set = System.Environment.GetEnvironmentVariable("REAL_JETS");
        /// <summary>REAL_JETS=2: the real jets with their differences dialed up (the Dial numbers below). Weight and wing stay real.</summary>
        public static readonly bool Dialed = Set == "2";
        public static readonly bool On = Set == "1" || Dialed;

        // How far from real, as a share of the real number: what opens the gaps in held turn and tightest circle (docs/real-jets.md).
        private const float F16Power = 1.2f, F16PullDrag = 0.8f, HornetLift = 1.3f, HornetPullDrag = 1.3f;
        /// <summary>Of the critical angle: the dialed F-16's pull limit, in place of the real limiter; its tightest circle is the same.</summary>
        private const float F16Pull = 0.62f;

        public static Airframe DialedF16()
        {
            var f = F16();
            f.Engine = f.Engine.Times(F16Power);
            f.InducedDrag *= F16PullDrag;
            return f;
        }

        public static FlyByWire DialedF16Computer()
        {
            var c = F16Computer();
            c.GAlphaFrom = 0f; // the pull limit alone, as the game's own jets have it
            c.PullShare = F16Pull;
            c.MaxAlpha = c.OverAlpha = F16Pull * F16().Lift.CriticalAngle; // still no override
            return c;
        }

        public static Airframe DialedHornet()
        {
            var f = Hornet();
            var l = f.Lift;
            f.Lift = new LiftCurve { Slope = l.Slope * HornetLift, SeparatedLift = l.SeparatedLift * HornetLift, Points = System.Array.ConvertAll(l.Points, p => p * HornetLift) };
            f.InducedDrag *= HornetPullDrag;
            return f;
        }

        // What the game flies with the variable set.
        public static Airframe RateFrame() => Dialed ? DialedF16() : F16();
        public static FlyByWire RateComputer() => Dialed ? DialedF16Computer() : F16Computer();
        public static Airframe RadiusFrame() => Dialed ? DialedHornet() : Hornet();

        private static Derivative C(float at0, float at20, float at40, float at60) => new Derivative(at0, at20, at40, at60);

        /// <summary>F-16C Block 50: NASA TP-1538's tunnel tables, trimmed at 0.35 chord with the leading edge flap on its schedule.</summary>
        public static Airframe F16() => new Airframe
        {
            Lift = new LiftCurve
            {
                Slope = 4.3f, SeparatedLift = 0.315f,
                Points = new[] { 0.897f, 1.160f, 1.270f, 1.377f, 1.453f, 1.524f, 1.614f, 1.722f, 1.822f, 1.894f, 1.860f, 1.552f },
            },
            // 25,000 lb, 300 sq ft; inertias 9,496 / 55,814 / 63,100 slug ft²
            EmptyMass = 11340f, WingArea = 27.87f, Span = 9.144f, Chord = 3.45f, Length = 15f, Height = 3f,
            RollInertia = 12875f, PitchInertia = 75674f, YawInertia = 85552f,
            CD0 = 0.0235f, InducedDrag = 0.141f, WaveDrag = 0.026f, WaveFrom = 0.9f, WaveOver = 0.2f, TransonicLift = 0.2f, CDb2 = 0.5f, SeparatedDrag = 4.365f, BrakeArea = 2.5f,
            CYb = -1.07f,
            Clb = C(-0.079f, -0.241f, -0.156f, -0.127f), Clp = C(-0.375f, -0.358f, -0.24f, -0.264f), Clda = C(0.115f, 0.103f, 0.042f, 0.023f),
            Cm0 = -0.008f, Cma = C(0f, 0.039f, -0.025f, -0.085f), Cmq = C(-5.9f, -6.5f, -9.7f, -8.6f), Cmde = C(0.431f, 0.478f, 0.331f, 0.108f),
            Cnb = C(0.167f, 0.134f, -0.165f, 0.1f), Cnr = C(-0.424f, -0.491f, -0.732f, -0.1f), Cndr = C(0.098f, 0.105f, 0.083f, 0.01f),
            SurfaceLimit = 0.45f, SurfaceRate = 1.4f, TailRate = 1.05f,
            LeadingEdgeStart = 0.161f, LeadingEdgeFull = 0.517f, SuctionLost = 0.634f, BreakAngle = 0.7f, ReattachAngle = 0.3f,
            StallMinTime = 1.2f, WingDrop = 0.085f, StallPitchBreak = 0.42f,
            // NASA's table for its F-16 engine, scaled to the F110-GE-129's rating
            DryThrust = 76300f, BurnerThrust = 131600f, SpoolTime = 0.9f, BurnerBoost = 0f,
            Engine = new EngineMap(new float[,]
            {
                { 65992f, 47620f, 32267f, 20557f, 12751f, 7286f },
                { 65992f, 47620f, 32855f, 21026f, 12855f, 7286f },
                { 65628f, 48464f, 34401f, 22327f, 13531f, 8119f },
                { 65784f, 51206f, 36899f, 24253f, 14781f, 8639f },
                { 64483f, 52960f, 40334f, 27688f, 16914f, 10045f },
                { 60788f, 51253f, 41896f, 31747f, 19777f, 12022f },
                { 55925f, 50000f, 43199f, 34498f, 22150f, 13465f },
                { 43767f, 44021f, 41802f, 36086f, 24128f, 14667f },
                { 30394f, 36589f, 38870f, 36244f, 25117f, 15268f },
                { 18236f, 29186f, 35146f, 35186f, 25117f, 15268f },
                { 12158f, 24772f, 32120f, 33334f, 24128f, 14667f },
            }, new float[,]
            {
                { 110316f, 82737f, 59571f, 38611f, 22063f, 13789f },
                { 118148f, 86598f, 61915f, 40392f, 24463f, 14341f },
                { 125208f, 92996f, 67568f, 44976f, 27579f, 15637f },
                { 133703f, 104304f, 75897f, 51214f, 31440f, 17733f },
                { 143797f, 116245f, 88115f, 61308f, 37838f, 21787f },
                { 159329f, 128623f, 100939f, 74375f, 47667f, 27893f },
                { 146583f, 125479f, 104079f, 80821f, 53388f, 31241f },
                { 114717f, 110473f, 100715f, 84540f, 58154f, 34030f },
                { 79665f, 91822f, 93649f, 84911f, 60538f, 35425f },
                { 47799f, 73244f, 84677f, 82432f, 60538f, 35425f },
                { 31866f, 62168f, 77387f, 78094f, 58154f, 34030f },
            }),
        };

        public static FlyByWire F16Computer() => new FlyByWire
        {
            // 9 g to 15° of alpha, less and less from there to 1 g at 25°; no override, but the same stick
            MaxG = 9f, MinG = -3f, GAlphaFrom = 15f * SimMath.Deg2Rad, MaxAlpha = 0.441f, WorkAlpha = 0.33f, PullShare = 0.72f, StallWarnAlpha = 0.4f,
            OverAlpha = 0.441f, OverG = 1f, RollRate = 5.38f, SharpFrom = 20f, CouplingShare = 0.5f,
        };

        /// <summary>F/A-18C with the later engines: NASA's F/A-18 research jet (HARV) at high angles, and below 14° the drag that gives the Navy's held turns.</summary>
        public static Airframe Hornet() => new Airframe
        {
            Lift = new LiftCurve
            {
                Slope = 4.5f, SeparatedLift = 0.315f,
                Points = new[] { 0.920f, 1.142f, 1.235f, 1.315f, 1.385f, 1.443f, 1.491f, 1.529f, 1.556f, 1.583f, 1.576f, 1.441f },
            },
            // 33,350 lb, 400 sq ft; inertias 23,000 / 151,293 / 169,945 slug ft²
            EmptyMass = 15127f, WingArea = 37.16f, Span = 11.41f, Chord = 3.51f, Length = 17f, Height = 3f,
            RollInertia = 31184f, PitchInertia = 205127f, YawInertia = 230414f,
            CD0 = 0.0239f, InducedDrag = 0.122f, WaveDrag = 0.030f, WaveFrom = 0.84f, WaveOver = 0.18f, TransonicLift = 0.25f, CDb2 = 0.5f, SeparatedDrag = 0f, BrakeArea = 3f,
            CYb = -0.9f,
            Clb = C(-0.1f, -0.167f, -0.095f, -0.097f), Clp = C(-0.354f, -0.271f, -0.188f, -0.105f), Clda = C(0.138f, 0.098f, 0.044f, 0.026f),
            Cm0 = -0.087f, Cma = C(0.287f, 0.062f, -0.423f, -1.015f), Cmq = C(-4.1f, -5.9f, -7.8f, -2f), Cmde = C(0.842f, 0.841f, 0.629f, 0.205f),
            Cnb = C(0.0885f, 0.053f, -0.075f, -0.296f), Cnr = C(-0.433f, -0.478f, -0.524f, -0.569f), Cndr = C(0.091f, 0.057f, 0.037f, 0.057f),
            SurfaceLimit = 0.45f, SurfaceRate = 1.43f, TailRate = 0.7f,
            LeadingEdgeStart = 0.231f, LeadingEdgeFull = 0.325f, SuctionLost = 0.944f, BreakAngle = 0.87f, ReattachAngle = 0.35f,
            StallMinTime = 1.2f, WingDrop = 0.05f, StallPitchBreak = 0.42f,
            // The same table's shape, scaled to two F404-GE-402s
            DryThrust = 105600f, BurnerThrust = 158000f, SpoolTime = 0.9f, BurnerBoost = 0f,
            Engine = new EngineMap(new float[,]
            {
                { 87425f, 63087f, 42747f, 27234f, 16892f, 9653f },
                { 87425f, 63087f, 43526f, 27855f, 17030f, 9653f },
                { 86943f, 64204f, 45574f, 29578f, 17926f, 10756f },
                { 87150f, 67837f, 48884f, 32129f, 19581f, 11445f },
                { 85426f, 70161f, 53434f, 36680f, 22408f, 13307f },
                { 80531f, 67899f, 55503f, 42058f, 26200f, 15927f },
                { 74088f, 66428f, 57538f, 46053f, 29606f, 17997f },
                { 57982f, 58884f, 56304f, 48857f, 32750f, 19909f },
                { 40265f, 49038f, 52419f, 49068f, 34060f, 20705f },
                { 24159f, 38288f, 45944f, 45913f, 32750f, 19909f },
                { 16106f, 30555f, 38852f, 39955f, 28820f, 17520f },
            }, new float[,]
            {
                { 136116f, 102087f, 73502f, 47640f, 27223f, 17014f },
                { 145780f, 106851f, 76395f, 49839f, 30184f, 17695f },
                { 154491f, 114745f, 83371f, 55494f, 34029f, 19294f },
                { 164972f, 128697f, 93647f, 63192f, 38793f, 21881f },
                { 177427f, 143432f, 108722f, 75646f, 46688f, 26883f },
                { 196592f, 158704f, 124546f, 91769f, 58816f, 34417f },
                { 180864f, 155265f, 129112f, 100487f, 66462f, 38891f },
                { 141546f, 137632f, 126345f, 106605f, 73519f, 43021f },
                { 98296f, 114619f, 117627f, 107064f, 76460f, 44742f },
                { 58977f, 89491f, 103096f, 100181f, 73519f, 43021f },
                { 39318f, 71417f, 87182f, 87181f, 64697f, 37858f },
            }),
        };

        public static FlyByWire HornetComputer() => new FlyByWire
        {
            // 7.5 g, a third more on the paddle switch, and the nose goes to 34°
            MaxG = 7.5f, MinG = -3f, MaxAlpha = 0.59f, WorkAlpha = 0.42f, PullShare = 0.97f, StallWarnAlpha = 0.54f,
            OverAlpha = 0.8f, OverG = 1.33f, RollRate = 3.84f, SharpFrom = 20f, CouplingShare = 0.65f,
        };
    }
}
