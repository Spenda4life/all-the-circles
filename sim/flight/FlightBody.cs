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
        private float _stallTime, _stallSide; // the stall latch (ControlState)

        /// <summary>The flight computer's memory: surface positions and filtered requests. With the public state above it is
        /// everything a step depends on, so a copy of the body that is given both flies on exactly as the original.</summary>
        public struct ControlState
        {
            public float Elevator, Aileron, Rudder, Pitch, Roll, RollCmd;
            /// <summary>The stall latch: seconds since the flow separated (0 = attached; below 0, how long the wing has been in the deep
            /// buffet between the alpha limit and the stall), and the wing that went first (-1 left, +1 right).</summary>
            public float StallTime, StallSide;
        }

        public ControlState Controls
        {
            get => new ControlState
            {
                Elevator = Elevator, Aileron = Aileron, Rudder = Rudder, Pitch = _pitch, Roll = _roll, RollCmd = _rollCmd,
                StallTime = _stallTime, StallSide = _stallSide,
            };
            set
            {
                Elevator = value.Elevator; Aileron = value.Aileron; Rudder = value.Rudder;
                _pitch = value.Pitch; _roll = value.Roll; _rollCmd = value.RollCmd;
                _stallTime = value.StallTime; _stallSide = value.StallSide;
            }
        }

        // Readouts from the last step
        public float Alpha { get; private set; }
        public float Beta { get; private set; }
        public float G { get; private set; } = 1f;
        public float Mach { get; private set; }
        public float Buffet { get; private set; } // 0..1, shake as the wing nears its limit
        public float RequestedG { get; private set; }
        public float TurnRate { get; private set; } // rad/s, how fast the flight path is curving
        /// <summary>0..1: how far the wing is into the stall (0 attached flow, 1 a flat plate). Over the limit only with
        /// <see cref="PilotInput.OverPull"/>; the big wing vapour follows it.</summary>
        public float Stall { get; private set; }
        /// <summary>0..1: alpha past the flight computer's own limit (by more than <see cref="LimitMargin"/>), toward the stall
        /// angle. With the limiter on it stays 0, but for a jet that has run out of speed.</summary>
        public float PastLimit { get; private set; }
        public const float LimitMargin = 0.026f; // rad, 1.5°
        /// <summary>
        /// Stalled: alpha went past the stall angle and the flow has not come back yet (alpha and sideslip under <see cref="Airframe.RecoverAlpha"/>
        /// and faster than <see cref="Airframe.RecoverSpeed"/> x the 1 g stall speed). The flight computer has no say in pitch
        /// here: the stick moves the weakened elevator directly, and the physics decides where the jet goes.
        /// </summary>
        public bool InStall => _stallTime > 0f;
        /// <summary>rad: where the flow lets go. With <see cref="StallTuning.Gradual"/> that is well past <see cref="Airframe.StallAngle"/>,
        /// so the lift curve, which is the same either way, has already sagged by then.</summary>
        public float BreakAngle => StallTuning.On ? Math.Max(Frame.StallAngle, StallTuning.BreakAlpha) : Frame.StallAngle;
        private static float SetIn => StallTuning.On ? StallTuning.Ease : 0f;
        private static float Smooth(float t) { t = SimMath.Clamp01(t); return t * t * (3f - 2f * t); }
        /// <summary>
        /// 0..1, the stall horn, only with the limiter off (<see cref="PilotInput.OverPull"/>): the limiter's own full pull sits
        /// at the alpha limit, which is no reason to warn. From <see cref="FlyByWire.StallWarnAlpha"/>, well before that limit,
        /// rising to 0.85 at the stall angle; 1 in the stall.
        /// </summary>
        public float StallWarning { get; private set; }

        /// <summary>
        /// The speed of the best turn here and now: the slowest at which the wing can still make the full g. Slower, the wing
        /// runs out of lift; faster, the g limit makes the circle wider.
        /// </summary>
        public float BestTurnSpeed => MathF.Sqrt(2f * Mass * SimMath.G * Fbw.MaxG /
            Math.Max(Atmosphere.Density(Position.Y) * Frame.WingArea * LiftCoefficient(Fbw.MaxAlpha), 0.01f));

        public float Speed => Velocity.Length();
        /// <summary>m/s²: what the speed brake alone takes off the speed right now.</summary>
        public float BrakeDeceleration => Input.Brake <= 0f ? 0f
            : 0.5f * Atmosphere.Density(Position.Y) * Velocity.LengthSquared() * Frame.BrakeArea * Input.Brake / Mass;
        /// <summary>kg of weapons on board (missiles, flares). The match sets it from the loadout; it drops as they're used.</summary>
        /// <summary>Harness probe: seconds left of a departure (SimConfig.DepartSpeed).</summary>
        public float Departed;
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
            _stallTime = _stallSide = 0f;
            StallWarning = 0f;
            Power = Fbw.CruiseThrottle;
            // Start trimmed: nose up just enough to carry the weight.
            float q = 0.5f * Atmosphere.Density(position.Y) * speed * speed;
            float alpha = SimMath.Clamp(Mass * SimMath.G / Math.Max(q * Frame.WingArea * Frame.LiftSlope, 1f), 0f, Fbw.MaxAlpha);
            Rotation = SimMath.RotateLocal(Rotation, Quaternion.CreateFromAxisAngle(SimMath.Right, -alpha));
        }

        /// <summary>One fixed step of <see cref="StepTime"/>.</summary>
        public void Step()
        {
            const float dt = StepTime;
            Air air = Sample();
            StallLatch(air, dt);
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
            Sample();
            G = g;
        }

        // ------------------------------------------------------------------ air data

        private struct Air
        {
            public Vector3 V;      // velocity in body axes
            public float Speed, Q; // m/s, dynamic pressure
            public float Alpha, Beta, Mach, Density;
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
            Buffet = BuffetAt(a.Alpha) * SimMath.Clamp01(a.Q / 3000f);
            Stall = Stalled(a.Alpha);
            // From just past the limit: the flight computer overshoots it by up to about 1° on its own, which is no stall.
            float past = Fbw.MaxAlpha + LimitMargin;
            PastLimit = SimMath.Clamp01((Math.Abs(a.Alpha) - past) / Math.Max(BreakAngle - past, 0.01f));
            return a;
        }

        /// <summary>
        /// The hysteresis: the flow lets go past the stall angle and comes back only far below it, with flying speed.
        /// Which wing goes first follows the roll or sideslip already there; with neither, where the jet is decides.
        /// </summary>
        private void StallLatch(Air a, float dt)
        {
            var f = Frame;
            if (_stallTime <= 0f)
            {
                // The deep buffet's clock, for the wing rock: it runs back from 0 while alpha is past the limit.
                _stallTime = StallTuning.On && PastLimit > 0f ? _stallTime - dt : 0f;
                if (a.Alpha > BreakAngle && a.Speed > 1f)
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
                if (_stallTime >= f.StallMinTime + SetIn && Math.Abs(a.Alpha) < f.RecoverAlpha && Math.Abs(a.Beta) < f.RecoverAlpha && (a.Speed > f.RecoverSpeed * stallSpeed || StallTuning.On && _stallTime > StallTuning.LongestHang)) _stallTime = _stallSide = 0f;
            }
            float warnAt = Math.Min(Fbw.StallWarnAlpha, BreakAngle - 0.01f);
            StallWarning = !Input.OverPull ? 0f : InStall ? 1f : 0.85f * SimMath.Clamp01((a.Alpha - warnAt) / (BreakAngle - warnAt));
        }

        // ------------------------------------------------------------------ aerodynamics

        /// <summary>Attached flow up to the stall, blending into a flat plate beyond it. Works at any angle.</summary>
        public float LiftCoefficient(float alpha)
        {
            float s = Stalled(alpha);
            return (1f - s) * Frame.LiftSlope * alpha + s * 1.05f * MathF.Sin(2f * alpha);
        }

        private float Stalled(float alpha) => 1f / (1f + MathF.Exp(-(Math.Abs(alpha) - Frame.StallAngle) * 28f));

        /// <summary>0 below the angle where the wing starts losing its suction, 1 at the alpha limit: the shake that says
        /// the pull is costing speed (the drag rise starts with it).</summary>
        public float BuffetAt(float alpha) =>
            SimMath.Clamp01((Math.Abs(alpha) - Frame.SuctionLossStart) / Math.Max(Fbw.MaxAlpha - Frame.SuctionLossStart, 0.01f));

        /// <summary>How much of its leading-edge suction the wing has lost: 0 up to the start, 1 from the full angle (smoothstep).</summary>
        private float SuctionLoss(float alpha)
        {
            float t = SimMath.Clamp01((Math.Abs(alpha) - Frame.SuctionLossStart) / Math.Max(Frame.SuctionLossFull - Frame.SuctionLossStart, 0.01f));
            return t * t * (3f - 2f * t);
        }

        /// <summary>Drag due to lift: the parabola, blending toward the flat-plate CL tan(alpha) as the suction goes.</summary>
        public float LiftDragCoefficient(float alpha, float cl)
        {
            float parabola = Frame.InducedDrag * cl * cl;
            float plate = Math.Max(parabola, Math.Abs(cl * MathF.Tan(Math.Min(Math.Abs(alpha), 1.2f))));
            return SimMath.Lerp(parabola, plate, SuctionLoss(alpha));
        }

        /// <summary>The whole drag coefficient: zero-lift, stores, wave, drag due to lift (or the stalled wing's), sideslip.</summary>
        public float DragCoefficient(float alpha, float beta, float mach, float cl) => DragCoefficient(alpha, beta, mach, cl, Stalled(alpha));

        /// <summary>The same with the share of separated flow <paramref name="s"/> given (1 all through a stall).</summary>
        private float DragCoefficient(float alpha, float beta, float mach, float cl, float s)
        {
            var f = Frame;
            float sin = MathF.Sin(alpha);
            float wave = f.WaveDrag * SimMath.Clamp01((mach - 0.88f) / 0.25f) * (1f - 0.35f * SimMath.Clamp01((mach - 1.15f) / 0.8f));
            return f.ZeroLiftDrag + StoresDrag + wave + (1f - s) * LiftDragCoefficient(alpha, cl) + s * 1.8f * sin * sin
                 + f.SideDrag * beta * beta;
        }

        private void Forces(Air a, out Vector3 force, out Vector3 moment)
        {
            var f = Frame;
            force = new Vector3(0, 0, Thrust(a.Density, a.Mach, a.Alpha));
            moment = Vector3.Zero;
            if (a.Speed < 1f) return;

            float qs = a.Q * f.WingArea;
            // Stalled, the flow stays separated whatever the alpha: a weakened flat plate, with the flat plate's drag.
            bool stalled = InStall;
            // How much of that has set in: all at once, or over a moment (StallTuning.Ease).
            float gone = !stalled ? 0f : StallTuning.On ? Smooth(_stallTime / Math.Max(StallTuning.Ease, 0.01f)) : 1f;
            float cl = SimMath.Lerp(LiftCoefficient(a.Alpha), f.StallLift * 1.05f * MathF.Sin(2f * a.Alpha), gone);
            float cd = DragCoefficient(a.Alpha, a.Beta, a.Mach, cl, SimMath.Lerp(Stalled(a.Alpha), 1f, gone)) + f.BrakeArea / f.WingArea * Input.Brake;
            Vector3 wind = a.V / a.Speed;
            // Lift acts across the flow in the plane of symmetry. Side force acts across the flow along the wings.
            Vector3 lift = new Vector3(0, MathF.Cos(a.Alpha), MathF.Sin(a.Alpha));
            Vector3 side = SimMath.SafeNormalize(SimMath.Right - wind * wind.X, SimMath.Right);
            force += qs * (-cd * wind + cl * lift - f.SideSlope * MathF.Sin(a.Beta) * side);

            float lateral = f.Span / (2f * Math.Max(a.Speed, 15f)), longitudinal = f.Chord / (2f * Math.Max(a.Speed, 15f));
            // Stalled: the tail and ailerons are in the wing's dead wake, one wing goes first (a roll that dies away) and the
            // nose falls. The wing is dead, so sideslip doesn't roll the jet either: it would carry the drop on to inverted.
            float deep = stalled ? MathF.Exp(-Math.Max(_stallTime - SetIn, 0f) / Math.Max(f.WingDropTime, 0.05f)) : 0f;
            float elevator = f.ElevatorPower * Elevator * (stalled ? f.StallElevator : 1f);
            float aileron = f.AileronPower * Aileron * (stalled ? f.StallAileron : 1f);
            float pitch = qs * f.Chord * (f.PitchStability * MathF.Sin(a.Alpha) + f.PitchDamping * PitchRate * longitudinal + elevator);
            float yaw = qs * f.Span * (f.YawStability * MathF.Sin(a.Beta) + f.YawDamping * YawRate * lateral + f.RudderPower * Rudder);
            float roll = qs * f.Span * ((stalled ? 0f : f.RollFromSlip) * MathF.Sin(a.Beta) + f.RollDamping * RollRate * lateral + aileron + f.WingDrop * _stallSide * deep * gone + WingRock(a.Alpha));
            moment = new Vector3(-pitch, yaw, -roll);
            if (stalled)
            {
                // The nose falls toward the ground whatever the bank (a push when level, a slice sideways on a wing tip), easing
                // off as it nears the dive. It lasts until the flow may come back; then the tail swings the nose onto the
                // flight path, so alpha is small and the flow does.
                Vector3 down = Vector3.Transform(-SimMath.Up, Quaternion.Conjugate(Rotation));
                float left = _stallTime < f.StallMinTime + SetIn ? SimMath.Clamp01((MathF.Sin(f.StallDive) - down.Z) / 0.35f) : 0f;
                moment += qs * f.Chord * f.StallPitchBreak * left * gone * Vector3.Cross(SimMath.Forward, down);
            }
        }

        /// <summary>Between the alpha limit and the stall the wings take turns losing lift: a slow rock that grows toward the
        /// stall, and decides which one goes first.</summary>
        private float WingRock(float alpha) => _stallTime >= 0f ? 0f
            : StallTuning.Rock * PastLimit * MathF.Sin(_stallTime * StallTuning.RockRate * MathF.Tau) * Math.Sign(-alpha);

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
            1f - SimMath.Clamp01((Math.Abs(alpha) - Frame.BoostFadeAlpha) / Math.Max(Frame.SuctionLossStart - Frame.BoostFadeAlpha, 0.01f));

        /// <summary>How thrust falls off in thinner air: the density ratio to sea level to the 0.75.</summary>
        public static float Lapse(float density) => MathF.Pow(density / Atmosphere.SeaLevelDensity, 0.75f);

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
            float maxAlpha = Input.OverPull ? Math.Max(c.OverAlpha, c.MaxAlpha) : c.MaxAlpha;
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
            float alphaWant = SimMath.Clamp(normal / (f.LiftSlope + f.ZeroLiftDrag), c.MinAlpha, maxAlpha);
            // Limiter off and fast: more g than the limit, but only up to the ordinary alpha limit, so the extra g alone never
            // stalls the wing. Held until the speed is gone, the line above takes over and it does stall.
            if (Input.OverPull && _pitch > 0f)
            {
                float overG = SimMath.Lerp(hold, Math.Max(c.MaxG * c.OverG, hold), _pitch);
                float overAlpha = Math.Min(overG * SimMath.G * Mass / qs / (f.LiftSlope + f.ZeroLiftDrag), Math.Min(c.MaxAlpha, maxAlpha));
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
            float acrossPath = LiftCoefficient(a.Alpha) * qs / Mass + Thrust(a.Density, a.Mach, a.Alpha) * sinA / Mass - SimMath.G * (upDot * cosA + Forward.Y * sinA);
            // Approach that alpha no faster than the elevator can stop the nose: braking with a share of its authority, after
            // the time it takes to swing over to do so. Slow, it is weak and that swing is long, so a big change (a full push
            // from trim) would otherwise overshoot and wobble; fast, the plain sharpness is the gentler of the two.
            float alphaError = alphaWant - a.Alpha;
            float brake = c.PitchBrakeShare * qs * f.Chord * f.ElevatorPower * f.SurfaceLimit / f.PitchInertia;
            float swing = c.PitchBrakeShare * f.SurfaceLimit / f.SurfaceRate;
            float alphaRate = MathF.Sign(alphaError) * Math.Min(c.PitchSharpness * Math.Abs(alphaError),
                brake * (MathF.Sqrt(swing * swing + 2f * Math.Abs(alphaError) / brake) - swing));
            // Past the alpha limit (limiter off) the nose is heavy: it gets to the limit as ever, then only creeps on toward the
            // stall, so there is time to feel it and let go.
            if (StallTuning.On && alphaWant > c.MaxAlpha)
                alphaRate = Math.Min(alphaRate, StallTuning.Creep + c.PitchSharpness * Math.Max(c.MaxAlpha - a.Alpha, 0f));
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
            float rudderMax = qbNow * f.RudderPower * f.SurfaceLimit;
            float pitching = Math.Max(Math.Abs(PitchRate), Math.Abs(pitchRateWant));
            float coupling = Math.Abs(f.PitchInertia - f.RollInertia);
            float damping = qbNow * f.Span / (2f * v) * Math.Abs(f.YawDamping) * Math.Abs(sinA);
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
            float steady = Math.Min((coupling * pitching + damping) * Math.Abs(rollWant), rudderMax);

            // Start and stop rolls no faster than the rudder can swing the nose with them, or sideslip builds and the jet
            // rocks (Dutch roll). Speeding a roll up adds to the steady load, so only what is left of the rudder is free for
            // it; slowing one down sheds that load, so the whole share is.
            bool slowing = Math.Abs(rollWant) < Math.Abs(_rollCmd) || rollWant * _rollCmd < 0f;
            float yawAvailable = (slowing ? rudderMax * c.RudderShare : Math.Max(rudderMax * c.RudderShare - steady, rudderMax * 0.1f)) / f.YawInertia;
            float rollAccelMax = Math.Max(yawAvailable / Math.Max(Math.Abs(sinA), 0.02f), c.MinRollAccel);
            _rollCmd += SimMath.Clamp(rollWant - _rollCmd, -rollAccelMax * dt, rollAccelMax * dt);
            rollWant = _rollCmd;
            float rollRateWant = rollWant * cosA;

            // --- Yaw: no sideslip, ever. There is no rudder pedal: the computer coordinates every turn and roll.
            // Too slow, or deep in a stall: the rudder can't hold sideslip there, and chasing it only pins the rudder.
            // Fade the sideslip loop out and just damp the yaw.
            float authority = SimMath.Clamp01((a.Q - c.YawFadeQ) / c.YawFadeQ)
                            * SimMath.Clamp01((f.StallAngle + 0.35f - Math.Abs(a.Alpha)) / 0.25f);
            float sideAccel = -f.SideSlope * MathF.Sin(a.Beta) * qs / Mass - SimMath.G * rightDot;
            // Correcting stray sideslip swings the nose at no more than a steady, readable rate.
            float betaRateWant = SimMath.Clamp(c.SlipSharpness * 1.5f * -a.Beta, -c.SlipCorrectionRate, c.SlipCorrectionRate);
            float yawRateWant = authority * (rollWant * cosA * sinA + sideAccel / v - betaRateWant) / Math.Max(cosA, 0.3f);

            // --- Inner loop: the deflections that give the wanted angular accelerations.
            float qc = qs * f.Chord, qb = qs * f.Span;
            float lon = f.Chord / (2f * v), lat = f.Span / (2f * v);
            Vector3 gyro = Vector3.Cross(Rates, new Vector3(f.PitchInertia, f.YawInertia, f.RollInertia) * Rates);
            float pitchMoment = f.PitchInertia * c.RateSharpness * (pitchRateWant - PitchRate) - gyro.X;
            float yawMoment = f.YawInertia * c.RateSharpness * 0.6f * (yawRateWant - YawRate) + gyro.Y;
            float rollMoment = f.RollInertia * c.RollSharpness * (rollRateWant - RollRate) - gyro.Z;
            Elevator = Move(Elevator, (pitchMoment / qc - f.PitchStability * sinA - f.PitchDamping * PitchRate * lon) / f.ElevatorPower, dt);
            Rudder = Move(Rudder, (yawMoment / qb - f.YawStability * MathF.Sin(a.Beta) - f.YawDamping * YawRate * lat) / f.RudderPower, dt);
            Aileron = Move(Aileron, (rollMoment / qb - f.RollFromSlip * MathF.Sin(a.Beta) - f.RollDamping * RollRate * lat) / f.AileronPower, dt);
            // Stalled: the computer has no say. The stick moves the weakened elevator and ailerons straight, too weak
            // to stop the wing or the nose from falling.
            if (InStall)
            {
                Elevator = Move(Elevator, _pitch * f.SurfaceLimit, dt);
                Aileron = Move(Aileron, _roll * f.SurfaceLimit, dt);
            }
        }

        /// <summary>The g the stick asks for when centred: what holds the flight path, including in an ordinary banked turn.</summary>
        private float HoldG()
        {
            float upDot = Up.Y, rightDot = Right.Y;
            float level = MathF.Sqrt(upDot * upDot + rightDot * rightDot);
            float bank = MathF.Atan2(-rightDot, upDot), cosBank = MathF.Cos(bank);
            float turnHelp = SimMath.Clamp01((1.2f - Math.Abs(bank)) / 0.4f); // fades from 46° to 69° of bank
            return level * SimMath.Lerp(cosBank, 1f / Math.Max(cosBank, 0.35f), turnHelp);
        }

        /// <summary>
        /// The pull (stick 0 to 1) that takes the wing to where it starts losing its suction, here and now, and no harder than
        /// the g limit: as hard as it turns before over-pulling starts to cost speed. The keyboard's pull key (issue #116).
        /// </summary>
        public float BuffetStick()
        {
            var c = Fbw;
            var f = Frame;
            float q = Math.Max(0.5f * Atmosphere.Density(Position.Y) * Velocity.LengthSquared(), 60f);
            // The flight computer's own sum: the g whose alpha it would ask for is the onset.
            float g = Math.Min(f.SuctionLossStart, c.MaxAlpha) * (f.LiftSlope + f.ZeroLiftDrag) * q * f.WingArea / (Mass * SimMath.G);
            float hold = HoldG(), top = Math.Max(c.MaxG, hold);
            float shaped = top > hold ? SimMath.Clamp01((g - hold) / (top - hold)) : 1f;
            return MathF.Pow(shaped, 1f / Math.Max(c.StickExpo, 0.1f));
        }

        private float Move(float now, float want, float dt)
        {
            want = SimMath.Clamp(want, -Frame.SurfaceLimit, Frame.SurfaceLimit);
            float max = Frame.SurfaceRate * dt;
            return now + SimMath.Clamp((want - now) * Math.Min(1f, 60f * dt), -max, max);
        }
    }
}
