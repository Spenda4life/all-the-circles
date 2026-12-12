using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using AllTheCircles.Sim;
using AllTheCircles.Sim.Flight;
using NUnit.Framework;

namespace AllTheCircles.Tests
{
    /// <summary>
    /// The jet as players see it, copied from game/flight/JetModel.cs (Godot axes, nose toward −Z; <see cref="S"/> turns a
    /// point to sim axes). These are the ruler the mid-air hull is held to: the tests never read the hull's own numbers.
    /// </summary>
    internal static class Drawn
    {
        public static Vector3 S(float x, float y, float z) => new Vector3(x, y, -z);
        public static Vector3 S(Vector3 g) => new Vector3(g.X, g.Y, -g.Z);

        // JetModel.cs:82-83: the wings.
        public static readonly Vector3 WingRootLE = new Vector3(0.9f, -0.12f, -1.3f), WingTipLE = new Vector3(5.75f, -0.12f, 2.5f);
        public const float WingRootChord = 5.1f, WingTipChord = 1.35f, WingRootT = 0.2f, WingTipT = 0.07f; // :87
        // JetModel.cs:100: the stabilators (before their pivot is taken off).
        public static readonly Vector3 StabRootLE = new Vector3(0.7f, -0.05f, 4.9f), StabTipLE = new Vector3(3.05f, -0.05f, 6.45f);
        public const float StabRootChord = 2.6f, StabTipChord = 1.0f, StabRootT = 0.12f, StabTipT = 0.05f;
        // JetModel.cs:124, 127: the fin and rudder.
        public static readonly Vector3 FinRootLE = new Vector3(0f, 0.55f, 2.4f), FinTipLE = new Vector3(0f, 3.55f, 5.3f);
        public const float FinRootChord = 4.4f, FinTipChord = 1.45f, FinRootT = 0.2f, FinTipT = 0.07f;
        // JetModel.cs:77-78: the canopy sphere.
        public static readonly Vector3 CanopyCentre = new Vector3(0f, 0.6f, -3.1f), CanopyScale = new Vector3(0.48f, 0.5f, 1.75f);
        // JetModel.cs:138, 140: the nozzle, radius 0.6 at z 7.2 to 0.5 at z 8.3, 0.04 up.
        public const float NozzleY = 0.04f, NozzleZ0 = 7.2f, NozzleZ1 = 8.3f, NozzleR0 = 0.6f, NozzleR1 = 0.5f;
        // JetModel.cs:37-42 (body, z = −7.6 + 15t), 54-56 (intakes at x ±1.02, z = −2.6 + 7.2t), 62-63 (spine, z = −2.2 + 9t).
        public const float BodyZ0 = -7.6f, BodyLength = 15f, IntakeX = 1.02f, IntakeZ0 = -2.6f, IntakeLength = 7.2f, SpineZ0 = -2.2f, SpineLength = 9f;

        private static float Smooth(float a, float b, float t)
        {
            float x = Math.Clamp((t - a) / (b - a), 0f, 1f);
            return x * x * (3f - 2f * x);
        }

        public static (float rx, float ry, float cy) Body(float t)
        {
            float nose = Math.Clamp(t / 0.3f, 0f, 1f);
            float ns = MathF.Pow(MathF.Sin(nose * MathF.PI / 2f), 0.75f);
            return (0.86f * ns + Smooth(0.27f, 0.42f, t) * 0.32f - Smooth(0.8f, 1f, t) * 0.56f,
                    0.7f * ns + Smooth(0.25f, 0.4f, t) * 0.08f - Smooth(0.82f, 1f, t) * 0.2f,
                    -0.18f * (1f - nose) + 0.04f);
        }

        public static (float rx, float ry, float cy) Intake(float t)
        {
            float open = Smooth(0f, 0.12f, t), close = 1f - Smooth(0.7f, 1f, t);
            return (0.42f * open * close + 0.02f, 0.5f * MathF.Max(open, 0.6f) * close + 0.02f, -0.3f);
        }

        public static (float rx, float ry, float cy) Spine(float t)
        {
            float s = MathF.Max(0f, MathF.Sin(Math.Clamp(t, 0f, 1f) * MathF.PI)); // sin π is a hair under 0 in floats
            return (0.42f * MathF.Pow(s, 0.5f) + 0.01f, 0.32f * MathF.Pow(s, 0.6f) + 0.01f, 0.62f);
        }

        // JetModel.cs:443 (MeshBuilder.Surface): the airfoil's half-thickness at chord fraction c.
        public static float Half(float c, float t) =>
            5f * t * (0.2969f * MathF.Sqrt(c) - 0.126f * c - 0.3516f * c * c + 0.2843f * c * c * c - 0.1036f * c * c * c * c) / 0.1f * 0.5f;

