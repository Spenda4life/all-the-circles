using System;
using System.Collections.Generic;

namespace AllTheCircles.Sim.Flight
{
    /// <summary>
    /// A jet's energy-maneuverability diagram: level-turn rate against airspeed at one height and weight, worked out from the
    /// same airframe numbers and coefficients the flight model flies on (no flying needed, so it is cheap enough to redo every
    /// frame). Four lines: the lift limit (the alpha limit's lift), the g limit, the lift limit with the limiter off (over-pull)
    /// and the sustained turn on full burner (Ps = 0: thrust equals drag). Where the lift and g limits cross is the corner.
    /// Constant-radius lines are straight through the origin: rate = speed / radius. Level, coordinated turns, as the textbook
    /// chart; thrust is taken along the path and its share across it left out, as <see cref="FlightBody.BestTurnSpeed"/> does.
    /// </summary>
    public sealed class EmDiagram
    {
        public struct Point
        {
            public float Speed;     // m/s
            /// <summary>rad/s with the wing at the alpha limit, ignoring the g limit (can be NaN below the stall speed: no level turn).</summary>
            public float Lift;
            /// <summary>rad/s at the g limit.</summary>
            public float GLimit;
            /// <summary>rad/s at the best lift the limiter-off alpha range gives, ignoring the g limit.</summary>
            public float OverPull;
            /// <summary>rad/s the burner can hold without losing speed or height; NaN where it can't hold level flight at all.</summary>
            public float Sustained;

            /// <summary>The most the jet can turn here: the lower of the lift and g limits.</summary>
            public float Envelope => float.IsNaN(Lift) ? float.NaN : Math.Min(Lift, GLimit);
        }

        public readonly List<Point> Points = new List<Point>();
        public float Height, Mass, MaxG;
        /// <summary>m/s: the slowest level flight with the limiter on (n = 1 on the lift limit).</summary>
        public float StallSpeed;
        /// <summary>m/s and rad/s: where the lift limit meets the g limit, the fastest turn of all.</summary>
        public float CornerSpeed, CornerRate;
        /// <summary>m/s and rad/s: the best sustained turn (0 if it can't hold level anywhere).</summary>
        public float SustainedSpeed, SustainedRate;
        /// <summary>m/s: the fastest level flight on the burner (the end of the sustained line).</summary>
        public float TopSpeed;

        // What Ps needs after the build: the scratch jet and its weight.
        private FlightBody _body;
        private float _weight;

        public const float DefaultMaxSpeed = 460f, DefaultStep = 2f;

        /// <summary>Level-turn rate (rad/s) at load factor <paramref name="g"/> and <paramref name="speed"/> m/s.</summary>
        public static float TurnRate(float g, float speed) =>
            speed > 1f ? SimMath.G * MathF.Sqrt(Math.Max(g * g - 1f, 0f)) / speed : 0f;

        /// <summary>Level-turn radius (m) at load factor <paramref name="g"/> and <paramref name="speed"/>; infinite at 1 g or less.</summary>
        public static float Radius(float g, float speed)
        {
            float rate = TurnRate(g, speed);
            return rate > 1e-6f ? speed / rate : float.PositiveInfinity;
        }

        /// <summary>The diagram of a jet as it is now: its airframe, flight computer, height, fuel and stores.</summary>
        public static EmDiagram For(FlightBody body, EmDiagram into = null) =>
            For(body.Frame, body.Fbw, body.Position.Y, body.Fuel, body.StoresMass, body.StoresDrag, into);

        /// <summary>
        /// The diagram of <paramref name="frame"/> flown by <paramref name="fbw"/> at <paramref name="height"/> m with
        /// <paramref name="fuel"/> kg of fuel and the stores' mass and drag, from 0 to <paramref name="maxSpeed"/> m/s.
        /// <paramref name="into"/> is reused when given (the HUD redraws it every frame).
        /// </summary>
        public static EmDiagram For(Airframe frame, FlyByWire fbw, float height, float fuel, float storesMass, float storesDrag,
                                    EmDiagram into = null, float maxSpeed = DefaultMaxSpeed, float step = DefaultStep)
        {
            var d = into ?? new EmDiagram();
            d.Points.Clear();
            // A scratch body for the flight model's own coefficients and engine: full burner, at this height and weight.
            var b = new FlightBody { Frame = frame, Fbw = fbw, Fuel = fuel, StoresMass = storesMass, StoresDrag = storesDrag, Power = 2f };
            b.Position.Y = height;
            float weight = b.Mass * SimMath.G, rho = Atmosphere.Density(height), sound = Atmosphere.SpeedOfSound(height);
            d.Height = height;
            d.Mass = b.Mass;
            d.MaxG = fbw.MaxG;
            d._body = b;
            d._weight = weight;

            float clLimit = b.LiftCoefficient(fbw.MaxAlpha);
            float clOver = clLimit;
            float overTop = Math.Max(fbw.OverAlpha, fbw.MaxAlpha);
            for (int i = 0; i <= 200; i++) clOver = Math.Max(clOver, b.LiftCoefficient(fbw.MaxAlpha + (overTop - fbw.MaxAlpha) * i / 200f));

            d.StallSpeed = MathF.Sqrt(2f * weight / (rho * frame.WingArea * Math.Max(clLimit, 0.01f)));
            d.CornerSpeed = MathF.Sqrt(2f * weight * fbw.MaxG / (rho * frame.WingArea * Math.Max(clLimit, 0.01f)));
            d.CornerRate = TurnRate(fbw.MaxG, d.CornerSpeed);
            d.SustainedSpeed = d.SustainedRate = d.TopSpeed = 0f;

            for (float v = step; v <= maxSpeed + 1e-3f; v += step)
            {
                float qs = 0.5f * rho * v * v * frame.WingArea;
                float nLift = qs * clLimit / weight, nOver = qs * clOver / weight;
                var p = new Point
                {
                    Speed = v,
                    Lift = nLift >= 1f ? TurnRate(nLift, v) : float.NaN,
                    GLimit = TurnRate(fbw.MaxG, v),
                    OverPull = nOver >= 1f ? TurnRate(nOver, v) : float.NaN,
                    Sustained = float.NaN,
                };
                float nSus = SustainedG(b, v, qs, weight, v / sound);
                if (nSus >= 1f)
                {
                    p.Sustained = TurnRate(Math.Min(nSus, fbw.MaxG), v);
                    d.TopSpeed = v;
                    if (p.Sustained > d.SustainedRate) { d.SustainedRate = p.Sustained; d.SustainedSpeed = v; }
                }
                d.Points.Add(p);
            }
            return d;
        }

