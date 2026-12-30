using System;
using System.Numerics;

namespace AllTheCircles.Sim.Flight
{
    /// <summary>What the pilot is asking for. Everything is -1..1 or 0..1; the flight computer does the rest.</summary>
    public struct PilotInput
    {
        public float Pitch;    // + pulls the nose up
        public float Roll;     // + rolls right
        public float Throttle; // 0 = cruise, up to 1 = full burner; below 0 down to idle at -1, and on to -2 the speed brake opens
        /// <summary>Limiter off (held). Fast, the pull goes past the g limit, to <see cref="FlyByWire.OverG"/> times it, and bleeds
        /// speed for it. Slow, where the wing can't make the limit's g, it goes past the alpha limit into the stall, up to
        /// <see cref="FlyByWire.OverAlpha"/>.</summary>
        public bool OverPull;

        /// <summary>The throttle of the held slow-down button: idle, speed brake all the way out.</summary>
        public const float SlowDown = -2f;
        /// <summary>0..1: how far out the speed brake is. Only a player's button opens it; bots and the autopilot stop at idle.</summary>
        public float Brake => SimMath.Clamp01(-1f - Throttle);
    }

    /// <summary>Standard atmosphere to 20 km.</summary>
    public static class Atmosphere
    {
        public const float SeaLevelDensity = 1.225f;

        public static float Temperature(float h) => h < 11000f ? 288.15f - 0.0065f * Math.Max(h, 0f) : 216.65f;

        public static float Density(float h)
        {
            h = Math.Max(h, 0f);
            return h < 11000f ? SeaLevelDensity * MathF.Pow(Temperature(h) / 288.15f, 4.2559f)
                              : 0.36391f * MathF.Exp(-(h - 11000f) / 6341.6f);
        }

        public static float SpeedOfSound(float h) => MathF.Sqrt(1.4f * 287.05f * Temperature(h));
    }

    /// <summary>
    /// A rigid-body jet with six degrees of freedom and a fly-by-wire computer.
    /// Axes as in SimMath: body +X right, +Y up, +Z forward. Pitch up is -X, roll right is -Z, yaw right is +Y.
    /// </summary>
    public sealed class FlightBody
    {
        public const float StepRate = 240f;
        public const float StepTime = 1f / StepRate;

        public Airframe Frame = new Airframe();
        public FlyByWire Fbw = new FlyByWire();

        // State
        public Vector3 Position, Velocity;
        public Quaternion Rotation = Quaternion.Identity;
        public Vector3 Rates;                   // body axes, rad/s (x = -pitch up, y = yaw right, z = -roll right)
        public float Elevator, Aileron, Rudder; // surface deflections, rad: + = nose up, roll right, nose right
        public float Power;                     // engine, 0..2: 0-1 dry, 1-2 burner
        public PilotInput Input;

        // Filtered requests
        private float _pitch, _roll;
        private float _rollCmd; // roll rate request after the coordination limit
        private float _separated;             // share of the wing's flow that has separated on the way up (the stall adds the rest)
        private float _stallTime, _stallSide; // the stall latch (ControlState)

        /// <summary>The flight computer's memory: surface positions and filtered requests. With the public state above it is
        /// everything a step depends on, so a copy of the body that is given both flies on exactly as the original.</summary>
        public struct ControlState
        {
            public float Elevator, Aileron, Rudder, Pitch, Roll, RollCmd;
            /// <summary>0..1: how much of the wing's flow has separated (it takes a moment to follow the angle of attack).</summary>
            public float Separated;
            /// <summary>The stall latch: seconds since the flow separated (0 = attached), and the wing that went first (-1 left, +1 right).</summary>
            public float StallTime, StallSide;
        }

        public ControlState Controls
        {
            get => new ControlState
            {
                Elevator = Elevator, Aileron = Aileron, Rudder = Rudder, Pitch = _pitch, Roll = _roll, RollCmd = _rollCmd,
                Separated = _separated, StallTime = _stallTime, StallSide = _stallSide,
            };
            set
            {
                Elevator = value.Elevator; Aileron = value.Aileron; Rudder = value.Rudder;
                _pitch = value.Pitch; _roll = value.Roll; _rollCmd = value.RollCmd;
                _separated = value.Separated; _stallTime = value.StallTime; _stallSide = value.StallSide;
            }
        }