        /// <summary>A point on a lifting surface (Godot axes): span fraction f, chord fraction c, side +1 top / −1 bottom / 0 chord line.</summary>
        public static Vector3 OnSurface(Vector3 rootLE, float rootChord, Vector3 tipLE, float tipChord, float rootT, float tipT, Vector3 thick, float f, float c, int side)
        {
            Vector3 le = Vector3.Lerp(rootLE, tipLE, f);
            float chord = rootChord + (tipChord - rootChord) * f, t = rootT + (tipT - rootT) * f;
            return le + new Vector3(0, 0, 1) * (c * chord) + thick * (side * Half(c, t));
        }

        /// <summary>The outward normal there (Godot axes), from the airfoil's slope along the chord.</summary>
        public static Vector3 NormalOnSurface(float rootChord, float tipChord, float rootT, float tipT, Vector3 thick, float f, float c, int side)
        {
            float chord = rootChord + (tipChord - rootChord) * f, t = rootT + (tipT - rootT) * f;
            const float e = 1e-3f;
            float slope = (Half(c + e, t) - Half(c - e, t)) / (2f * e) / chord;
            return Vector3.Normalize(thick * side - new Vector3(0, 0, 1) * slope);
        }

        public static IEnumerable<(string name, Vector3 rootLE, float rootChord, Vector3 tipLE, float tipChord, float rootT, float tipT, Vector3 thick)> Surfaces()
        {
            var up = Vector3.UnitY;
            foreach (int side in new[] { -1, 1 })
            {
                var m = new Vector3(side, 1, 1);
                string s = side < 0 ? "left" : "right";
                yield return ($"{s} wing", WingRootLE * m, WingRootChord, WingTipLE * m, WingTipChord, WingRootT, WingTipT, up);
                yield return ($"{s} stabilator", StabRootLE * m, StabRootChord, StabTipLE * m, StabTipChord, StabRootT, StabTipT, up);
            }
            yield return ("fin", FinRootLE, FinRootChord, FinTipLE, FinTipChord, FinRootT, FinTipT, Vector3.UnitX);
        }

        // ------------------------------------------------------------------ the drawn jet as convex pieces (for distances)

        private static Vector3[][] _pieces;
        private static Vector3[] _centres;
        private static float[] _radii;

        /// <summary>The drawn surfaces as convex pieces, sim axes, nothing moved in: thin fuselage slices, the canopy, the nozzle, and narrow spanwise strips of each surface.</summary>
        public static Vector3[][] Pieces
        {
            get
            {
                if (_pieces != null) return _pieces;
                var list = new List<Vector3[]>();
                void Ring(List<Vector3> into, float cx, float z, (float rx, float ry, float cy) s)
                {
                    for (int j = 0; j < 32; j++)
                    {
                        float a = j * MathF.Tau / 32f, ca = MathF.Cos(a), sa = MathF.Sin(a);
                        float px = MathF.Sign(ca) * MathF.Pow(MathF.Abs(ca), 0.8f), py = MathF.Sign(sa) * MathF.Pow(MathF.Abs(sa), 0.8f);
                        into.Add(S(cx + px * s.rx, s.cy + py * s.ry, z));
                    }
                }
                var zs = new SortedSet<float> { IntakeZ0, IntakeZ0 + IntakeLength, SpineZ0, SpineZ0 + SpineLength, BodyZ0 + BodyLength };
                for (int i = 0; i <= 150; i++) zs.Add(MathF.Round(BodyZ0 + 0.1f * i, 3));
                for (int i = 0; i < 10; i++) zs.Add(BodyZ0 + 0.01f * i);
                var st = zs.ToList();
                for (int i = 0; i + 1 < st.Count; i++)
                {
                    float z0 = st[i], z1 = st[i + 1];
                    var pts = new List<Vector3>();
                    foreach (float z in new[] { z0, z1 })
                    {
                        Ring(pts, 0f, z, Body((z - BodyZ0) / BodyLength));
                        if (z0 >= IntakeZ0 - 1e-4f && z1 <= IntakeZ0 + IntakeLength + 1e-4f)
                            foreach (int side in new[] { -1, 1 }) Ring(pts, IntakeX * side, z, Intake((z - IntakeZ0) / IntakeLength));
                        if (z0 >= SpineZ0 - 1e-4f && z1 <= SpineZ0 + SpineLength + 1e-4f) Ring(pts, 0f, z, Spine((z - SpineZ0) / SpineLength));
                    }
                    list.Add(pts.ToArray());
                }
                var canopy = new List<Vector3>();
                for (int i = 0; i <= 16; i++)
                for (int j = 0; j < 24; j++)
                {
                    float th = MathF.PI * i / 16f, ph = MathF.Tau * j / 24f;
                    canopy.Add(S(CanopyCentre + new Vector3(MathF.Sin(th) * MathF.Cos(ph), MathF.Sin(th) * MathF.Sin(ph), MathF.Cos(th)) * CanopyScale));
                }
                list.Add(canopy.ToArray());
                var noz = new List<Vector3>();
                for (int j = 0; j < 32; j++)
                {
                    float a = j * MathF.Tau / 32f;
                    noz.Add(S(NozzleR0 * MathF.Cos(a), NozzleY + NozzleR0 * MathF.Sin(a), NozzleZ0));
                    noz.Add(S(NozzleR1 * MathF.Cos(a), NozzleY + NozzleR1 * MathF.Sin(a), NozzleZ1));
                }
                list.Add(noz.ToArray());
                foreach (var w in Surfaces())
                {
                    const int strips = 16, chordSteps = 30;
                    for (int s = 0; s < strips; s++)
                    {
                        var pts = new List<Vector3>();
                        foreach (float f in new[] { s / (float)strips, (s + 1) / (float)strips })
                            for (int k = 0; k <= chordSteps; k++)
                            {
                                float c = 0.5f - 0.5f * MathF.Cos(MathF.PI * k / chordSteps);
                                pts.Add(S(OnSurface(w.rootLE, w.rootChord, w.tipLE, w.tipChord, w.rootT, w.tipT, w.thick, f, c, 1)));
                                pts.Add(S(OnSurface(w.rootLE, w.rootChord, w.tipLE, w.tipChord, w.rootT, w.tipT, w.thick, f, c, -1)));
                            }
                        list.Add(pts.ToArray());
                    }
                }
                _pieces = list.ToArray();
                _centres = new Vector3[_pieces.Length];
                _radii = new float[_pieces.Length];
                for (int i = 0; i < _pieces.Length; i++)
                {
                    Vector3 lo = _pieces[i][0], hi = lo;
                    foreach (var p in _pieces[i]) { lo = Vector3.Min(lo, p); hi = Vector3.Max(hi, p); }
                    _centres[i] = (lo + hi) / 2f;
                    _radii[i] = _pieces[i].Max(p => (p - _centres[i]).Length());
                }
                return _pieces;
            }
        }

