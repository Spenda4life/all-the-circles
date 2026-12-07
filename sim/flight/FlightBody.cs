using System;
using System.Numerics;

namespace AllTheCircles.Sim.Flight
{
    /// <summary>What the pilot is asking for. Everything is -1..1 or 0..1; the flight computer does the rest.</summary>
    public struct PilotInput
    {
        public float Pitch;    // + pulls the nose up
        public float Roll;     // + rolls right
        public float Yaw;      // + nose right: a held button, so -1, 0 or 1
        public float Throttle; // 0 = cruise, up to 1 = full burner; the autopilot can go below 0, down to idle at -1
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
        public float Fuel;
        public PilotInput Input;

        // Filtered requests
        private float _pitch, _roll, _slip;
        private float _rollCmd;               // roll rate request after the coordination limit
        private float _betaRef, _betaRefRate; // the sideslip the yaw loop is steering along, and how fast it moves

        /// <summary>The flight computer's memory: surface positions and filtered requests. With the public state above it is
        /// everything a step depends on, so a copy of the body that is given both flies on exactly as the original.</summary>
        public struct ControlState
        {
            public float Elevator, Aileron, Rudder, Pitch, Roll, Slip, RollCmd, BetaRef, BetaRefRate;
        }

        public ControlState Controls
        {
            get => new ControlState
            {
                Elevator = Elevator, Aileron = Aileron, Rudder = Rudder, Pitch = _pitch, Roll = _roll, Slip = _slip,
                RollCmd = _rollCmd, BetaRef = _betaRef, BetaRefRate = _betaRefRate,
            };
            set
            {
                Elevator = value.Elevator; Aileron = value.Aileron; Rudder = value.Rudder;
                _pitch = value.Pitch; _roll = value.Roll; _slip = value.Slip;
                _rollCmd = value.RollCmd; _betaRef = value.BetaRef; _betaRefRate = value.BetaRefRate;
            }
        }

        // Readouts from the last step
        public float Alpha { get; private set; }
        public float Beta { get; private set; }
        public float G { get; private set; } = 1f;
        public float Mach { get; private set; }
        public float Buffet { get; private set; } // 0..1, shake as the wing nears its limit
        public float RequestedG { get; private set; }
        public float SlipRequest => _slip;
        public float TurnRate { get; private set; } // rad/s, how fast the flight path is curving

        /// <summary>
        /// The speed of the best turn here and now: the slowest at which the wing can still make the full g. Slower, the wing
        /// runs out of lift; faster, the g limit makes the circle wider.
        /// </summary>
        public float BestTurnSpeed => MathF.Sqrt(2f * Mass * SimMath.G * Fbw.MaxG /
            Math.Max(Atmosphere.Density(Position.Y) * Frame.WingArea * LiftCoefficient(Fbw.MaxAlpha), 0.01f));

        public float Speed => Velocity.Length();
        /// <summary>kg of weapons on board (missiles, flares). The match sets it from the loadout; it drops as they're used.</summary>
        public float StoresMass;
        /// <summary>Drag coefficient added by what hangs under the wings (missiles on their rails).</summary>
        public float StoresDrag;
        public float Mass => Frame.EmptyMass + Fuel + StoresMass;
        public Vector3 Forward => Vector3.Transform(SimMath.Forward, Rotation);
        public Vector3 Up => Vector3.Transform(SimMath.Up, Rotation);
        public Vector3 Right => Vector3.Transform(SimMath.Right, Rotation);
        public float PitchRate => -Rates.X;
        public float YawRate => Rates.Y;
        public float RollRate => -Rates.Z;
        public bool Burner => Power > 1.02f && Fuel > 0f;

        public FlightBody() { Fuel = Frame.MaxFuel; }

        public void Reset(Vector3 position, Vector3 forward, float speed)
        {
            Position = position;
            Rotation = SimMath.LookRotation(forward, SimMath.Up);
            Velocity = Vector3.Normalize(forward) * speed;
            Rates = Vector3.Zero;
            Elevator = Aileron = Rudder = _pitch = _roll = _slip = _rollCmd = _betaRef = _betaRefRate = 0f;
            Power = Fbw.CruiseThrottle;
            Fuel = Frame.MaxFuel;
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
            Buffet = SimMath.Clamp01((Math.Abs(a.Alpha) - Fbw.MaxAlpha * 0.65f) / (Fbw.MaxAlpha * 0.4f)) * SimMath.Clamp01(a.Q / 3000f);
            return a;
        }