        // Readouts from the last step
        public float Alpha { get; private set; }
        public float Beta { get; private set; }
        public float G { get; private set; } = 1f;
        public float Mach { get; private set; }
        /// <summary>0..1, the shake of separating flow: off the leading edge first, then off the rest of the wing. 1 at the alpha limit.</summary>
        public float Buffet { get; private set; }
        public float RequestedG { get; private set; }
        public float TurnRate { get; private set; } // rad/s, how fast the flight path is curving
        /// <summary>0..1: the share of the wing's flow that has separated. Lift lost, drag, the buffet, the horn, the stall and the
        /// controls going weak all follow from it; the big wing vapour too.</summary>
        public float Separated => SimMath.Lerp(_separated, 1f, Stall);
        /// <summary>0..1: how far the wing has let go, over <see cref="Airframe.BreakTime"/> from the moment it does.</summary>
        public float Stall
        {
            get
            {
                if (_stallTime <= 0f) return 0f;
                float t = SimMath.Clamp01(_stallTime / Math.Max(Frame.BreakTime, 0.01f));
                return t * t * (3f - 2f * t);
            }
        }
        /// <summary>0..1: separation past what the flight computer's own alpha limit has (by more than <see cref="LimitMargin"/>), toward
        /// the stall. With the limiter on it stays 0, but for a jet that has run out of speed.</summary>
        public float PastLimit { get; private set; }
        public const float LimitMargin = 0.026f; // rad, 1.5°
        /// <summary>
        /// Stalled: alpha went past <see cref="Airframe.BreakAngle"/>, the wing let go, and the flow has not come back yet
        /// (<see cref="Airframe.ReattachAngle"/>). The tail and ailerons are weak in its wake, so the physics decides where the
        /// jet goes, whoever moves them (<see cref="FlyByWire.StallControl"/>).
        /// </summary>
        public bool InStall => _stallTime > 0f;
        /// <summary>
        /// 0..1, the stall horn, only with the limiter off (<see cref="PilotInput.OverPull"/>): the limiter's own full pull sits
        /// at the alpha limit, which is no reason to warn. From <see cref="FlyByWire.StallWarnAlpha"/>, well before that limit,
        /// rising with the separation to 0.85 where the wing lets go; 1 in the stall.
        /// </summary>
        public float StallWarning { get; private set; }

        /// <summary>
        /// The speed of the best turn here and now: the slowest at which the wing can still make the full g. Slower, the wing
        /// runs out of lift; faster, the g limit makes the circle wider. Lift is what the wing makes at the deepest pull worth
        /// holding (<see cref="FlyByWire.WorkAlpha"/>).
        /// </summary>
        public float BestTurnSpeed => MathF.Sqrt(2f * Mass * SimMath.G * Fbw.MaxG /
            Math.Max(Atmosphere.Density(Position.Y) * Frame.WingArea * LiftCoefficient(WorkAlpha), 0.01f));

        /// <summary>rad: as deep as a pull goes with the limiter on: this jet's share (<see cref="FlyByWire.PullShare"/>) of its own critical angle.</summary>
        public float PullLimit => Fbw.PullShare * Frame.Lift.CriticalAngle;

        /// <summary>rad: the deepest pull worth holding, never past the normal pull's limit.</summary>
        public float WorkAlpha => Math.Min(Fbw.WorkAlpha, PullLimit);

        public float Speed => Velocity.Length();
        /// <summary>m/s²: what the speed brake alone takes off the speed right now.</summary>
        public float BrakeDeceleration => Input.Brake <= 0f ? 0f
            : 0.5f * Atmosphere.Density(Position.Y) * Velocity.LengthSquared() * Frame.BrakeArea * Input.Brake / Mass;
        /// <summary>Harness probe: seconds left of a departure (SimConfig.DepartSpeed).</summary>
        public float Departed;
        /// <summary>kg of bombs and flares on board (missiles weigh nothing); it drops as they're used (Aircraft.UpdateStores).</summary>
        public float StoresMass;
        /// <summary>Drag coefficient added by what hangs under the wings (missiles on their rails).</summary>
        public float StoresDrag;
        public float Mass => Frame.EmptyMass + StoresMass;
        public Vector3 Forward => Vector3.Transform(SimMath.Forward, Rotation);
        public Vector3 Up => Vector3.Transform(SimMath.Up, Rotation);
        public Vector3 Right => Vector3.Transform(SimMath.Right, Rotation);
        public float PitchRate => -Rates.X;
        public float YawRate => Rates.Y;
        public float RollRate => -Rates.Z;
        public bool Burner => Power > 1.02f;

        public void Reset(Vector3 position, Vector3 forward, float speed)
        {
            Position = position;
            Rotation = SimMath.LookRotation(forward, SimMath.Up);
            Velocity = Vector3.Normalize(forward) * speed;
            Rates = Vector3.Zero;
            Elevator = Aileron = Rudder = _pitch = _roll = _rollCmd = 0f;
            _separated = _stallTime = _stallSide = 0f;
            StallWarning = 0f;
            Power = Fbw.CruiseThrottle;
            // Start trimmed: nose up just enough to carry the weight.
            float q = 0.5f * Atmosphere.Density(position.Y) * speed * speed;
            float alpha = SimMath.Clamp(Mass * SimMath.G / Math.Max(q * Frame.WingArea * Frame.Lift.Slope, 1f), 0f, Fbw.MaxAlpha);
            Rotation = SimMath.RotateLocal(Rotation, Quaternion.CreateFromAxisAngle(SimMath.Right, -alpha));
            _separated = 1f - Frame.Lift.SteadyAttached(alpha);
        }

