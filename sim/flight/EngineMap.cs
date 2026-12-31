using System;

namespace AllTheCircles.Sim.Flight
{
    /// <summary>
    /// A real engine's thrust as a table over Mach number and height (NASA's way of giving it), at full dry power and full burner.
    /// A jet without one flies on <see cref="Airframe.DryThrust"/> and its shares. Newtons.
    /// </summary>
    public sealed class EngineMap
    {
        /// <summary>Heights of the columns: 0 to 50,000 ft by 10,000. Rows are Mach 0 to 2 by 0.2.</summary>
        private const int Heights = 6, Machs = 11;
        private static readonly float[] Rho = Array.ConvertAll(new[] { 0f, 3048f, 6096f, 9144f, 12192f, 15240f }, Atmosphere.Density);
        private readonly float[,] _dry, _full;

        public EngineMap(float[,] dry, float[,] full) { _dry = dry; _full = full; }

        /// <summary>The same engine, this many times as strong.</summary>
        public EngineMap Times(float k)
        {
            float[,] By(float[,] t)
            {
                var c = (float[,])t.Clone();
                for (int i = 0; i < Machs; i++) for (int j = 0; j < Heights; j++) c[i, j] *= k;
                return c;
            }
            return new EngineMap(By(_dry), By(_full));
        }

        /// <summary>At engine <paramref name="power"/> 0 to 2 (0-1 dry, 1-2 burner).</summary>
        public float Thrust(float density, float mach, float power)
        {
            int c = 0;
            while (c < Heights - 2 && density < Rho[c + 1]) c++;
            float u = SimMath.Clamp01((Rho[c] - density) / (Rho[c] - Rho[c + 1]));
            float x = SimMath.Clamp(mach * 5f, 0f, Machs - 1);
            int r = Math.Min((int)x, Machs - 2);
            float v = x - r;
            float At(float[,] t) => SimMath.Lerp(SimMath.Lerp(t[r, c], t[r, c + 1], u), SimMath.Lerp(t[r + 1, c], t[r + 1, c + 1], u), v);
            float dry = At(_dry), thin = Math.Min(density / Rho[Heights - 1], 1f); // above the table it goes with the air
            return (dry * Math.Min(power, 1f) + (At(_full) - dry) * SimMath.Clamp01(power - 1f)) * thin;
        }
    }
}