        // ------------------------------------------------------------------ aerodynamics

        /// <summary>Attached flow up to the stall, blending into a flat plate beyond it. Works at any angle.</summary>
        public float LiftCoefficient(float alpha)
        {
            float s = Stalled(alpha);
            return (1f - s) * Frame.LiftSlope * alpha + s * 1.05f * MathF.Sin(2f * alpha);
        }

        private float Stalled(float alpha) => 1f / (1f + MathF.Exp(-(Math.Abs(alpha) - Frame.StallAngle) * 28f));

        private float DragCoefficient(float alpha, float beta, float mach, float cl)
        {
            var f = Frame;
            float s = Stalled(alpha), sin = MathF.Sin(alpha);
            float wave = f.WaveDrag * SimMath.Clamp01((mach - 0.88f) / 0.25f) * (1f - 0.35f * SimMath.Clamp01((mach - 1.15f) / 0.8f));
            return f.ZeroLiftDrag + StoresDrag + wave + (1f - s) * f.InducedDrag * cl * cl + s * 1.8f * sin * sin
                 + f.SideDrag * beta * beta;
        }

        private void Forces(Air a, out Vector3 force, out Vector3 moment)
        {
            var f = Frame;
            force = new Vector3(0, 0, Thrust(a.Density));
            moment = Vector3.Zero;
            if (a.Speed < 1f) return;

            float qs = a.Q * f.WingArea;
            float cl = LiftCoefficient(a.Alpha);
            float cd = DragCoefficient(a.Alpha, a.Beta, a.Mach, cl);
            Vector3 wind = a.V / a.Speed;
            // Lift acts across the flow in the plane of symmetry. Side force acts across the flow along the wings.
            Vector3 lift = new Vector3(0, MathF.Cos(a.Alpha), MathF.Sin(a.Alpha));
            Vector3 side = SimMath.SafeNormalize(SimMath.Right - wind * wind.X, SimMath.Right);
            force += qs * (-cd * wind + cl * lift - f.SideSlope * MathF.Sin(a.Beta) * side);

            float lateral = f.Span / (2f * Math.Max(a.Speed, 15f)), longitudinal = f.Chord / (2f * Math.Max(a.Speed, 15f));
            float pitch = qs * f.Chord * (f.PitchStability * MathF.Sin(a.Alpha) + f.PitchDamping * PitchRate * longitudinal + f.ElevatorPower * Elevator);
            float yaw = qs * f.Span * (f.YawStability * MathF.Sin(a.Beta) + f.YawDamping * YawRate * lateral + f.RudderPower * Rudder);
            float roll = qs * f.Span * (f.RollFromSlip * MathF.Sin(a.Beta) + f.RollDamping * RollRate * lateral + f.AileronPower * Aileron);
            moment = new Vector3(-pitch, yaw, -roll);
        }

        // ------------------------------------------------------------------ engine

        public float Thrust(float density)
        {
            if (Fuel <= 0f) return 0f;
            float lapse = MathF.Pow(density / Atmosphere.SeaLevelDensity, 0.75f);
            float dry = Frame.DryThrust * Math.Min(Power, 1f);
            return (dry + (Frame.BurnerThrust - Frame.DryThrust) * SimMath.Clamp01(Power - 1f)) * lapse;
        }

        private void Engine(float dt)
        {
            // Trigger released = cruise, first 60% of travel climbs to full dry thrust, the rest lights the burner.
            // There is no speed brake: below 0 (only the autopilot asks for it) the engine winds back to idle.
            float t = SimMath.Clamp(Input.Throttle, -1f, 1f);
            float want = t < 0f ? SimMath.Lerp(Fbw.CruiseThrottle, 0.05f, -t)
                       : t < 0.6f ? SimMath.Lerp(Fbw.CruiseThrottle, 1f, t / 0.6f) : 1f + (t - 0.6f) / 0.4f;
            Power += (want - Power) * (1f - MathF.Exp(-dt / Frame.SpoolTime * 2.2f));
            float flow = Frame.DryFuelFlow * Math.Min(Power, 1f) + (Frame.BurnerFuelFlow - Frame.DryFuelFlow) * SimMath.Clamp01(Power - 1f);
            Fuel = Math.Max(0f, Fuel - flow * dt);
        }