        /// <summary>One fixed step of <see cref="StepTime"/>.</summary>
        public void Step()
        {
            const float dt = StepTime;
            Air air = Sample();
            Separate(ref air, dt);
            FlightComputer(air, dt);
            Engine(dt);
            Forces(air, out Vector3 force, out Vector3 moment);

            // Rotation first, then translation (semi-implicit, stable at this rate).
            var inertia = new Vector3(Frame.PitchInertia, Frame.YawInertia, Frame.RollInertia);
            Rates += (moment - Vector3.Cross(Rates, inertia * Rates)) / inertia * dt;
            float rate = Rates.Length();
            if (rate > 1e-7f)
                Rotation = SimMath.RotateLocal(Rotation, Quaternion.CreateFromAxisAngle(Rates / rate, rate * dt));

            Vector3 accel = Vector3.Transform(force / Mass, Rotation);
            accel.Y -= SimMath.G;
            Vector3 old = Velocity;
            Velocity += accel * dt;
            Position += (old + Velocity) * (0.5f * dt);
            G = force.Y / (Mass * SimMath.G);
            float v2 = Velocity.LengthSquared();
            TurnRate = v2 > 25f ? Vector3.Cross(Velocity, accel).Length() / v2 : 0f;
        }

        /// <summary>
        /// The readouts (alpha, sideslip, Mach, buffet, stall) of a body put in a state rather than flown into it, as the
        /// debrief does; the load factor <paramref name="g"/> is the one readout the state doesn't give.
        /// </summary>
        public void ReadOut(float g)
        {
            Air a = Sample();
            // A copy that was only told where the jet is has the steady flow's separation.
            _separated = Math.Max(_separated, 1f - Frame.Lift.SteadyAttached(a.Alpha));
            Feel(a);
            G = g;
        }

        // ------------------------------------------------------------------ air data

        private struct Air
        {
            public Vector3 V;      // velocity in body axes
            public float Speed, Q; // m/s, dynamic pressure
            public float Alpha, Beta, Mach, Density;
            public AeroState Aero; // what the coefficients see, with the surfaces at zero
        }

        private Air Sample()
        {
            Air a;
            a.V = Vector3.Transform(Velocity, Quaternion.Conjugate(Rotation));
            a.Speed = a.V.Length();
            a.Density = Atmosphere.Density(Position.Y);
            a.Q = 0.5f * a.Density * a.Speed * a.Speed;
            a.Alpha = a.Speed > 1f ? MathF.Atan2(-a.V.Y, a.V.Z) : 0f;
            a.Beta = a.Speed > 1f ? MathF.Asin(SimMath.Clamp(a.V.X / a.Speed, -1f, 1f)) : 0f;
            a.Mach = a.Speed / Atmosphere.SpeedOfSound(Position.Y);
            Alpha = a.Alpha;
            Beta = a.Beta;
            Mach = a.Mach;
            float v = Math.Max(a.Speed, 15f);
            a.Aero = new AeroState
            {
                Alpha = a.Alpha, Beta = a.Beta, Mach = a.Mach, Attached = 1f - Separated, Stall = Stall, StoresDrag = StoresDrag,
                P = RollRate * Frame.Span / (2f * v), Q = PitchRate * Frame.Chord / (2f * v), R = YawRate * Frame.Span / (2f * v),
            };
            return a;
        }

        /// <summary>What the pilot is told of the separation: the shake, how deep past the limit, the horn.</summary>
        private void Feel(in Air a)
        {
            var f = Frame;
            Buffet = BuffetFor(a.Alpha, Separated) * SimMath.Clamp01(a.Q / 3000f);
            float At(float alpha) => 1f - f.Lift.SteadyAttached(alpha);
            float Toward(float from) => SimMath.Clamp01((Separated - from) / Math.Max(At(f.BreakAngle) - from, 0.01f));
            // From just past the limit: the flight computer overshoots it by up to about 1° on its own, which is no stall.
            // A normal pull set deeper than that edge (F1) is no stall either.
            PastLimit = Toward(At((Input.OverPull ? Fbw.MaxAlpha : Math.Max(Fbw.MaxAlpha, PullLimit)) + LimitMargin));
            StallWarning = !Input.OverPull ? 0f : InStall ? 1f : 0.85f * Toward(At(Fbw.StallWarnAlpha));
        }

        // The flow over a wing that has just been pitched up can't be more attached than it would be this much earlier in the pull.
        private const float MostDelay = 0.17f; // rad (10°)

