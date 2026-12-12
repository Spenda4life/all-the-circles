using System;
using System.Numerics;

namespace AllTheCircles.Sim.Flight
{
    /// <summary>
    /// Distance between two convex shapes, each the convex hull of a point set (GJK, Gilbert-Johnson-Keerthi). The second
    /// set is placed by a rotation and an offset, so neither set is copied or moved: its support point is found in its own
    /// frame. Used by the mid-air test (<see cref="JetHull"/>).
    /// </summary>
    public static class Convex
    {
        private const int MaxIterations = 64;

        /// <summary>Whether hull(<paramref name="a"/>) and rot·hull(<paramref name="b"/>)+off come within <paramref name="gap"/> of each other.</summary>
        public static bool Within(Vector3[] a, Vector3[] b, Quaternion rot, Vector3 off, float gap) => Run(a, b, rot, off, gap) <= gap;

        /// <summary>The distance between hull(<paramref name="a"/>) and rot·hull(<paramref name="b"/>)+off; 0 when they overlap.</summary>
        public static float Distance(Vector3[] a, Vector3[] b, Quaternion rot, Vector3 off) => Run(a, b, rot, off, -1f);

        /// <summary>
        /// GJK on the Minkowski difference A − B. With <paramref name="gap"/> ≥ 0 it stops as soon as the answer to
        /// "within gap?" is known, and the value returned is only right on that side of the gap.
        /// </summary>
        private static float Run(Vector3[] a, Vector3[] b, Quaternion rot, Vector3 off, float gap)
        {
            var inv = Quaternion.Conjugate(rot);
            Span<Vector3> s = stackalloc Vector3[4];
            int n = 1;
            s[0] = a[0] - (Vector3.Transform(b[0], rot) + off);
            Vector3 v = s[0];
            float gap2 = gap * gap;
            for (int it = 0; it < MaxIterations; it++)
            {
                float vv = v.LengthSquared();
                if (vv < 1e-12f) return 0f;
                if (gap >= 0f && vv <= gap2) return MathF.Sqrt(vv);
                // w: the point of A − B furthest along −v. Every point x of A − B has v·x ≥ v·w, so |v·w|/|v| bounds the distance below.
                Vector3 w = Support(a, -v) - (Vector3.Transform(Support(b, Vector3.Transform(v, inv)), rot) + off);
                float vw = Vector3.Dot(v, w);
                if (gap >= 0f && vw > 0f && vw * vw > gap2 * vv) return MathF.Sqrt(vw * vw / vv);
                if (vv - vw <= 1e-6f * vv + 1e-9f) return MathF.Sqrt(vv); // no closer point: converged
                s[n++] = w;
                if (!Closest(s, ref n, out v)) return 0f; // the origin is inside the tetrahedron: they overlap
            }
            return MathF.Sqrt(v.LengthSquared());
        }

        private static Vector3 Support(Vector3[] p, Vector3 d)
        {
            int best = 0;
            float max = Vector3.Dot(p[0], d);
            for (int i = 1; i < p.Length; i++)
            {
                float x = Vector3.Dot(p[i], d);
                if (x > max) { max = x; best = i; }
            }
            return p[best];
        }

        /// <summary>
        /// The point of the simplex <paramref name="s"/> (n points) closest to the origin, and the simplex cut down to the
        /// feature that holds it. False when a tetrahedron contains the origin.
        /// </summary>
        private static bool Closest(Span<Vector3> s, ref int n, out Vector3 v)
        {
            switch (n)
            {
                case 2:
                    Segment(s, out v, out n);
                    return true;
                case 3:
                    Triangle(s[0], s[1], s[2], s, out v, out n);
                    return true;
                default:
                    return Tetrahedron(s, out v, out n);
            }
        }

        private static void Segment(Span<Vector3> s, out Vector3 v, out int n)
        {
            Vector3 a = s[0], ab = s[1] - a;
            float dd = ab.LengthSquared();
            float t = dd < 1e-12f ? 1f : -Vector3.Dot(a, ab) / dd;
            if (t <= 0f) { v = a; n = 1; return; }
            if (t >= 1f) { s[0] = s[1]; v = s[0]; n = 1; return; }
            v = a + ab * t;
            n = 2;
        }