        // ------------------------------------------------------------------ fly-by-wire

        private float Shape(float x) => MathF.Sign(x) * MathF.Pow(Math.Min(Math.Abs(x), 1f), Fbw.StickExpo);

        /// <summary>
        /// Stick in, surfaces out. Pitch asks for g, roll asks for a roll rate, the shoulder buttons ask for a sideslip angle,
        /// and everything else (coordination, trim, staying out of the stall) is done here. It knows the airframe and solves
        /// for the deflections that give the wanted response; the surfaces still have limits, so at low speed it runs out.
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
            float highAlpha = SimMath.Clamp01(a.Alpha / Math.Max(c.MaxAlpha, 0.05f));

            // --- Pitch: g request. Stick centred holds the flight path, including in an ordinary banked turn.
            float cosBank = MathF.Cos(bank);
            float turnHelp = SimMath.Clamp01((1.2f - Math.Abs(bank)) / 0.4f); // fades from 46° to 69° of bank
            float hold = level * SimMath.Lerp(cosBank, 1f / Math.Max(cosBank, 0.35f), turnHelp);
            float wantG = _pitch >= 0f ? SimMath.Lerp(hold, Math.Max(c.MaxG, hold), _pitch) : SimMath.Lerp(hold, Math.Min(c.MinG, hold), -_pitch);
            RequestedG = wantG;

            // The alpha that makes that g, never past the limit.
            float normal = wantG * SimMath.G * Mass / qs;
            float alphaWant = SimMath.Clamp(normal / (f.LiftSlope + f.ZeroLiftDrag), c.MinAlpha, c.MaxAlpha);
            // The pitch rate that keeps alpha steady while the path curves as it does now, plus enough to move alpha there.
            float cosA = MathF.Cos(a.Alpha), sinA = MathF.Sin(a.Alpha);
            float acrossPath = LiftCoefficient(a.Alpha) * qs / Mass + Thrust(a.Density) * sinA / Mass - SimMath.G * (upDot * cosA + Forward.Y * sinA);
            // Approach that alpha no faster than the elevator can stop the nose: braking with a share of its authority, after
            // the time it takes to swing over to do so. Slow, it is weak and that swing is long, so a big change (a full push
            // from trim) would otherwise overshoot and wobble; fast, the plain sharpness is the gentler of the two.
            float alphaError = alphaWant - a.Alpha;
            float brake = c.PitchBrakeShare * qs * f.Chord * f.ElevatorPower * f.SurfaceLimit / f.PitchInertia;
            float swing = c.PitchBrakeShare * f.SurfaceLimit / f.SurfaceRate;
            float alphaRate = MathF.Sign(alphaError) * Math.Min(c.PitchSharpness * Math.Abs(alphaError),
                brake * (MathF.Sqrt(swing * swing + 2f * Math.Abs(alphaError) / brake) - swing));
            float pitchRateWant = SimMath.Clamp(acrossPath / v + alphaRate, -1.6f, 2.2f);

            // --- Roll: rate request about the flight path, so rolling doesn't swap alpha for sideslip.
            float rollWant = _roll * c.RollRate * (0.45f + 0.55f * SimMath.Clamp01(a.Q / 4000f)) * (1f - 0.45f * highAlpha);
            // Hands off: drift back to wings level from ordinary banks, and keep steep ones.
            float handsOff = SimMath.Clamp01(1f - Math.Abs(Input.Roll) * 12f) * SimMath.Clamp01(1f - Math.Abs(Input.Pitch) * 5f);
            float shallow = SimMath.Clamp01((c.LevelMaxBank - Math.Abs(bank)) / Math.Max(c.LevelMaxBank * 0.25f, 0.01f));
            rollWant -= bank * c.LevelStrength * handsOff * shallow * SimMath.Clamp01((level - 0.4f) / 0.3f);
            // Rolling while pitching hard twists the jet in yaw (inertia coupling), and slow the rudder can't hold it: the
            // jet departs sideways and rocks. Like a real flight computer, keep the twist within what the rudder can answer,
            // by easing both the roll and the pull (roll first, then pull, as a pilot would).
            float rudderMoment = Math.Max(a.Q, 60f) * f.WingArea * f.Span * f.RudderPower * f.SurfaceLimit * c.CouplingShare;
            float pitching = Math.Max(Math.Abs(PitchRate), Math.Abs(pitchRateWant));
            float twist = Math.Abs(f.PitchInertia - f.RollInertia) * Math.Abs(rollWant) * pitching;
            if (twist > rudderMoment)
            {
                float ease = MathF.Sqrt(rudderMoment / twist);
                float rollEased = rollWant * ease;
                if (Math.Abs(rollEased) < c.MinCoupledRoll) rollEased = Math.Sign(rollWant) * Math.Min(c.MinCoupledRoll, Math.Abs(rollWant));
                rollWant = rollEased;
                pitchRateWant *= ease;
            }