        /// <summary>Distance between the drawn surfaces of two jets: b turned by rot and moved by off into a's body frame.</summary>
        public static float Distance(Quaternion rot, Vector3 off)
        {
            var pieces = Pieces;
            int n = pieces.Length;
            var cb = new Vector3[n];
            for (int j = 0; j < n; j++) cb[j] = Vector3.Transform(_centres[j], rot) + off;
            return Closest(n, n, (i, j) => (cb[j] - _centres[i]).Length() - _radii[i] - _radii[j],
                           (i, j) => Convex.Distance(pieces[i], pieces[j], rot, off));
        }

        /// <summary>
        /// The least distance over every pair of pieces, given each pair's lower bound (bounding spheres) and its exact
        /// distance: the pair with the lowest bound first, then only the pairs whose bound is under the best so far.
        /// </summary>
        private static float Closest(int na, int nb, Func<int, int, float> bound, Func<int, int, float> exact)
        {
            var lb = new float[na, nb];
            int bi = 0, bj = 0;
            for (int i = 0; i < na; i++)
            for (int j = 0; j < nb; j++)
            {
                lb[i, j] = bound(i, j);
                if (lb[i, j] < lb[bi, bj]) { bi = i; bj = j; }
            }
            float best = exact(bi, bj);
            for (int i = 0; i < na && best > 0f; i++)
            for (int j = 0; j < nb && best > 0f; j++)
                if (lb[i, j] < best) best = MathF.Min(best, exact(i, j));
            return MathF.Max(best, 0f);
        }

        /// <summary>
        /// The least distance between the drawn jets over a whole straight pass: b, turned by rot, sliding along d (unit,
        /// a's frame) past a with its centre through <paramref name="off"/>. Every piece is flattened onto the plane
        /// across d, where the pass is a fixed offset: exact for a pass that runs long enough.
        /// </summary>
        public static float PassGap(Quaternion rot, Vector3 off, Vector3 d)
        {
            if (_flat == null || _flatRot != rot || _flatD != d)
            {
                Vector3 P(Vector3 v) => v - Vector3.Dot(v, d) * d;
                var pa = Pieces.Select(p => p.Select(P).ToArray()).ToArray();
                var pb = Pieces.Select(p => p.Select(v => P(Vector3.Transform(v, rot))).ToArray()).ToArray();
                Vector3 Mid(Vector3[] p) => p.Aggregate(Vector3.Zero, (s, v) => s + v) / p.Length;
                var ca = pa.Select(Mid).ToArray();
                var cb = pb.Select(Mid).ToArray();
                _flat = (pa, pb, ca, cb,
                         pa.Select((p, i) => p.Max(v => (v - ca[i]).Length())).ToArray(),
                         pb.Select((p, i) => p.Max(v => (v - cb[i]).Length())).ToArray());
                _flatRot = rot;
                _flatD = d;
            }
            var (fa, fb, fca, fcb, fra, frb) = _flat.Value;
            Vector3 shift = off - Vector3.Dot(off, d) * d;
            return Closest(fa.Length, fb.Length, (i, j) => (fcb[j] + shift - fca[i]).Length() - fra[i] - frb[j],
                           (i, j) => Convex.Distance(fa[i], fb[j], Quaternion.Identity, shift));
        }

