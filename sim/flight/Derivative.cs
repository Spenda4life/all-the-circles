using System;

namespace AllTheCircles.Sim.Flight
{
    /// <summary>
    /// One stability or control derivative (Cnb, Clp, Cmde...) as a polynomial in angle of attack (owner, 2026-12-29). It is
    /// set by its value at each of <see cref="PointAngles"/>: the one cubic through those four, so a change is a change you can
    /// see on the plot, where a coefficient's is not. At negative angles it stays at its value at 0, past the last point at the
    /// last. A plain number is a flat curve, so <c>Cnb = 0.14f</c> still means the same at every angle.
    /// </summary>
    public sealed class Derivative
    {
        /// <summary>Degrees at which the value is set.</summary>
        public static readonly float[] PointAngles = { 0f, 20f, 40f, 60f };
        private const float Apart = 20f * SimMath.Deg2Rad;

        private readonly float[] _points;
        private float _c0, _c1, _c2, _c3; // of alpha in steps of 20 degrees

        public Derivative(float at0, float at20, float at40, float at60)
        {
            _points = new[] { at0, at20, at40, at60 };
            Rebuild();
        }

        public static implicit operator Derivative(float flat) => new Derivative(flat, flat, flat, flat);

        public Derivative Clone() => new Derivative(_points[0], _points[1], _points[2], _points[3]);

        /// <summary>The value at <see cref="PointAngles"/>[<paramref name="i"/>].</summary>
        public float this[int i] { get => _points[i]; set { _points[i] = value; Rebuild(); } }

        /// <summary>The value at <paramref name="alpha"/> (rad).</summary>
        public float At(float alpha) => Along(Steps(alpha));

        /// <summary>The two halves of <see cref="At"/>, for reading many curves at one angle: every one has its points at the same angles.</summary>
        internal static float Steps(float alpha) => SimMath.Clamp(alpha / Apart, 0f, 3f);
        internal float Along(float t) => _c0 + t * (_c1 + t * (_c2 + t * _c3));

        /// <summary>The polynomial's coefficient of alpha to the power <paramref name="n"/>, alpha in radians as in the textbooks.</summary>
        public float Coefficient(int n) => n switch { 0 => _c0, 1 => _c1 / Apart, 2 => _c2 / (Apart * Apart), 3 => _c3 / (Apart * Apart * Apart), _ => 0f };

        private void Rebuild()
        {
            // Newton's forward differences, so four equal points give exactly a constant.
            float d1 = _points[1] - _points[0], d2 = _points[2] - _points[1] - d1;
            float d3 = _points[3] - _points[2] - (_points[2] - _points[1]) - d2;
            _c0 = _points[0];
            _c1 = d1 - d2 / 2f + d3 / 3f;
            _c2 = d2 / 2f - d3 / 2f;
            _c3 = d3 / 6f;
        }
    }
}