        /// <summary>
        /// Specific excess power (m/s of energy height gained a second) on full burner, at <paramref name="speed"/> pulling
        /// <paramref name="g"/> in this diagram's conditions: + climbs or speeds up, - bleeds. Pulled harder than the wing can
        /// lift, it is taken at the wing's best (the stall's drag).
        /// </summary>
        public float ExcessPower(float speed, float g) => _body == null ? 0f : ExcessPower(_body, Height, speed, g, _weight);

        /// <summary>
        /// The same for body <paramref name="b"/> at its own power setting, at <paramref name="height"/> m and
        /// <paramref name="weight"/> N (the cartoon theme's defence prediction asks it of the jet as it is).
        /// </summary>
        public static float ExcessPower(FlightBody b, float height, float speed, float g, float weight) => ExcessPowerAt(b, height, speed, g, weight);

        /// <summary>
        /// The g <paramref name="b"/> can hold at <paramref name="speed"/> at its own power setting without losing energy (excess
        /// power zero), up to its hardest pull; 1 if it cannot even hold level flight. The cartoon theme's auto-fly turn.
        /// </summary>
        public static float SustainedG(FlightBody b, float speed)
        {
            float h = b.Position.Y, w = b.Mass * SimMath.G, hi = b.LimitG(speed);
            if (ExcessPowerAt(b, h, speed, hi, w) >= 0f) return hi;
            float lo = 1f;
            if (ExcessPowerAt(b, h, speed, lo, w) <= 0f) return lo;
            for (int i = 0; i < 16; i++)
            {
                float mid = 0.5f * (lo + hi);
                if (ExcessPowerAt(b, h, speed, mid, w) > 0f) lo = mid; else hi = mid;
            }
            return lo;
        }

        private static float ExcessPowerAt(FlightBody b, float height, float speed, float g, float weight)
        {
            if (speed < 1f) return 0f;
            float rho = Atmosphere.Density(height), mach = speed / Atmosphere.SpeedOfSound(height);
            float qs = 0.5f * rho * speed * speed * b.Frame.WingArea;
            float cl = Math.Abs(g) * weight / qs;
            // Invert the lift curve on its rising side (up to the stall), where it is monotonic.
            float lo = 0f, hi = b.Frame.StallAngle;
            if (b.LiftCoefficient(hi) <= cl) lo = hi;
            else
                for (int i = 0; i < 30; i++)
                {
                    float mid = 0.5f * (lo + hi);
                    if (b.LiftCoefficient(mid) < cl) lo = mid; else hi = mid;
                }
            float drag = qs * b.DragCoefficient(lo, 0f, mach, b.LiftCoefficient(lo));
            return speed * (b.Thrust(rho, mach) - drag) / weight;
        }

        /// <summary>
        /// The load factor the burner can hold at speed <paramref name="v"/>: the highest alpha (up to the limiter's) at which
        /// thrust still covers drag, and the lift that alpha makes. Below 1 it can't hold level flight here.
        /// </summary>
        private static float SustainedG(FlightBody b, float v, float qs, float weight, float mach)
        {
            float thrust = b.Thrust(Atmosphere.Density(b.Position.Y), mach);
            float Excess(float alpha) => thrust - qs * b.DragCoefficient(alpha, 0f, mach, b.LiftCoefficient(alpha));
            float lo = 0f, hi = b.Fbw.MaxAlpha;
            if (Excess(lo) < 0f) return 0f;
            if (Excess(hi) < 0f)
                for (int i = 0; i < 30; i++)
                {
                    float mid = 0.5f * (lo + hi);
                    if (Excess(mid) >= 0f) lo = mid; else hi = mid;
                }
            else lo = hi;
            return qs * b.LiftCoefficient(lo) / weight;
        }
    }
}
