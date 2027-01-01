using System;

namespace AllTheCircles.Sim.Flight
{
    /// <summary>
    /// A normal pull that finds the jet's best held turn by itself (owner's ask, 2026-12-31): in place of a fixed angle
    /// of attack (<see cref="FlightBody.PullLimit"/>), a full pull goes as deep as leaves the engine just enough to be at the
    /// speed of its best turn without slowing down, here, at this power: the fastest turn for the rate jet, the tightest circle for
    /// the radius jet (<see cref="FlyByWire.HoldTightest"/>; owner, 2027-01-01). Faster than that it pulls deeper and lets the
    /// speed bleed down to it; slower it eases off to win it back. Everything is read off the jet's own numbers, and off its state
    /// alone, so every machine online works out the same pull. The limiter off does not come here.
    /// </summary>
    public static class HeldTurn
    {
        /// <summary>s: how firmly the pull goes for the speed. It leaves (or takes) the speed still missing over this long, so 100 kt too fast bleeds about 1 g.</summary>
        public static float Settle = 5f;
        /// <summary>Too slow: at most this share of the thrust to spare goes into speed, the rest still turns the jet.</summary>
        public const float SpareShare = 0.5f;
        /// <summary>
        /// The least engine power it plans on: full dry. Off the burner it holds the best turn dry thrust can. Throttled further back
        /// there is next to no turn a jet can hold, so it goes on pulling as for full dry and the speed falls.
        /// </summary>
        public const float LeastPower = 1f;

        /// <summary>
        /// The tightest circle sits just above the speed where the engine can't hold the turn any more, and around it speed hardly
        /// changes the circle. So it goes for the fastest turn on a circle at most this much wider: more speed and rate, and no mushing.
        /// </summary>
        public static float TightSlack = 0.05f;

        /// <summary>m/s and g of the best held turn.</summary>
        public readonly struct Best { public readonly float Speed, G; public Best(float speed, float g) { Speed = speed; G = g; } }

        private const float HeightStep = 50f, PowerStep = 0.05f, SpeedFrom = 50f, SpeedTo = 700f, SpeedStep = 10f;

        internal static float PowerFor(FlightBody b) => Math.Max(b.Power, LeastPower);

        /// <summary>What <see cref="Find"/> depends on, in steps fine enough not to feel, so it is only asked anew when one changes.</summary>
        internal static (int, int, float, float, int) KeyFor(FlightBody b) =>
            ((int)MathF.Round(b.Position.Y / HeightStep), (int)MathF.Round(PowerFor(b) / PowerStep), b.Mass, b.StoresDrag, Tuned);
        /// <summary>Counts the F1 menu's changes, any of which can move the best turn.</summary>
        internal static int Tuned;

        /// <summary>The level turn with the highest rate, or on the smallest circle (<see cref="FlyByWire.HoldTightest"/>), that thrust still covers, at the height and power of <paramref name="key"/>.</summary>
        internal static Best Find(FlightBody b, (int Height, int Power, float, float, int) key)
        {
            float height = key.Height * HeightStep, power = key.Power * PowerStep;
            float rho = Atmosphere.Density(height), sound = Atmosphere.SpeedOfSound(height), weight = b.Mass * SimMath.G;
            float G(float v) => Math.Min(SustainedG(b, v, 0.5f * rho * v * v * b.Frame.WingArea, weight, rho, v / sound, power), b.Fbw.MaxG);
            float bestV = 0f, bestScore = 0f;
            void Try(float v)
            {
                float score = EmDiagram.TurnRate(G(v), v);
                if (b.Fbw.HoldTightest) score /= v; // 1 / radius
                if (score > bestScore) { bestScore = score; bestV = v; }
            }
            for (float v = SpeedFrom; v <= SpeedTo; v += SpeedStep) Try(v);
            if (bestV <= 0f) return new Best(MathF.Sqrt(2f * weight * b.Fbw.MaxG / Math.Max(rho * b.Frame.WingArea * b.LiftCoefficient(b.WorkAlpha), 0.01f)), 1f); // too high to hold any turn: at least the speed that turns best
            for (float step = SpeedStep * 0.5f; step > 0.5f; step *= 0.5f) { float mid = bestV; Try(mid - step); Try(mid + step); }
            if (b.Fbw.HoldTightest)
                while (bestV < SpeedTo && EmDiagram.TurnRate(G(bestV + 1f), bestV + 1f) / (bestV + 1f) >= bestScore * (1f - TightSlack)) bestV += 1f;
            return new Best(bestV, G(bestV));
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
        /// rad: how deep a full normal pull goes right now. Never past the fixed limit, never less than the centred stick's
        /// <paramref name="holdG"/>, and too fast never a slower turn than the one it is bleeding down to.
        /// </summary>
        internal static float Limit(FlightBody b, Best best, float speed, float qs, float rho, float mach, float holdG)
        {
            float top = b.PullLimit, power = PowerFor(b), perG = b.Mass * SimMath.G / qs;
            float level = Math.Min(b.Frame.AngleFor(holdG * perG), top);
            float spare = b.Mass * (best.Speed - speed) / Math.Max(Settle, 0.1f), least = level;
            if (spare > 0f)
                spare = Math.Min(spare, SpareShare * Math.Max(Spare(b, Math.Max(level, 0f), qs, rho, mach, power), 0f));
            else
                least = Math.Max(least, Math.Min(b.Frame.AngleFor(Math.Min(best.G * speed / best.Speed, b.Fbw.MaxG) * perG), top));
            return Math.Max(Deepest(b, top, spare, qs, rho, mach, power), least);
        }
    }
}