        /// <summary>Closest point of triangle abc to the origin (Ericson, Real-Time Collision Detection 5.1.5); writes the feature to <paramref name="s"/>.</summary>
        private static void Triangle(Vector3 a, Vector3 b, Vector3 c, Span<Vector3> s, out Vector3 v, out int n)
        {
            Vector3 ab = b - a, ac = c - a, ap = -a;
            float d1 = Vector3.Dot(ab, ap), d2 = Vector3.Dot(ac, ap);
            if (d1 <= 0f && d2 <= 0f) { s[0] = a; n = 1; v = a; return; }
            Vector3 bp = -b;
            float d3 = Vector3.Dot(ab, bp), d4 = Vector3.Dot(ac, bp);
            if (d3 >= 0f && d4 <= d3) { s[0] = b; n = 1; v = b; return; }
            float vc = d1 * d4 - d3 * d2;
            if (vc <= 0f && d1 >= 0f && d3 <= 0f)
            {
                float t = d1 / (d1 - d3);
                s[0] = a; s[1] = b; n = 2; v = a + ab * t; return;
            }
            Vector3 cp = -c;
            float d5 = Vector3.Dot(ab, cp), d6 = Vector3.Dot(ac, cp);
            if (d6 >= 0f && d5 <= d6) { s[0] = c; n = 1; v = c; return; }
            float vb = d5 * d2 - d1 * d6;
            if (vb <= 0f && d2 >= 0f && d6 <= 0f)
            {
                float t = d2 / (d2 - d6);
                s[0] = a; s[1] = c; n = 2; v = a + ac * t; return;
            }
            float va = d3 * d6 - d5 * d4;
            if (va <= 0f && d4 - d3 >= 0f && d5 - d6 >= 0f)
            {
                float t = (d4 - d3) / ((d4 - d3) + (d5 - d6));
                s[0] = b; s[1] = c; n = 2; v = b + (c - b) * t; return;
            }
            float sum = va + vb + vc;
            if (MathF.Abs(sum) < 1e-20f) { s[0] = a; n = 1; v = a; return; } // degenerate: a sliver
            float inv = 1f / sum;
            s[0] = a; s[1] = b; s[2] = c; n = 3;
            v = a + ab * (vb * inv) + ac * (vc * inv);
        }

        private static bool Tetrahedron(Span<Vector3> s, out Vector3 v, out int n)
        {
            Vector3 a = s[0], b = s[1], c = s[2], d = s[3];
            bool any = false;
            float best = float.MaxValue;
            v = Vector3.Zero;
            n = 0;
            Span<Vector3> f = stackalloc Vector3[3];
            Span<Vector3> keep = stackalloc Vector3[3];
            // Each face, with the vertex opposite it. A face is a candidate when the origin is on its far side from that
            // vertex; a flat tetrahedron (no clear side) makes every face a candidate.
            for (int i = 0; i < 4; i++)
            {
                Vector3 p, q, r, o;
                switch (i)
                {
                    case 0: p = a; q = b; r = c; o = d; break;
                    case 1: p = a; q = c; r = d; o = b; break;
                    case 2: p = a; q = d; r = b; o = c; break;
                    default: p = b; q = d; r = c; o = a; break;
                }
                Vector3 nrm = Vector3.Cross(q - p, r - p);
                float so = Vector3.Dot(nrm, o - p), sz = Vector3.Dot(nrm, -p);
                bool flat = MathF.Abs(so) < 1e-9f * MathF.Max(1f, nrm.LengthSquared());
                if (!flat && so * sz >= 0f) continue; // origin on the same side as the opposite vertex
                any = true;
                Triangle(p, q, r, f, out var cand, out int m);
                float l = cand.LengthSquared();
                if (l < best)
                {
                    best = l; v = cand; n = m;
                    for (int k = 0; k < m; k++) keep[k] = f[k];
                }
            }
            if (!any) return false;
            for (int k = 0; k < n; k++) s[k] = keep[k];
            return true;
        }
    }
}