        private static (Vector3[][], Vector3[][], Vector3[], Vector3[], float[], float[])? _flat;
        private static Quaternion _flatRot;
        private static Vector3 _flatD;
    }

    /// <summary>The mid-air hull (Flight.JetHull) against the drawn jet, and scripted passes against the drawn gap.</summary>
    public class JetHullTests
    {
        private static readonly JetHull Hull = JetHull.Drawn;

        // ------------------------------------------------------------------ convex distance

        private static Vector3[] Box(Vector3 c, Vector3 h)
        {
            var p = new List<Vector3>();
            foreach (int x in new[] { -1, 1 }) foreach (int y in new[] { -1, 1 }) foreach (int z in new[] { -1, 1 })
                p.Add(c + new Vector3(x, y, z) * h);
            return p.ToArray();
        }

        [Test]
        public void ConvexDistanceMatchesBoxesSegmentsAndPoints()
        {
            var unit = Box(Vector3.Zero, Vector3.One);
            Assert.That(Convex.Distance(unit, Box(new Vector3(5, 0, 0), Vector3.One), Quaternion.Identity, Vector3.Zero), Is.EqualTo(3f).Within(1e-4));
            Assert.That(Convex.Distance(unit, Box(new Vector3(3, 3, 0), Vector3.One), Quaternion.Identity, Vector3.Zero), Is.EqualTo(MathF.Sqrt(2f)).Within(1e-4));
            Assert.That(Convex.Distance(unit, Box(new Vector3(1.5f, 0.2f, -0.3f), Vector3.One), Quaternion.Identity, Vector3.Zero), Is.EqualTo(0f));
            // A box turned 45° about Y, its edge toward the unit box: the edge is √2 from its centre.
            var q = Quaternion.CreateFromAxisAngle(Vector3.UnitY, MathF.PI / 4f);
            Assert.That(Convex.Distance(unit, unit, q, new Vector3(4, 0, 0)), Is.EqualTo(4f - MathF.Sqrt(2f) - 1f).Within(1e-4));
            // Two crossed segments (a wing edge on), 0.3 apart.
            var seg = new[] { new Vector3(-5, 0, 0), new Vector3(5, 0, 0) };
            Assert.That(Convex.Distance(seg, new[] { new Vector3(0, 0.3f, -5), new Vector3(0, 0.3f, 5) }, Quaternion.Identity, Vector3.Zero), Is.EqualTo(0.3f).Within(1e-5));
            Assert.That(Convex.Distance(new[] { new Vector3(0, 2, 0) }, unit, Quaternion.Identity, Vector3.Zero), Is.EqualTo(1f).Within(1e-5));
            Assert.That(Convex.Within(unit, Box(new Vector3(2.4f, 0, 0), Vector3.One), Quaternion.Identity, Vector3.Zero, 0.5f), Is.True);
            Assert.That(Convex.Within(unit, Box(new Vector3(2.6f, 0, 0), Vector3.One), Quaternion.Identity, Vector3.Zero, 0.5f), Is.False);
        }

        // ------------------------------------------------------------------ coverage