        /// <summary>
        /// The flow over the wing, one step on: tau1 dx/dt + x = x0(alpha - tau2 dalpha/dt), Goman and Khrabrov's model, where x0
        /// is read off the jet's lift plot. So a quick pull keeps its lift a little past the plot, and gets it back a little late.
        /// The big hysteresis is the stall's: past <see cref="Airframe.BreakAngle"/> all of it goes, and it comes back only far
        /// below the critical angle, with flying speed.
        /// Which wing goes first follows the roll or sideslip already there; with neither, where the jet is decides.
        /// </summary>
        private void Separate(ref Air a, float dt)
        {
            var f = Frame;
            float size = Math.Abs(a.Alpha), delayed = size;
            float chord = f.Chord / Math.Max(a.Speed, 30f); // s to fly one
            if (f.SeparationDelay > 0f)
            {
                float rate = MathF.Sign(a.Alpha) * (PitchRate - AcrossPath(a) / Math.Max(a.Speed, 30f));
                delayed = SimMath.Clamp(size - f.SeparationDelay * chord * rate, Math.Max(size - MostDelay, 0f), size + MostDelay);
            }
            float want = 1f - f.Lift.SteadyAttached(delayed);
            _separated = f.SeparationLag <= 0f ? want : _separated + (want - _separated) * (1f - MathF.Exp(-dt / (f.SeparationLag * chord)));
            _separated = Math.Max(_separated, 1f - f.Lift.SteadyAttached(Math.Max(size - MostDelay, 0f)));

            if (_stallTime <= 0f)
            {
                if (a.Alpha > 0f && delayed > Math.Max(f.BreakAngle, f.Lift.CriticalAngle) && a.Speed > 1f)
                {
                    _stallTime = dt;
                    float lean = Math.Abs(RollRate) > 0.05f ? RollRate : Math.Abs(a.Beta) > 0.005f ? -a.Beta : MathF.Sin(Position.X * 0.37f + Position.Z * 0.61f);
                    _stallSide = lean >= 0f ? 1f : -1f;
                }
            }
            else
            {
                _stallTime += dt;
                float stallSpeed = MathF.Sqrt(2f * Mass * SimMath.G / Math.Max(a.Density * f.WingArea * LiftCoefficient(Fbw.MaxAlpha), 1e-3f));
                if (_stallTime >= f.StallMinTime && size < f.ReattachAngle && Math.Abs(a.Beta) < f.ReattachAngle
                    && (a.Speed > f.RecoverSpeed * stallSpeed || _stallTime > f.LongestHang)) _stallTime = _stallSide = 0f;
            }
            a.Aero.Attached = 1f - Separated;
            a.Aero.Stall = Stall;
            Feel(a);
        }

        /// <summary>m/s²: how hard the path is curving up in the jet's plane of symmetry: lift, the thrust's share across the flow and gravity's.</summary>
        private float AcrossPath(in Air a)
        {
            float cosA = MathF.Cos(a.Alpha), sinA = MathF.Sin(a.Alpha);
            float qs = Math.Max(a.Q, 60f) * Frame.WingArea;
            return Frame.CL(a.Aero) * qs / Mass + Thrust(a.Density, a.Mach, a.Alpha) * sinA / Mass - SimMath.G * (Up.Y * cosA + Forward.Y * sinA);
        }

        // ------------------------------------------------------------------ aerodynamics

        /// <summary>CL in steady flight at this angle: the jet's lift plot.</summary>
        public float LiftCoefficient(float alpha) => Frame.Lift.Steady(alpha);

        /// <summary>The shake in steady flight at this angle of attack.</summary>
        public float BuffetAt(float alpha) => BuffetFor(alpha, 1f - Frame.Lift.SteadyAttached(alpha));

        /// <summary>
        /// The leading edge's separation shakes the jet lightly, and says the pull is costing speed (the drag rise is the same
        /// flow); the wing's own separation takes the shake to full at the alpha limit.
        /// </summary>
        private float BuffetFor(float alpha, float separated)
        {
            float limit = 1f - Frame.Lift.SteadyAttached(Fbw.MaxAlpha);
            return SimMath.Clamp01(LightShake * Frame.LeadingEdgeSeparation(alpha) + (1f - LightShake) * separated / Math.Max(limit, 0.02f));
        }
        private const float LightShake = 0.75f;

        /// <summary>The whole drag coefficient in steady flight: zero-lift, stores, wave, drag due to lift, sideslip.</summary>
        public float DragCoefficient(float alpha, float beta, float mach) =>
            Frame.CD(new AeroState { Alpha = alpha, Beta = beta, Mach = mach, Attached = Frame.Lift.SteadyAttached(alpha), StoresDrag = StoresDrag });

