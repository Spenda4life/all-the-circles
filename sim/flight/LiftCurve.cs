using System;

namespace AllTheCircles.Sim.Flight
{
    /// <summary>
    /// A jet's lift coefficient against angle of attack, as points on a plot, and what follows from it. Nothing about the
    /// stall is set apart from the plot: the critical angle is its peak, and where it falls away from the straight line of
    /// attached flow is how much of the wing has separated (Kirchhoff's relation, as in the Goman-Khrabrov stall model;
    /// docs/decisions.md). Angles in radians but for the points', which are in degrees. The same upside down.
    /// </summary>
    public sealed class LiftCurve
    {
        /// <summary>Degrees at which the plot has a point. Below the first the flow is attached and the plot is the straight line.</summary>
        public static readonly float[] PointAngles = { 12f, 16f, 18f, 20f, 22f, 24f, 26f, 28f, 30f, 35f, 40f, 50f };

        private float _slope = 3.6f, _separated = 0.315f;
        private float[] _points = { 0.7537f, 1.0032f, 1.1247f, 1.2378f, 1.3275f, 1.3680f, 1.3202f, 1.2008f, 1.0866f, 1.0095f, 1.0370f, 1.0341f };

        // Worked out from the above whenever one of them changes: CL and the attached share every quarter degree to 90.
        private const int Steps = 360;
        private const float PerRadian = Steps / (MathF.PI * 0.5f);
        private readonly float[] _cl = new float[Steps + 1], _attached = new float[Steps + 1];

        /// <summary>rad: the peak of the plot. Past it more alpha is less lift.</summary>
        public float CriticalAngle { get; private set; }
        /// <summary>The most lift the wing makes: the plot at <see cref="CriticalAngle"/>.</summary>
        public float MaxLift { get; private set; }

        public LiftCurve() => Rebuild();

        public LiftCurve Clone()
        {
            var c = new LiftCurve { _slope = _slope, _separated = _separated, _points = (float[])_points.Clone() };
            c.Rebuild();
            return c;
        }

        /// <summary>CL per radian while the flow is attached.</summary>
        public float Slope { get => _slope; set { _slope = value; Rebuild(); } }
        /// <summary>What a fully separated wing still makes: this times sin(2 alpha).</summary>
        public float SeparatedLift { get => _separated; set { _separated = value; Rebuild(); } }
        /// <summary>CL at each of <see cref="PointAngles"/>.</summary>
        public float[] Points { get => (float[])_points.Clone(); set { _points = (float[])value.Clone(); Rebuild(); } }
        /// <summary>CL at <see cref="PointAngles"/>[<paramref name="i"/>].</summary>
        public float this[int i] { get => _points[i]; set { _points[i] = value; Rebuild(); } }

        /// <summary>CL in steady flight: the plot.</summary>
        public float Steady(float alpha)
        {
            float a = Math.Abs(alpha);
            return MathF.Sign(alpha) * (a <= MathF.PI * 0.5f ? At(_cl, a) : _separated * MathF.Sin(2f * a)); // past 90 degrees, flying backwards: a separated wing
        }
        /// <summary>Share of the wing with attached flow in steady flight, 1 to 0.</summary>
        public float SteadyAttached(float alpha) => At(_attached, Math.Abs(alpha));
        /// <summary>CL with <paramref name="attached"/> of the wing's flow attached, whatever the plot says it would be in steady flight.</summary>
        public float Lift(float alpha, float attached)
        {
            float k = AttachedLift(attached);
            if (k == 1f) return _slope * alpha; // the usual case: the rest is times 0
            return k * _slope * alpha + (1f - k) * _separated * MathF.Sin(2f * alpha);
        }

        /// <summary>
        /// Share of the attached wing's lift left with <paramref name="attached"/> of the flow attached: Kirchhoff's
        /// ((1 + sqrt x) / 2)², rescaled to reach 0 when all of it has separated, where <see cref="SeparatedLift"/> takes over.
        /// </summary>
        public static float AttachedLift(float attached)
        {
            float r = 0.5f * (1f + MathF.Sqrt(SimMath.Clamp01(attached)));
            return (r * r - 0.25f) / 0.75f;
        }

        private static float At(float[] table, float alpha)
        {
            float t = Math.Min(alpha, MathF.PI * 0.5f) * PerRadian;
            int i = Math.Min((int)t, Steps - 1);
            return table[i] + (table[i + 1] - table[i]) * (t - i);
        }

        private void Rebuild()
        {
            // The points, with the attached line below the first and the separated wing at 90 degrees.
            int n = _points.Length + 2;
            var x = new float[n];
            var y = new float[n];
            for (int i = 0; i < _points.Length; i++) { x[i + 1] = PointAngles[i] * SimMath.Deg2Rad; y[i + 1] = _points[i]; }
            x[n - 1] = MathF.PI * 0.5f;
            // Slopes that keep the curve through the points free of bumps between them (Fritsch and Carlson's monotone cubic).
            var m = new float[n];
            m[0] = _slope;
            m[n - 1] = (y[n - 1] - y[n - 2]) / (x[n - 1] - x[n - 2]);
            for (int i = 1; i < n - 1; i++)
            {
                float h0 = x[i] - x[i - 1], h1 = x[i + 1] - x[i], d0 = (y[i] - y[i - 1]) / h0, d1 = (y[i + 1] - y[i]) / h1;
                m[i] = d0 * d1 <= 0f ? 0f : 3f * (h0 + h1) / ((2f * h1 + h0) / d0 + (h1 + 2f * h0) / d1);
            }
            int seg = 0, peak = 0;
            float least = 1f;
            for (int i = 0; i <= Steps; i++)
            {
                float a = i / PerRadian;
                while (seg < n - 2 && a > x[seg + 1]) seg++;
                float h = x[seg + 1] - x[seg], t = (a - x[seg]) / h, t2 = t * t, t3 = t2 * t;
                float line = _slope * a;
                float cl = (2f * t3 - 3f * t2 + 1f) * y[seg] + (t3 - 2f * t2 + t) * h * m[seg] + (3f * t2 - 2f * t3) * y[seg + 1] + (t3 - t2) * h * m[seg + 1];
                // The wing cannot beat attached flow, nor do worse than a separated one; and flow that has separated on the
                // way up is no better attached further on.
                float gone = _separated * MathF.Sin(2f * a);
                float k = i == 0 || line - gone < 1e-6f ? 1f : SimMath.Clamp01((cl - gone) / (line - gone));
                float r = 2f * MathF.Sqrt(0.25f + 0.75f * k) - 1f;
                _attached[i] = least = Math.Min(least, k > 0.9995f ? 1f : r * r);
                _cl[i] = Lift(a, _attached[i]);
                if (_cl[i] > _cl[peak]) peak = i;
            }
            CriticalAngle = peak / PerRadian;
            MaxLift = _cl[peak];
        }
    }
}