        /// <summary>Points on the drawn jet (sim axes), named.</summary>
        private static IEnumerable<(string, Vector3)> DrawnPoints()
        {
            foreach (var w in Drawn.Surfaces())
            {
                foreach (float f in new[] { 0f, 1f })
                    foreach (float c in new[] { 0f, 1f })
                        yield return ($"{w.name} corner f{f} c{c}", Drawn.S(Drawn.OnSurface(w.rootLE, w.rootChord, w.tipLE, w.tipChord, w.rootT, w.tipT, w.thick, f, c, 0)));
                foreach (float f in new[] { 0.2f, 0.5f, 0.8f })
                    foreach (float c in new[] { 0.2f, 0.5f, 0.8f })
                        foreach (int side in new[] { -1, 1 })
                            yield return ($"{w.name} f{f} c{c} side{side}", Drawn.S(Drawn.OnSurface(w.rootLE, w.rootChord, w.tipLE, w.tipChord, w.rootT, w.tipT, w.thick, f, c, side)));
                // The thickest point of the tip and the root.
                foreach (float f in new[] { 0f, 1f })
                    foreach (int side in new[] { -1, 1 })
                        yield return ($"{w.name} f{f} thickest side{side}", Drawn.S(Drawn.OnSurface(w.rootLE, w.rootChord, w.tipLE, w.tipChord, w.rootT, w.tipT, w.thick, f, 0.3f, side)));
            }
            var nose = Drawn.Body(0f);
            yield return ("nose tip", Drawn.S(0f, nose.cy, Drawn.BodyZ0));
            yield return ("canopy top", Drawn.S(Drawn.CanopyCentre + new Vector3(0, Drawn.CanopyScale.Y, 0)));
            // The intakes are widest from t 0.12 of their loft (0.44 out from x 1.02); at 0.13 the wing has not begun.
            var intake = Drawn.Intake(0.13f);
            float iz = Drawn.IntakeZ0 + 0.13f * Drawn.IntakeLength;
            foreach (int side in new[] { -1, 1 })
                yield return ($"intake side {side}", Drawn.S(side * (Drawn.IntakeX + intake.rx), intake.cy, iz));
            yield return ("tail (nozzle end)", Drawn.S(0f, Drawn.NozzleY, Drawn.NozzleZ1));
            yield return ("nozzle rim top", Drawn.S(0f, Drawn.NozzleY + Drawn.NozzleR1, Drawn.NozzleZ1));
            var mid = Drawn.Body(0.5f);
            float mz = Drawn.BodyZ0 + 0.5f * Drawn.BodyLength;
            yield return ("fuselage side", Drawn.S(mid.rx, mid.cy, mz));
            yield return ("fuselage belly", Drawn.S(0f, mid.cy - mid.ry, mz));
        }

        [Test]
        public void EveryDrawnPointIsInsideTheHull()
        {
            var outside = DrawnPoints().Where(p => Hull.SurfaceDistance(p.Item2) > 1e-4f).Select(p => $"{p.Item1}: {Hull.SurfaceDistance(p.Item2):0.000} m out").ToList();
            Assert.That(outside, Is.Empty, string.Join("\n", outside));
        }

        /// <summary>Points 0.3 m out from the drawn surface, along its normal: the hull may reach them but not past.</summary>
        private static IEnumerable<(string, Vector3)> OffsetPoints(float d)
        {
            foreach (var w in Drawn.Surfaces())
                foreach (float f in new[] { 0.2f, 0.5f, 0.8f })
                    foreach (float c in new[] { 0.2f, 0.4f, 0.6f, 0.8f })
                        foreach (int side in new[] { -1, 1 })
                        {
                            if (w.name == "fin" && f < 0.3f) continue; // the fin's root sits on the spine
                            var p = Drawn.OnSurface(w.rootLE, w.rootChord, w.tipLE, w.tipChord, w.rootT, w.tipT, w.thick, f, c, side);
                            var n = Drawn.NormalOnSurface(w.rootChord, w.tipChord, w.rootT, w.tipT, w.thick, f, c, side);
                            yield return ($"{w.name} f{f} c{c} side{side}", Drawn.S(p + n * d));
                        }
            yield return ("ahead of the nose", Drawn.S(0f, Drawn.Body(0f).cy, Drawn.BodyZ0 - d));
            yield return ("above the canopy", Drawn.S(Drawn.CanopyCentre + new Vector3(0, Drawn.CanopyScale.Y + d, 0)));
            yield return ("behind the nozzle", Drawn.S(0f, Drawn.NozzleY, Drawn.NozzleZ1 + d));
            var intake = Drawn.Intake(0.13f);
            float iz = Drawn.IntakeZ0 + 0.13f * Drawn.IntakeLength;
            yield return ("beside the intake", Drawn.S(Drawn.IntakeX + intake.rx + d, intake.cy, iz));
            var mid = Drawn.Body(0.5f);
            float mz = Drawn.BodyZ0 + 0.5f * Drawn.BodyLength;
            yield return ("under the belly", Drawn.S(0f, mid.cy - mid.ry - d, mz));
            var sp = Drawn.Spine(0.25f);
            yield return ("above the spine", Drawn.S(0f, sp.cy + sp.ry + d, Drawn.SpineZ0 + 0.25f * Drawn.SpineLength));
        }

        [Test]
        public void TheHullOverboundsTheDrawnJetByAtMostThirtyCentimetres()
        {
            var inside = OffsetPoints(0.3f).Where(p => Hull.SurfaceDistance(p.Item2) < -1e-3f).Select(p => $"{p.Item1}: {-Hull.SurfaceDistance(p.Item2):0.000} m in").ToList();
            Assert.That(inside, Is.Empty, string.Join("\n", inside));
        }

