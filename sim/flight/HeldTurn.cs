using System;

namespace AllTheCircles.Sim.Flight
{
    /// <summary>
    /// The turns a full normal pull is caught at, the same in every jet (owner, 2027-01-01; <see cref="PullGate"/>): the fastest turn
    /// the jet can hold and the one on the tightest circle, here, at the power the pilot allows. In place of a fixed angle of
    /// attack (<see cref="FlightBody.PullLimit"/>) the pull goes as deep as brings the speed to the gate's and keeps it there:
    /// faster, up to the g limit, and off the burner with less engine where no pull can slow the jet; slower it eases off to win the speed back.
    /// Everything is read off the jet's own numbers and its state, so every machine online works out the same pull. The limiter off does not come here.
    /// </summary>
    public static class HeldTurn
    {
        /// <summary>s: how firmly the pull goes for the speed. It leaves (or takes) the speed still missing over this long, so 60 kt too fast bleeds about 1 g.</summary>
        public static float Settle = 3f;
        /// <summary>Too slow: at most this share of the thrust to spare goes into speed, the rest still turns the jet.</summary>
        public const float SpareShare = 0.5f;
        /// <summary>m/s² and g: too slow, it always gains at least this much, and eases off as far as this for it, sinking a little. Else
        /// a slow jet whose drag in the turn is all the thrust stayed there for good.</summary>
        public const float LeastGain = 1f, EaseG = 0.8f;
        /// <summary>
        /// The least engine power it plans on, and takes at a gate: full dry. It never lights the burner (its heat draws missiles): with
        /// the pilot's burner on, the gates are the burner's.
        /// </summary>
        public const float LeastPower = 1f;

        /// <summary>
        /// The tightest circle sits just above the speed where the engine can't hold the turn any more, and around it speed hardly
        /// changes the circle. So it goes for the fastest turn on a circle at most this much wider: more speed and rate, and no mushing.
        /// </summary>
        public static float TightSlack = 0.05f;

        /// <summary>m/s and g of the best held turn.</summary>
        public readonly struct Best { public readonly float Speed, G; public Best(float speed, float g) { Speed = speed; G = g; } }

        /// <summary>The two turns worth holding: <see cref="Rate"/> sweeps the nose round fastest, <see cref="Radius"/> flies the tightest circle, slower.</summary>
        public readonly struct Gates
        {
            public readonly Best Rate, Radius;
            /// <summary>m/s: faster than this a full pull goes for <see cref="Rate"/>, slower for <see cref="Radius"/>.</summary>
            public readonly float Switch;
            public Gates(Best rate, Best radius, float share) { Rate = rate; Radius = radius; Switch = radius.Speed + share * (rate.Speed - radius.Speed); }
            /// <summary>Whether this speed is nearer best rate's than best radius's.</summary>
            public bool NearRate(float speed) => speed > Switch;
        }

        private const float HeightStep = 50f, PowerStep = 0.05f, SpeedFrom = 50f, SpeedTo = 700f, SpeedStep = 10f;

        internal static float PowerFor(FlightBody b) => Math.Max(b.AskedPower, LeastPower);

        /// <summary>What <see cref="Find"/> depends on, in steps fine enough not to feel, so it is only asked anew when one changes.</summary>
        internal static (int, int, float, float, int) KeyFor(FlightBody b) =>
            ((int)MathF.Round(b.Position.Y / HeightStep), (int)MathF.Round(PowerFor(b) / PowerStep), b.Mass, b.StoresDrag, Tuned);
        /// <summary>Counts the F1 menu's changes, any of which can move the best turn.</summary>
        internal static int Tuned;

        /// <summary>The level turns with the highest rate and on the smallest circle that thrust still covers, at the height and power of <paramref name="key"/>.</summary>
        internal static Gates Find(FlightBody b, (int Height, int Power, float, float, int) key)
        {
            float height = key.Height * HeightStep, power = key.Power * PowerStep;
            float rho = Atmosphere.Density(height), sound = Atmosphere.SpeedOfSound(height), weight = b.Mass * SimMath.G;
            float G(float v) => Math.Min(SustainedG(b, v, 0.5f * rho * v * v * b.Frame.WingArea, weight, rho, v / sound, power), b.Fbw.MaxG);
            (float V, float Score) Most(Func<float, float> score)
            {
                float bestV = 0f, bestScore = 0f;
                void Try(float v) { float s = score(v); if (s > bestScore) { bestScore = s; bestV = v; } }
                for (float v = SpeedFrom; v <= SpeedTo; v += SpeedStep) Try(v);
                if (bestV > 0f) for (float step = SpeedStep * 0.5f; step > 0.5f; step *= 0.5f) { float mid = bestV; Try(mid - step); Try(mid + step); }
                return (bestV, bestScore);
            }
            float Tightness(float v) => EmDiagram.TurnRate(G(v), v) / v; // 1 / radius
            float fast = Most(v => EmDiagram.TurnRate(G(v), v)).V;
            if (fast <= 0f)
            {
                var least = new Best(MathF.Sqrt(2f * weight * b.Fbw.MaxG / Math.Max(rho * b.Frame.WingArea * b.LiftCoefficient(b.WorkAlpha), 0.01f)), 1f); // too high to hold any turn: at least the speed that turns best
                return new Gates(least, least, b.Fbw.GateSwitch);
            }
            var (tight, tightness) = Most(Tightness);
            while (tight + 1f < fast && Tightness(tight + 1f) >= tightness * (1f - TightSlack)) tight += 1f;
            return new Gates(new Best(fast, G(fast)), new Best(tight, G(tight)), b.Fbw.GateSwitch);
        }