        private void Forces(Air a, out Vector3 force, out Vector3 moment)
        {
            var f = Frame;
            force = new Vector3(0, 0, Thrust(a.Density, a.Mach, a.Alpha));
            moment = Vector3.Zero;
            if (a.Speed < 1f) return;

            float qs = a.Q * f.WingArea;
            var aero = a.Aero;
            aero.Aileron = Aileron; aero.Elevator = Elevator; aero.Rudder = Rudder; aero.Brake = Input.Brake;
            Vector3 wind = a.V / a.Speed;
            // Lift acts across the flow in the plane of symmetry. Side force acts across the flow along the wings.
            Vector3 lift = new Vector3(0, MathF.Cos(a.Alpha), MathF.Sin(a.Alpha));
            Vector3 side = SimMath.SafeNormalize(SimMath.Right - wind * wind.X, SimMath.Right);
            force += qs * (-f.CD(aero) * wind + f.CL(aero) * lift + f.CY(aero) * side);

            float roll = f.Cl(aero), pitch = f.Cm(aero), yaw = f.Cn(aero);
            // Stalled: one wing goes first, a roll that dies away.
            bool stalled = InStall;
            if (stalled) roll += f.WingDrop * _stallSide * Stall * MathF.Exp(-Math.Max(_stallTime - f.BreakTime, 0f) / Math.Max(f.WingDropTime, 0.05f));
            moment = qs * new Vector3(-f.Chord * pitch, f.Span * yaw, -f.Span * roll);
            if (stalled)
            {
                // The nose falls toward the ground whatever the bank (a push when level, a slice sideways on a wing tip), easing
                // off as it nears the dive. It lasts until the flow may come back; then the tail swings the nose onto the
                // flight path, so alpha is small and the flow does.
                Vector3 down = Vector3.Transform(-SimMath.Up, Quaternion.Conjugate(Rotation));
                float left = _stallTime < f.StallMinTime ? SimMath.Clamp01((MathF.Sin(f.StallDive) - down.Z) / 0.35f) : 0f;
                moment += qs * f.Chord * f.StallPitchBreak * left * Stall * Vector3.Cross(SimMath.Forward, down);
            }
        }

        // ------------------------------------------------------------------ engine

        /// <summary>
        /// Newtons at this air density, Mach number and alpha: less in thin air, and less slow (no ram recovery), mostly the burner's.
        /// Flying clean, the burner gets a boost on top (<see cref="Airframe.BurnerBoost"/>).
        /// </summary>
        public float Thrust(float density, float mach, float alpha)
        {
            // The ram share rises fastest from standing still and levels off into RamMach, so there is no kink for a turn to sit on.
            float ram = SimMath.Clamp01(mach / Math.Max(Frame.RamMach, 0.01f));
            float slow = (1f - ram) * (1f - ram);
            float lapse = Lapse(density);
            float dry = Frame.DryThrust * Math.Min(Power, 1f) * (1f - (1f - Frame.StaticDryShare) * slow);
            // Nothing extra standing still (a jet hanging on its burner still falls) or from RamMach (top speed is unchanged).
            float boost = Frame.BurnerBoost * 4f * ram * (1f - ram) * CleanWing(alpha);
            float burner = (Frame.BurnerThrust - Frame.DryThrust) * SimMath.Clamp01(Power - 1f) * (1f - (1f - Frame.StaticBurnerShare) * slow + boost);
            return (dry + burner) * lapse;
        }

        /// <summary>1 while the wing flies clean (climbing, speeding up), falling to 0 at the buffet onset.</summary>
        private float CleanWing(float alpha) =>
            1f - SimMath.Clamp01((Math.Abs(alpha) - Frame.BoostFadeAlpha) / Math.Max(Frame.LeadingEdgeStart - Frame.BoostFadeAlpha, 0.01f));

        /// <summary>
        /// How thrust falls off in thinner air: the density ratio to sea level to the 0.75, and from <see cref="ThinAir"/> up, where it
        /// goes with the square of what is left, so a jet runs out of climb (owner, 2026-12-30: the rate jet got past 90,000 ft).
        /// </summary>
        public static float Lapse(float density) => MathF.Pow(Math.Max(density, ThinAir) / Atmosphere.SeaLevelDensity, 0.75f)
            * MathF.Pow(Math.Min(density / ThinAir, 1f), 2f);

        /// <summary>kg/m³: the air at 11 km (36,000 ft), where the temperature stops falling.</summary>
        private const float ThinAir = 0.36391f;

        private void Engine(float dt)
        {
            // Trigger released = cruise, first 60% of travel climbs to full dry thrust, the rest lights the burner.
            // Below 0 it winds back to idle at -1; past that only the speed brake opens further (Forces).
            float t = SimMath.Clamp(Input.Throttle, -1f, 1f);
            float want = t < 0f ? SimMath.Lerp(Fbw.CruiseThrottle, 0.05f, -t)
                       : t < 0.6f ? SimMath.Lerp(Fbw.CruiseThrottle, 1f, t / 0.6f) : 1f + (t - 0.6f) / 0.4f;
            Power += (want - Power) * (1f - MathF.Exp(-dt / Frame.SpoolTime * 2.2f));
        }