        [Test]
        public void PointsAMetreClearOfTheDrawnJetAreOutside()
        {
            var sp = Drawn.Spine(0.4f);
            var wingTop = Drawn.OnSurface(Drawn.WingRootLE, Drawn.WingRootChord, Drawn.WingTipLE, Drawn.WingTipChord, Drawn.WingRootT, Drawn.WingTipT, Vector3.UnitY, 0.5f, 0.5f, 1);
            var finSide = Drawn.OnSurface(Drawn.FinRootLE, Drawn.FinRootChord, Drawn.FinTipLE, Drawn.FinTipChord, Drawn.FinRootT, Drawn.FinTipT, Vector3.UnitX, 0.5f, 0.5f, 1);
            var points = new (string, Vector3)[]
            {
                ("above the canopy", Drawn.S(Drawn.CanopyCentre + new Vector3(0, Drawn.CanopyScale.Y + 1f, 0))),
                ("above the spine aft of the canopy", Drawn.S(0f, sp.cy + sp.ry + 1f, Drawn.SpineZ0 + 0.4f * Drawn.SpineLength)),
                ("above mid-span, mid-chord", Drawn.S(wingTop + Vector3.UnitY)),
                ("beside the fin", Drawn.S(finSide + Vector3.UnitX)),
                ("ahead of the nose", Drawn.S(0f, Drawn.Body(0f).cy, Drawn.BodyZ0 - 1f)),
            };
            foreach (var (name, p) in points)
                Assert.That(Hull.SurfaceDistance(p), Is.GreaterThan(0.5f), name);
        }

        [Test]
        public void TheHullScalesWithTheAirframeAndTheSetting()
        {
            var frame = new Airframe { Span = 23f, Height = 3f, Length = 15f };
            var wide = JetHull.For(frame, 1f);
            var tip = Drawn.S(Drawn.WingTipLE * new Vector3(2f, 1f, 1f) + new Vector3(0, 0, 0.5f));
            Assert.That(wide.SurfaceDistance(tip), Is.LessThanOrEqualTo(0f));
            Assert.That(Hull.SurfaceDistance(tip), Is.GreaterThan(5f));
            Assert.That(JetHull.For(FlightDefaults.Frame, 1f), Is.SameAs(JetHull.Drawn));
            Assert.That(JetHull.For(FlightDefaults.Frame, 2f).Bound, Is.EqualTo(2f * JetHull.Drawn.Bound).Within(1e-3));
        }

        // ------------------------------------------------------------------ scripted passes

        /// <summary>A pass: each jet's pose at time t (s) for an offset; the offset that sets the gap; whether it flies straight.</summary>
        private sealed class Pass
        {
            public string Name;
            public Func<float, float, (Vector3 pa, Quaternion qa, Vector3 pb, Quaternion qb)> Pose;
            public float Closing;     // m/s
            public bool Straight = true;
            public float FarOffset = 30f;
        }

        private static readonly Vector3 Origin = new Vector3(0, 5000, 0);

        private static Quaternion Look(Vector3 fwd, Vector3 up) => SimMath.LookRotation(Vector3.Normalize(fwd), Vector3.Normalize(up));

        /// <summary>Head-on at 220 m/s each, b's centre passing at (x, y) from a's track.</summary>
        private static Pass HeadOn(string name, Func<float, Vector3> at) => new Pass
        {
            Name = name, Closing = 440f,
            Pose = (t, o) => (Origin + new Vector3(0, 0, 220f * t), Look(Vector3.UnitZ, Vector3.UnitY),
                              Origin + at(o) + new Vector3(0, 0, -220f * t), Look(-Vector3.UnitZ, Vector3.UnitY)),
        };

        /// <summary>Crossing at 90°: a north at 220 m/s, b east at 220 m/s, b's up as given, b's centre at offset when they cross.</summary>
        private static Pass Crossing(string name, Vector3 bUp, Func<float, Vector3> at) => new Pass
        {
            Name = name, Closing = 220f * MathF.Sqrt(2f),
            Pose = (t, o) => (Origin + new Vector3(0, 0, 220f * t), Look(Vector3.UnitZ, Vector3.UnitY),
                              Origin + at(o) + new Vector3(220f * t, 0, 0), Look(Vector3.UnitX, bUp)),
        };