        /// <summary>
        /// The load factor that thrust at <paramref name="power"/> holds at speed <paramref name="v"/>: the highest alpha, up to the
        /// limiter's, at which it still covers drag, and the lift that alpha makes. Below 1 it can't hold level flight here.
        /// </summary>
        internal static float SustainedG(FlightBody b, float v, float qs, float weight, float rho, float mach, float power)
        {
            if (Spare(b, 0f, qs, rho, mach, power) < 0f) return 0f;
            return qs * b.LiftCoefficient(Deepest(b, b.PullLimit, 0f, qs, rho, mach, power)) / weight;
        }

        private static float Spare(FlightBody b, float alpha, float qs, float rho, float mach, float power) =>
            b.Thrust(rho, mach, alpha, power) - qs * b.DragCoefficient(alpha, 0f, mach);

        /// <summary>rad: the deepest pull up to <paramref name="top"/> that leaves <paramref name="spare"/> newtons of thrust over drag.</summary>
        private static float Deepest(FlightBody b, float top, float spare, float qs, float rho, float mach, float power)
        {
            float lo = 0f, hi = top;
            if (Spare(b, hi, qs, rho, mach, power) >= spare) return hi;
            for (int i = 0; i < 14; i++)
            {
                float mid = 0.5f * (lo + hi);
                if (Spare(b, mid, qs, rho, mach, power) >= spare) lo = mid; else hi = mid;
            }
            return lo;
        }

        /// <summary>
        /// rad: how deep a full normal pull goes right now. Never past the fixed limit, less than the centred stick's
        /// <paramref name="holdG"/> only to win speed back (<see cref="LeastGain"/>), and too fast never a slower turn than the one it is bleeding down to.
        /// </summary>
        internal static float Limit(FlightBody b, Best best, float speed, float qs, float rho, float mach, float holdG)
        {
            float top = b.PullLimit, power = PowerFor(b), perG = b.Mass * SimMath.G / qs;
            float level = Math.Min(b.Frame.AngleFor(holdG * perG), top);
            float spare = SpareFor(b, best, speed), least = level;
            if (spare > 0f)
            {
                spare = Math.Min(spare, Math.Max(SpareShare * Spare(b, Math.Max(level, 0f), qs, rho, mach, power), LeastGain * b.Mass));
                least = Math.Min(level, b.Frame.AngleFor(EaseG * perG));
            }
            else
                least = Math.Max(least, Math.Min(b.Frame.AngleFor(Math.Min(best.G * speed / best.Speed, b.Fbw.MaxG) * perG), top));
            return Math.Max(Deepest(b, top, spare, qs, rho, mach, power), least);
        }

        /// <summary>N: the thrust over drag that brings the speed to the gate's over <see cref="Settle"/>. Going down, gravity gives some
        /// of it; going up it is left out, or a loop would stop pulling.</summary>
        private static float SpareFor(FlightBody b, Best best, float speed) =>
            b.Mass * ((best.Speed - speed) / Math.Max(Settle, 0.1f) - SimMath.G * Math.Max(-b.Velocity.Y, 0f) / Math.Max(speed, 1f));

        /// <summary>Off the burner: the engine power that, pulling <paramref name="alpha"/>, brings the speed to the gate's and keeps it there, up to full dry, or less where the pull can't slow the jet enough.</summary>
        internal static float Power(FlightBody b, Best best, float speed, float qs, float rho, float mach, float alpha)
        {
            float need = SpareFor(b, best, speed) + qs * b.DragCoefficient(alpha, 0f, mach);
            return SimMath.Clamp(need / Math.Max(b.Thrust(rho, mach, alpha, 1f), 1f), FlightBody.IdlePower, 1f);
        }
    }
}