        // ------------------------------------------------------------------ fly-by-wire

        private float Shape(float x) => MathF.Sign(x) * MathF.Pow(Math.Min(Math.Abs(x), 1f), Fbw.StickExpo);

        /// <summary>
        /// Stick in, surfaces out. Pitch asks for g, roll asks for a roll rate, and everything else
        /// (coordinating every turn, trim, staying out of the stall) is done here. It knows the airframe and solves for the
        /// deflections that give the wanted response; the surfaces still have limits, so at low speed it runs out.
        /// </summary>
        private void FlightComputer(Air a, float dt)
        {
            var c = Fbw;
            var f = Frame;
            float smooth = 1f - MathF.Exp(-dt / Math.Max(c.StickSmoothing, 1e-3f));
            _pitch += (Shape(Input.Pitch) - _pitch) * smooth;
            _roll += (Shape(Input.Roll) - _roll) * smooth;

            float v = Math.Max(a.Speed, 15f);
            float q = Math.Max(a.Q, 60f);
            float qs = q * f.WingArea;
            float upDot = Up.Y, rightDot = Right.Y; // gravity along the body axes is -g times these
            float level = MathF.Sqrt(upDot * upDot + rightDot * rightDot); // cosine of the nose's climb angle
            float bank = MathF.Atan2(-rightDot, upDot); // right wing down is positive
            // Limiter off: the alpha limit opens up past the stall (a pilot's override, as the F-16's MPO switch), which only
            // matters below the speed where the wing runs out of lift before the g limit. Above it the extra g comes in below.
            float maxAlpha = Input.OverPull ? Math.Max(c.OverAlpha, c.MaxAlpha) : PullLimit;
            float highAlpha = SimMath.Clamp01(a.Alpha / Math.Max(c.MaxAlpha, 0.05f));

            // --- Pitch: g request. Stick centred holds the flight path, including in an ordinary banked turn.
            float hold = HoldG();
            float wantG = _pitch >= 0f ? SimMath.Lerp(hold, Math.Max(c.MaxG, hold), _pitch) : SimMath.Lerp(hold, Math.Min(c.MinG, hold), -_pitch);
            RequestedG = wantG;

            // The alpha that makes that g, never past the limit.
            float normal = wantG * SimMath.G * Mass / qs;
            // Harness probe (slow-flight penalty): the alpha limit shrinks below SlowAlphaQ1 Pa, to SlowAlphaShare of it at SlowAlphaQ0.
            if (SimConfig.SlowAlphaQ1 > 0f)
                maxAlpha *= SimMath.Lerp(SimConfig.SlowAlphaShare, 1f, SimMath.Clamp01((q - SimConfig.SlowAlphaQ0) / Math.Max(SimConfig.SlowAlphaQ1 - SimConfig.SlowAlphaQ0, 1f)));
            float alphaWant = SimMath.Clamp(f.AngleFor(normal), c.MinAlpha, maxAlpha);
            // Limiter off and fast: more g than the limit, but only up to the ordinary alpha limit, so the extra g alone never
            // stalls the wing. Held until the speed is gone, the line above takes over and it does stall.
            if (Input.OverPull && _pitch > 0f)
            {
                float overG = SimMath.Lerp(hold, Math.Max(c.MaxG * c.OverG, hold), _pitch);
                float overAlpha = Math.Min(f.AngleFor(overG * SimMath.G * Mass / qs), Math.Min(c.MaxAlpha, maxAlpha));
                if (overAlpha > alphaWant) { alphaWant = overAlpha; RequestedG = overG; }
            }
            // Harness probe (departure): pulling hard below DepartSpeed x the 1 g stall speed, the jet departs and the
            // computer unloads it for DepartTime: the nose drops and no pull is answered until it has flown out.
            if (SimConfig.DepartSpeed > 0f)
            {
                float stall = MathF.Sqrt(2f * Mass * SimMath.G / Math.Max(a.Density * f.WingArea * LiftCoefficient(c.MaxAlpha), 1e-3f));
                if (Departed <= 0f && a.Speed < SimConfig.DepartSpeed * stall && alphaWant > 0.8f * maxAlpha) Departed = SimConfig.DepartTime;
                if (Departed > 0f) { Departed -= StepTime; alphaWant = 0f; }
            }
            // The pitch rate that keeps alpha steady while the path curves as it does now, plus enough to move alpha there.
            float cosA = MathF.Cos(a.Alpha), sinA = MathF.Sin(a.Alpha);
            float acrossPath = AcrossPath(a);
            // Approach that alpha no faster than the elevator can stop the nose: braking with a share of its authority, after
            // the time it takes to swing over to do so. Slow, it is weak and that swing is long, so a big change (a full push
            // from trim) would otherwise overshoot and wobble; fast, the plain sharpness is the gentler of the two.
            float alphaError = alphaWant - a.Alpha;
            float brake = c.PitchBrakeShare * qs * f.Chord * f.Cmde.At(a.Alpha) * f.SurfaceLimit / f.PitchInertia;
            float swing = c.PitchBrakeShare * f.SurfaceLimit / f.SurfaceRate;
            // Slow, the tail is weak and takes as long to swing over as the whole correction does, so an answer as sharp as at
            // speed throws the nose past and back: a tap of the pull bounced it by 10° or more. There the nose answers more
            // gently instead and stops where it is put (owner, 2026-12-30). Limiter off keeps its full sharpness.
            float steady = c.SharpFrom <= 0f || Input.OverPull ? 1f : SimMath.Clamp(brake / c.PitchBrakeShare / c.SharpFrom, c.SlowSharpness, 1f);
            float alphaRate = MathF.Sign(alphaError) * Math.Min(c.PitchSharpness * steady * Math.Abs(alphaError),
                brake * (MathF.Sqrt(swing * swing + 2f * Math.Abs(alphaError) / brake) - swing));
            // Past the alpha limit (limiter off) the nose is heavy: it gets to the limit as ever, then only creeps on toward the
            // stall, so there is time to feel it and let go.
            if (Input.OverPull && alphaWant > c.MaxAlpha)
                alphaRate = Math.Min(alphaRate, c.PastLimitRate + c.PitchSharpness * steady * Math.Max(c.MaxAlpha - a.Alpha, 0f));
            float pitchRateWant = SimMath.Clamp(acrossPath / v + alphaRate, -1.6f, 2.2f);

            // --- Roll: rate request about the flight path, so rolling doesn't swap alpha for sideslip.
            float rollWant = _roll * c.RollRate * (0.45f + 0.55f * SimMath.Clamp01(a.Q / 4000f)) * (1f - 0.45f * highAlpha);
            // Hands off: drift back to wings level from ordinary banks, and keep steep ones.
            float handsOff = SimMath.Clamp01(1f - Math.Abs(Input.Roll) * 12f) * SimMath.Clamp01(1f - Math.Abs(Input.Pitch) * 5f);
            float shallow = SimMath.Clamp01((c.LevelMaxBank - Math.Abs(bank)) / Math.Max(c.LevelMaxBank * 0.25f, 0.01f));
            rollWant -= bank * c.LevelStrength * handsOff * shallow * SimMath.Clamp01((level - 0.4f) / 0.3f);
            // A coordinated roll at angle of attack is also a yaw (about the flight path, not the nose), and with no rudder
            // pedal the flight computer has to make all of it. The rudder holds two steady loads: the yaw rate itself against
            // the jet's yaw damping, and the twist of rolling while pitching (inertia coupling). Keep the roll within what a
            // share of the rudder can hold; past that, sideslip builds and the jet rocks.
            float qbNow = Math.Max(a.Q, 60f) * f.WingArea * f.Span;
            float rudderMax = qbNow * f.Cndr.At(a.Alpha) * f.SurfaceLimit;
            float pitching = Math.Max(Math.Abs(PitchRate), Math.Abs(pitchRateWant));
            float coupling = Math.Abs(f.PitchInertia - f.RollInertia);
            float damping = qbNow * f.Span / (2f * v) * Math.Abs(f.Cnr.At(a.Alpha)) * Math.Abs(sinA);
            float steadyMax = rudderMax * c.CouplingShare;
            float need = (coupling * pitching + damping) * Math.Abs(rollWant);
            if (need > steadyMax)
            {
                // The pull gives way first, as a pilot unloads to roll, down to MinRollPull of itself; then the roll does.
                float pullFit = coupling > 0f ? (steadyMax / Math.Abs(rollWant) - damping) / coupling : pitching;
                float ease = SimMath.Clamp(pullFit / Math.Max(pitching, 1e-3f), c.MinRollPull, 1f);
                pitchRateWant *= ease;
                pitching *= ease;
                float rollFit = steadyMax / Math.Max(coupling * pitching + damping, 1f);
                float rollEased = Math.Sign(rollWant) * Math.Min(Math.Abs(rollWant), Math.Max(rollFit, c.MinCoupledRoll));
                rollWant = rollEased;
            }
            float load = Math.Min((coupling * pitching + damping) * Math.Abs(rollWant), rudderMax);

            // Start and stop rolls no faster than the rudder can swing the nose with them, or sideslip builds and the jet
            // rocks (Dutch roll). Speeding a roll up adds to the steady load, so only what is left of the rudder is free for
            // it; slowing one down sheds that load, so the whole share is.
            bool slowing = Math.Abs(rollWant) < Math.Abs(_rollCmd) || rollWant * _rollCmd < 0f;
            float yawAvailable = (slowing ? rudderMax * c.RudderShare : Math.Max(rudderMax * c.RudderShare - load, rudderMax * 0.1f)) / f.YawInertia;
            float rollAccelMax = Math.Max(yawAvailable / Math.Max(Math.Abs(sinA), 0.02f), c.MinRollAccel);
            _rollCmd += SimMath.Clamp(rollWant - _rollCmd, -rollAccelMax * dt, rollAccelMax * dt);
            rollWant = _rollCmd;
            float rollRateWant = rollWant * cosA;

            // --- Yaw: no sideslip, ever. There is no rudder pedal: the computer coordinates every turn and roll.
            // Too slow, or deep in a stall: the rudder can't hold sideslip there, and chasing it only pins the rudder.
            // Fade the sideslip loop out and just damp the yaw.
            float authority = SimMath.Clamp01((a.Q - c.YawFadeQ) / c.YawFadeQ)
                            * SimMath.Clamp01((f.Lift.CriticalAngle + 0.39f - Math.Abs(a.Alpha)) / 0.25f);
            float sideAccel = f.CY(a.Aero) * qs / Mass - SimMath.G * rightDot;
            // Correcting stray sideslip swings the nose at no more than a steady, readable rate.
            // Slow, the rudder is weak: no faster than it can stop the nose again, as in pitch, or it swings past and wags.
            float yawBrake = Math.Max(c.YawBrakeShare * rudderMax / f.YawInertia, 1e-3f);
            float yawSwing = c.YawBrakeShare * f.SurfaceLimit / f.SurfaceRate;
            float betaRateMax = Math.Min(c.SlipCorrectionRate, yawBrake * (MathF.Sqrt(yawSwing * yawSwing + 2f * Math.Abs(a.Beta) / yawBrake) - yawSwing));
            float betaRateWant = SimMath.Clamp(c.SlipSharpness * 1.5f * -a.Beta, -betaRateMax, betaRateMax);
            float yawRateWant = authority * (rollWant * cosA * sinA + sideAccel / v - betaRateWant) / Math.Max(cosA, 0.3f);

            // --- Inner loop: the deflections that give the wanted angular accelerations.
            float qc = qs * f.Chord, qb = qs * f.Span;
            Vector3 gyro = Vector3.Cross(Rates, new Vector3(f.PitchInertia, f.YawInertia, f.RollInertia) * Rates);
            float pitchMoment = f.PitchInertia * c.RateSharpness * steady * (pitchRateWant - PitchRate) - gyro.X;
            float yawMoment = f.YawInertia * c.RateSharpness * 0.6f * (yawRateWant - YawRate) + gyro.Y;
            float rollMoment = f.RollInertia * c.RollSharpness * (rollRateWant - RollRate) - gyro.Z;
            // What the jet's own coefficients leave for each surface to make, the other surfaces where they are now.
            var aero = a.Aero;
            Elevator = Move(Elevator, (pitchMoment / qc - f.Cm(aero)) / Math.Max(f.ElevatorPower(a.Alpha, Stall), 0.01f), dt);
            aero.Aileron = Aileron;
            Rudder = Move(Rudder, (yawMoment / qb - f.Cn(aero)) / Math.Max(f.Cndr.At(a.Alpha), 0.01f), dt);
            aero.Aileron = 0f; aero.Rudder = Rudder;
            Aileron = Move(Aileron, (rollMoment / qb - f.Cl(aero)) / Math.Max(f.AileronPower(a.Alpha, Stall), 0.005f), dt);
            // Without StallControl the stick moves a stalled jet's weakened elevator and ailerons straight.
            if (InStall && c.StallControl < 0.5f)
            {
                Elevator = Move(Elevator, _pitch * f.SurfaceLimit, dt);
                Aileron = Move(Aileron, _roll * f.SurfaceLimit, dt);
            }
        }

        /// <summary>The g the stick asks for when centred: what holds the flight path, including in an ordinary banked turn.</summary>
        public float HoldG()
        {
            float upDot = Up.Y, rightDot = Right.Y;
            float level = MathF.Sqrt(upDot * upDot + rightDot * rightDot);
            float bank = MathF.Atan2(-rightDot, upDot), cosBank = MathF.Cos(bank);
            float turnHelp = SimMath.Clamp01((1.2f - Math.Abs(bank)) / 0.4f); // fades from 46° to 69° of bank
            return level * SimMath.Lerp(cosBank, 1f / Math.Max(cosBank, 0.35f), turnHelp);
        }

        private float Move(float now, float want, float dt)
        {
            want = SimMath.Clamp(want, -Frame.SurfaceLimit, Frame.SurfaceLimit);
            float max = Frame.SurfaceRate * dt;
            return now + SimMath.Clamp((want - now) * Math.Min(1f, 60f * dt), -max, max);
        }
    }
}