        /// <summary>
        /// A one-circle pass: both jets at 100 m/s on the same level 60°-banked turn, one each way round, meeting nose to
        /// nose; b's circle is wider by the offset.
        /// </summary>
        private static Pass OneCircle()
        {
            const float v = 100f, bank = MathF.PI / 3f;
            float r = v * v / (9.81f * MathF.Tan(bank));
            (Vector3, Quaternion) On(float radius, float angle, int dir)
            {
                var radial = new Vector3(MathF.Sin(angle), 0, -MathF.Cos(angle)); // from the circle's centre
                var fwd = Vector3.Cross(Vector3.UnitY, radial) * -dir;             // dir +1: anticlockwise seen from above
                var up = Vector3.UnitY * MathF.Cos(bank) - radial * MathF.Sin(bank);
                return (Origin + new Vector3(0, 0, r) + radial * radius, Look(fwd, up));
            }
            return new Pass
            {
                Name = "one-circle, 100 m/s each, b wider", Closing = 2f * v, Straight = false, FarOffset = 25f,
                Pose = (t, o) =>
                {
                    float w = v / r;
                    var (pa, qa) = On(r, w * t, 1);
                    var (pb, qb) = On(r + o, -v / (r + o) * t, -1);
                    return (pa, qa, pb, qb);
                },
            };
        }

        private static IEnumerable<Pass> Passes()
        {
            yield return HeadOn("head-on, wingtip into wingtip", o => new Vector3(o, 0, 0));
            yield return HeadOn("head-on, wing over the other's inner wing", o => new Vector3(7.3f, o, 0));
            yield return HeadOn("head-on, wing over wing", o => new Vector3(9f, o, 0));
            yield return HeadOn("head-on, fin into wing", o => new Vector3(3.3f, o, 0));
            yield return HeadOn("head-on, belly over canopy", o => new Vector3(0, o, 0));
            yield return Crossing("crossing 90°, level, b above", Vector3.UnitY, o => new Vector3(0, o, 0));
            yield return Crossing("crossing 90°, b banked 90°, above", Vector3.UnitZ, o => new Vector3(0, o, 0));
            yield return Crossing("crossing 90°, level, b ahead", Vector3.UnitY, o => new Vector3(o, 0, o) / MathF.Sqrt(2f));
            yield return OneCircle();
        }

        /// <summary>b in a's body frame at time t.</summary>
        private static (Quaternion rot, Vector3 off) Relative(Pass p, float t, float o)
        {
            var (pa, qa, pb, qb) = p.Pose(t, o);
            var toA = Quaternion.Conjugate(qa);
            return (Quaternion.Normalize(toA * qb), Vector3.Transform(pb - pa, toA));
        }

        /// <summary>The drawn gap over the pass: exact (flattened) for a straight pass; swept finely in time round the meeting for a turning one.</summary>
        private static float DrawnGap(Pass p, float o, bool swept = true)
        {
            if (p.Straight || !swept)
            {
                // Flattened along the relative motion at the meeting: exact for a straight pass, a close first guess for a turning one.
                var (rot, off) = Relative(p, 0f, o);
                var (_, off1) = Relative(p, 1e-3f, o);
                return Drawn.PassGap(rot, off, Vector3.Normalize(off1 - off));
            }
            float span = 10f / p.Closing, step = 0.5f / p.Closing, best = float.MaxValue, at = 0f;
            for (float t = -span; t <= span; t += step)
            {
                var (rot, off) = Relative(p, t, o);
                float d = Drawn.Distance(rot, off);
                if (d < best) { best = d; at = t; }
            }
            float fine = 0.02f / p.Closing;
            for (float t = at - 2f * step; t <= at + 2f * step; t += fine)
            {
                var (rot, off) = Relative(p, t, o);
                best = MathF.Min(best, Drawn.Distance(rot, off));
            }
            return best;
        }

        /// <summary>The offset whose drawn gap is <paramref name="gap"/> (0: just touching), between a deep overlap and a far offset.</summary>
        private static float OffsetFor(Pass p, float gap)
        {
            float Flat(float target)
            {
                float lo = 0f, hi = p.FarOffset;
                for (int i = 0; i < 18; i++)
                {
                    float mid = (lo + hi) / 2f;
                    if (DrawnGap(p, mid, false) > target) hi = mid; else lo = mid;
                }
                return lo; // the gap here is at most the target: "touching" really touches
            }
            float o = Flat(gap);
            if (p.Straight) return o;
            // A turning pass: the flattened ruler is a first guess; walk the offset onto the swept gap, aiming a hair
            // past the target: inside it for touching, outside it for clear air.
            float slope = (Flat(gap + 0.2f) - o) / 0.2f;
            for (int i = 0; i < 3; i++) o -= (DrawnGap(p, o) - (gap > 0f ? gap + 0.005f : -0.005f)) * slope;
            return o;
        }