            // A roll about the flight path at high alpha needs the nose to yaw with it, and the rudder is weak when slow.
            // Start and stop rolls no faster than the rudder can follow, or sideslip builds and the jet rocks (Dutch roll).
            float yawAvailable = a.Q * f.WingArea * f.Span * f.RudderPower * f.SurfaceLimit * c.RudderShare / f.YawInertia;
            float rollAccelMax = Math.Max(yawAvailable / Math.Max(Math.Abs(sinA), 0.02f), c.MinRollAccel);
            _rollCmd += SimMath.Clamp(rollWant - _rollCmd, -rollAccelMax * dt, rollAccelMax * dt);
            rollWant = _rollCmd;
            float rollRateWant = rollWant * cosA;

            // --- Yaw: no sideslip, unless a shoulder button asks for some.
            float ask = SimMath.Clamp(Input.Yaw, -1f, 1f);
            bool easing = Math.Abs(ask) < Math.Abs(_slip) || ask * _slip < 0f;
            float move = dt / Math.Max(easing ? c.SlipRampDown : c.SlipRampUp, 0.02f);
            _slip += SimMath.Clamp(ask - _slip, -move, move);
            float held = Math.Abs(_slip);
            float eased = MathF.Sign(_slip) * held * held * (3f - 2f * held);
            float referenceQ = 0.5f * Atmosphere.SeaLevelDensity * c.SlipReferenceSpeed * c.SlipReferenceSpeed;
            float slipLimit = c.SlipLimit * Math.Min(1f, referenceQ / q) * (1f - 0.6f * highAlpha);
            float betaWant = -eased * slipLimit; // nose right puts the wind on the left

            // The yaw request is shaped into a sideslip that moves on a critically damped curve, so the yaw rate asked for
            // never jumps: letting go of yaw swings the nose back once, smoothly, with no overshoot or rudder slam.
            // Sideslip that comes from anywhere else (a departure, a hard roll) is still corrected at full strength.
            // Gentler when slow, where the rudder is weak and would have to slam over to stop a quick swing.
            float wn = c.SlipSharpness * SimMath.Clamp(MathF.Sqrt(a.Q / 4000f), 0.45f, 1f);
            _betaRefRate += (wn * wn * (betaWant - _betaRef) - 2f * wn * _betaRefRate) * dt;
            _betaRef += _betaRefRate * dt;
            // Too slow, or deep in a stall: the rudder can't hold sideslip there, and chasing it only pins the rudder.
            // Fade the sideslip loop out and just damp the yaw.
            float authority = SimMath.Clamp01((a.Q - c.YawFadeQ) / c.YawFadeQ)
                            * SimMath.Clamp01((f.StallAngle + 0.35f - Math.Abs(a.Alpha)) / 0.25f);
            float sideAccel = -f.SideSlope * MathF.Sin(a.Beta) * qs / Mass - SimMath.G * rightDot;
            // Correcting stray sideslip swings the nose at no more than a steady, readable rate.
            float correct = SimMath.Clamp(c.SlipSharpness * 1.5f * (_betaRef - a.Beta), -c.SlipCorrectionRate, c.SlipCorrectionRate);
            float betaRateWant = _betaRefRate + correct;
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
        }

        private float Move(float now, float want, float dt)
        {
            want = SimMath.Clamp(want, -Frame.SurfaceLimit, Frame.SurfaceLimit);
            float max = Frame.SurfaceRate * dt;
            return now + SimMath.Clamp((want - now) * Math.Min(1f, 60f * dt), -max, max);
        }
    }
}