        /// <summary>Flies the pass tick by tick through <paramref name="collide"/>, 1.5 s either side of the meeting.</summary>
        private static bool Fly(Pass p, float o, Func<Aircraft, Aircraft, bool> collide, float phase = 0f)
        {
            var w = new World(1);
            var a = T.Jet(w, 0, Origin, Vector3.UnitZ);
            var b = T.Jet(w, 1, Origin + new Vector3(0, 0, 100), -Vector3.UnitZ);
            int n = (int)(1.5f * SimConfig.TickRate);
            for (int k = -n; k <= n; k++)
            {
                float t0 = (k - 1 + phase) * SimConfig.Dt, t1 = (k + phase) * SimConfig.Dt;
                var (pa0, qa0, pb0, qb0) = p.Pose(t0, o);
                var (pa1, qa1, pb1, qb1) = p.Pose(t1, o);
                a.PrevPosition = pa0; a.PrevRotation = qa0; a.Position = pa1; a.Rotation = qa1;
                b.PrevPosition = pb0; b.PrevRotation = qb0; b.Position = pb1; b.Rotation = qb1;
                if (collide(a, b)) return true;
            }
            return false;
        }

        /// <summary>The mid-air test before the hull: either centre through the other's 11.5 x 3 x 15 m ellipsoid times 1.5.</summary>
        private static bool Before(Aircraft a, Aircraft b)
        {
            bool Through(Aircraft point, Aircraft shape)
            {
                var half = new Vector3(11.5f, 3f, 15f) * 0.75f;
                return SimMath.PassesThroughEllipsoid(point.PrevPosition, point.Position, shape.PrevPosition, shape.Position,
                                                      Quaternion.Slerp(shape.PrevRotation, shape.Rotation, 0.5f), half);
            }
            if (SimMath.ClosestApproach(a.PrevPosition, a.Position, b.PrevPosition, b.Position) > 2f * 0.75f * 15f) return false;
            return Through(b, a) || Through(a, b);
        }

        private static readonly float[] Gaps = { 0f, 0.25f, 0.5f, 1f, 1.5f, 2f, 3f, 5f, 8f, 14f };

        [Test]
        public void PassTable()
        {
            var rows = new List<string> { "| pass | drawn gap (m) | offset (m) | hull | before |", "| --- | ---: | ---: | :---: | :---: |" };
            var wrong = new List<string>();
            foreach (var p in Passes())
                foreach (float g in Gaps)
                {
                    float o = OffsetFor(p, g);
                    float gap = DrawnGap(p, o);
                    bool hull = Fly(p, o, (a, b) => World.Collide(a, b, 1f));
                    bool before = Fly(p, o, Before);
                    rows.Add($"| {p.Name} | {(gap <= 1e-4f ? "touching" : gap.ToString("0.00"))} | {o:0.000} | {(hull ? "collide" : "-")} | {(before ? "collide" : "-")} |");
                    if (gap <= 1e-4f && !hull) wrong.Add($"{p.Name}: touching, but no collision");
                    if (gap >= 1.5f && hull) wrong.Add($"{p.Name}: {gap:0.00} m clear, but a collision");
                    if (g >= 1.5f && gap < g - 0.01f) wrong.Add($"{p.Name}: aimed at {g} m, ruler says {gap:0.00}");
                }
            TestContext.Out.WriteLine(string.Join("\n", rows));
            Assert.That(wrong, Is.Empty, string.Join("\n", wrong) + "\n" + string.Join("\n", rows));
        }

        [Test]
        public void TheFlattenedGapIsTheSweptGap()
        {
            // The straight passes' ruler (flattened along the pass) agrees with sweeping the drawn jets past each other.
            var p = Passes().First(x => x.Name.Contains("fin into wing"));
            float o = 5.5f;
            float flat = DrawnGap(p, o);
            float swept = float.MaxValue;
            for (float t = -0.03f; t <= 0.03f; t += 0.05f / p.Closing)
            {
                var (rot, off) = Relative(p, t, o);
                swept = MathF.Min(swept, Drawn.Distance(rot, off));
            }
            Assert.That(swept, Is.EqualTo(flat).Within(0.03f), $"swept {swept}, flattened {flat}");
        }

        [Test]
        public void AWingEdgeOnCannotTunnelAtSixHundredMetresASecond()
        {
            // Head-on at 300 m/s each; b rolled 90°, so its wing is a vertical blade that cuts a's wing 4 m out, with
            // nothing else near. At 10 m a tick, a centre test would step clean over it; at every phase of the tick it hits.
            var p = new Pass
            {
                Name = "blade", Closing = 600f,
                Pose = (t, o) => (Origin + new Vector3(0, 0, 300f * t), Look(Vector3.UnitZ, Vector3.UnitY),
                                  Origin + new Vector3(4f, 3.5f, -300f * t), Look(-Vector3.UnitZ, Vector3.UnitX)),
            };
            Assert.That(DrawnGap(p, 0f), Is.EqualTo(0f), "the drawn wings cross");
            for (int i = 0; i < 10; i++)
                Assert.That(Fly(p, 0f, (a, b) => World.Collide(a, b, 1f), i / 10f), Is.True, $"phase {i / 10f}");
        }
    }
}
