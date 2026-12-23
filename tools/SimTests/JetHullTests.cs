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
    /// <summary>
    /// The jets as players see them, copied from game/flight/JetModel.cs (Godot axes, nose toward −Z; <see cref="S"/>
    /// turns a point to sim axes): BuildF16 (JetModel.cs:53-109) and BuildSuperHornet (:112-171), with AddSpine (:177),
    /// AddCanopy (:188), AddTip's rail (:236), AddNozzle (:262), MeshBuilder.Loft's super-ellipse (:555) and
    /// MeshBuilder.Surface's airfoil (:581). These are the ruler the mid-air hull is held to: the tests never read the
    /// hull's own numbers.
    /// </summary>
    internal static class Drawn
    {
        public static Vector3 S(Vector3 g) => new Vector3(g.X, g.Y, -g.Z);

        public delegate (float rx, float ry, float cy) Section(float t);

        public sealed class Loft { public string Name; public float Z0, Length, Cx; public Section At; }
        public sealed class Wing { public string Name; public Vector3 RootLE, TipLE, Thick; public float RootChord, TipChord, RootT, TipT; }

        public sealed class Jet
        {
            public readonly List<Loft> Lofts = new List<Loft>();
            public readonly List<Wing> Wings = new List<Wing>();
            public readonly List<(Vector3 centre, Vector3 scale)> Canopies = new List<(Vector3, Vector3)>();
            public readonly List<(Vector3 at, float radius, float length)> Nozzles = new List<(Vector3, float, float)>(); // radius at the back, 1.18x at the front
            public readonly List<(Vector3 at, float length)> Rails = new List<(Vector3, float)>();                        // 0.07 m rods along z
        }

        private static float Smooth(float a, float b, float t)
        {
            float x = Math.Clamp((t - a) / (b - a), 0f, 1f);
            return x * x * (3f - 2f * x);
        }

        private static Vector3 M(Vector3 v, int side) => new Vector3(v.X * side, v.Y, v.Z);

        private static Loft Spine(float z0, float length, float y, float rx, float ry) => new Loft
        {
            Name = "spine", Z0 = z0, Length = length,
            At = t =>
            {
                float s = MathF.Max(0f, MathF.Sin(Math.Clamp(t, 0f, 1f) * MathF.PI)); // sin π is a hair under 0 in floats
                return (rx * MathF.Pow(s, 0.5f) + 0.01f, ry * MathF.Pow(s, 0.6f) + 0.01f, y);
            },
        };

        private static (Vector3, float) Rail(int side, Vector3 tipLE, float tipChord, float length) =>
            (M(tipLE, side) + new Vector3(0.04f * side, 0f, tipChord * 0.5f), length);

        public static readonly Jet F16 = BuildF16();
        public static readonly Jet SuperHornet = BuildSuperHornet();
        public static readonly Jet Mirage = BuildMirage();
        public static Jet Of(JetLook look) => look == JetLook.SuperHornet ? SuperHornet : look == JetLook.Mirage2000 ? Mirage : F16;

        private static Jet BuildF16()
        {
            var j = new Jet();
            j.Lofts.Add(new Loft
            {
                Name = "body", Z0 = -7.55f, Length = 14.9f,
                At = t =>
                {
                    float nose = Math.Clamp(t / 0.32f, 0f, 1f), ns = MathF.Pow(MathF.Sin(nose * MathF.PI / 2f), 0.7f);
                    return (0.62f * ns + Smooth(0.25f, 0.42f, t) * 0.26f - Smooth(0.78f, 1f, t) * 0.36f,
                            0.62f * ns + Smooth(0.3f, 0.45f, t) * 0.05f - Smooth(0.8f, 1f, t) * 0.15f, -0.1f * (1f - nose));
                },
            });
            j.Lofts.Add(new Loft
            {
                Name = "chin intake", Z0 = -3.1f, Length = 6f,
                At = t =>
                {
                    float open = Smooth(0f, 0.04f, t), fair = Smooth(0.5f, 1f, t);
                    return ((0.6f - 0.25f * fair) * open + 0.02f, (0.42f - 0.3f * fair) * open + 0.02f, -0.62f + 0.35f * fair);
                },
            });
            j.Lofts.Add(Spine(-2.5f, 8f, 0.48f, 0.4f, 0.3f));
            j.Canopies.Add((new Vector3(0f, 0.62f, -4.15f), new Vector3(0.44f, 0.5f, 1.85f)));
            Vector3 rootLE = new Vector3(0.8f, -0.05f, -1.07f), tipLE = new Vector3(4.7f, -0.05f, 2.2f);
            foreach (int side in new[] { -1, 1 })
            {
                string sd = side < 0 ? "left" : "right";
                j.Wings.Add(new Wing { Name = $"{sd} wing", RootLE = M(rootLE, side), RootChord = 4.37f, TipLE = M(tipLE, side), TipChord = 1.1f, Thick = Vector3.UnitY, RootT = 0.09f, TipT = 0.035f });
                j.Wings.Add(new Wing { Name = $"{sd} strake", RootLE = M(new Vector3(0.62f, -0.02f, -4.4f), side), RootChord = 6.6f, TipLE = M(new Vector3(1.3f, -0.04f, -0.6f), side), TipChord = 2.6f, Thick = Vector3.UnitY, RootT = 0.03f, TipT = 0.04f });
                j.Wings.Add(new Wing { Name = $"{sd} stabilator", RootLE = M(new Vector3(0.7f, -0.1f, 4.55f), side), RootChord = 2.55f, TipLE = M(new Vector3(2.85f, -0.48f, 6.4f), side), TipChord = 0.95f, Thick = Vector3.UnitY, RootT = 0.05f, TipT = 0.025f });
                j.Wings.Add(new Wing { Name = $"{sd} ventral fin", RootLE = M(new Vector3(0.45f, -0.45f, 3.2f), side), RootChord = 1.7f, TipLE = M(new Vector3(0.72f, -1.15f, 4.2f), side), TipChord = 0.9f, Thick = new Vector3(0.96f * side, 0.28f, 0f), RootT = 0.03f, TipT = 0.015f });
                j.Rails.Add(Rail(side, tipLE + new Vector3(0.12f, 0f, 0f), 1.1f, 3f));
            }
            j.Wings.Add(new Wing { Name = "fin", RootLE = new Vector3(0f, 0.55f, 2.4f), RootChord = 4.1f, TipLE = new Vector3(0f, 3.55f, 5.6f), TipChord = 1.25f, Thick = Vector3.UnitX, RootT = 0.08f, TipT = 0.035f });
            j.Nozzles.Add((new Vector3(0f, 0f, 7.35f), 0.5f, 1.1f));
            return j;
        }

        private static Jet BuildMirage()
        {
            var j = new Jet();
            j.Lofts.Add(new Loft
            {
                Name = "body", Z0 = -7.2f, Length = 14.1f,
                At = t =>
                {
                    float nose = Math.Clamp(t / 0.33f, 0f, 1f), ns = MathF.Pow(MathF.Sin(nose * MathF.PI / 2f), 0.7f);
                    return (0.56f * ns + Smooth(0.3f, 0.45f, t) * 0.1f - Smooth(0.7f, 1f, t) * 0.12f,
                            0.62f * ns + Smooth(0.3f, 0.45f, t) * 0.08f - Smooth(0.75f, 1f, t) * 0.2f, -0.12f * (1f - ns));
                },
            });
            foreach (int side in new[] { -1, 1 })
            {
                string sd = side < 0 ? "left" : "right";
                j.Lofts.Add(new Loft
                {
                    Name = $"{sd} intake", Z0 = -2.3f, Length = 5.0f, Cx = 0.72f * side,
                    At = t =>
                    {
                        float open = Smooth(0f, 0.04f, t), fair = Smooth(0.55f, 1f, t);
                        return ((0.42f - 0.2f * fair) * open + 0.02f, (0.55f - 0.25f * fair) * open + 0.02f, -0.05f - 0.05f * fair);
                    },
                });
                j.Wings.Add(new Wing { Name = $"{sd} strake", RootLE = M(new Vector3(1.05f, 0.25f, -1.9f), side), RootChord = 1.1f, TipLE = M(new Vector3(1.55f, 0.27f, -1.25f), side), TipChord = 0.35f, Thick = Vector3.UnitY, RootT = 0.02f, TipT = 0.01f });
                Vector3 rootLE = new Vector3(0.7f, -0.22f, -1.4f), tipLE = new Vector3(4.45f, -0.22f, 4.6f);
                j.Wings.Add(new Wing { Name = $"{sd} wing", RootLE = M(rootLE, side), RootChord = 7.6f, TipLE = M(tipLE, side), TipChord = 1.0f, Thick = Vector3.UnitY, RootT = 0.24f, TipT = 0.035f });
                j.Rails.Add(Rail(side, tipLE + new Vector3(0.1f, 0f, 0f), 1.0f, 2.6f));
            }
            j.Wings.Add(new Wing { Name = "fin", RootLE = new Vector3(0f, 0.5f, 1.4f), RootChord = 4.6f, TipLE = new Vector3(0f, 3.25f, 5.0f), TipChord = 1.0f, Thick = Vector3.UnitX, RootT = 0.09f, TipT = 0.03f });
            j.Lofts.Add(Spine(-2.2f, 7.4f, 0.42f, 0.36f, 0.3f));
            j.Nozzles.Add((new Vector3(0f, 0f, 6.95f), 0.5f, 1.0f));
            j.Canopies.Add((new Vector3(0f, 0.5f, -3.05f), new Vector3(0.42f, 0.54f, 1.35f)));
            return j;
        }

        private static Jet BuildSuperHornet()
        {
            var j = new Jet();
            j.Lofts.Add(new Loft
            {
                Name = "body", Z0 = -9.15f, Length = 17.5f,
                At = t =>
                {
                    float nose = Math.Clamp(t / 0.3f, 0f, 1f), ns = MathF.Pow(MathF.Sin(nose * MathF.PI / 2f), 0.65f);
                    return (0.56f * ns + Smooth(0.26f, 0.42f, t) * 0.36f - Smooth(0.62f, 1f, t) * 0.5f,
                            0.62f * ns + Smooth(0.25f, 0.4f, t) * 0.3f - Smooth(0.6f, 1f, t) * 0.55f,
                            -0.18f * (1f - ns) + 0.02f - Smooth(0.25f, 0.4f, t) * 0.08f);
                },
            });
            foreach (int side in new[] { -1, 1 })
            {
                string sd = side < 0 ? "left" : "right";
                j.Lofts.Add(new Loft
                {
                    Name = $"{sd} nacelle", Z0 = -2.2f, Length = 10.9f, Cx = 0.72f * side,
                    At = t =>
                    {
                        float grow = Smooth(0f, 0.12f, t), taper = Smooth(0.62f, 1f, t);
                        return (0.3f + 0.36f * grow - 0.2f * taper, 0.3f + 0.42f * grow - 0.22f * taper, -0.12f + 0.06f * taper);
                    },
                });
                j.Lofts.Add(new Loft
                {
                    Name = $"{sd} intake", Z0 = -2.4f, Length = 4.2f, Cx = 1.18f * side,
                    At = t =>
                    {
                        float open = Smooth(0f, 0.05f, t), fair = Smooth(0.45f, 1f, t);
                        return ((0.36f - 0.1f * fair) * open + 0.02f, (0.48f - 0.12f * fair) * open + 0.02f, -0.34f + 0.12f * fair);
                    },
                });
                j.Wings.Add(new Wing { Name = $"{sd} LEX front", RootLE = M(new Vector3(0.5f, 0.24f, -5.7f), side), RootChord = 6.3f, TipLE = M(new Vector3(1.05f, 0.2f, -3.3f), side), TipChord = 4.4f, Thick = Vector3.UnitY, RootT = 0.03f, TipT = 0.05f });
                j.Wings.Add(new Wing { Name = $"{sd} LEX middle", RootLE = M(new Vector3(1.05f, 0.2f, -3.3f), side), RootChord = 4.4f, TipLE = M(new Vector3(1.7f, 0.14f, -1.6f), side), TipChord = 3.0f, Thick = Vector3.UnitY, RootT = 0.05f, TipT = 0.06f });
                j.Wings.Add(new Wing { Name = $"{sd} LEX back", RootLE = M(new Vector3(1.7f, 0.14f, -1.6f), side), RootChord = 3.0f, TipLE = M(new Vector3(2.3f, 0.06f, -0.6f), side), TipChord = 2.4f, Thick = Vector3.UnitY, RootT = 0.06f, TipT = 0.07f });
                Vector3 rootLE = new Vector3(1.25f, 0.02f, -1.15f), tipLE = new Vector3(6.4f, 0.02f, 1.59f);
                j.Wings.Add(new Wing { Name = $"{sd} wing", RootLE = M(rootLE, side), RootChord = 4.9f, TipLE = M(tipLE, side), TipChord = 1.75f, Thick = Vector3.UnitY, RootT = 0.14f, TipT = 0.05f });
                j.Rails.Add(Rail(side, tipLE + new Vector3(0.12f, 0f, 0f), 1.75f, 3f));
                j.Wings.Add(new Wing { Name = $"{sd} stabilator", RootLE = M(new Vector3(1.15f, -0.12f, 5.6f), side), RootChord = 3.0f, TipLE = M(new Vector3(3.75f, -0.28f, 8.0f), side), TipChord = 1.0f, Thick = Vector3.UnitY, RootT = 0.07f, TipT = 0.03f });
                var cant = new Vector3(MathF.Sin(20f * MathF.PI / 180f) * side, MathF.Cos(20f * MathF.PI / 180f), 0f);
                var finRoot = new Vector3(1.0f * side, 0.55f, 1.7f);
                j.Wings.Add(new Wing { Name = $"{sd} fin", RootLE = finRoot, RootChord = 3.9f, TipLE = finRoot + cant * 2.65f + new Vector3(0f, 0f, 2.1f), TipChord = 1.5f, Thick = new Vector3(cant.Y * side, -cant.X * side, 0f), RootT = 0.08f, TipT = 0.035f });
                j.Nozzles.Add((new Vector3(0.6f * side, -0.08f, 8.75f), 0.44f, 0.9f));
            }
            j.Lofts.Add(Spine(-2.4f, 8.8f, 0.55f, 0.66f, 0.38f));
            j.Canopies.Add((new Vector3(0f, 0.6f, -3.55f), new Vector3(0.48f, 0.6f, 2.05f)));
            return j;
        }

        // MeshBuilder.Surface: the airfoil's half-thickness at chord fraction c.
        public static float Half(float c, float t) =>
            5f * t * (0.2969f * MathF.Sqrt(c) - 0.126f * c - 0.3516f * c * c + 0.2843f * c * c * c - 0.1036f * c * c * c * c) / 0.1f * 0.5f;

        /// <summary>A point on a lifting surface (Godot axes): span fraction f, chord fraction c, side +1 / −1 (the thick side and the other) or 0 (chord line).</summary>
        public static Vector3 On(Wing w, float f, float c, int side)
        {
            Vector3 le = Vector3.Lerp(w.RootLE, w.TipLE, f);
            float chord = w.RootChord + (w.TipChord - w.RootChord) * f, t = w.RootT + (w.TipT - w.RootT) * f;
            return le + new Vector3(0, 0, 1) * (c * chord) + w.Thick * (side * Half(c, t));
        }

        /// <summary>The outward normal there (Godot axes), from the airfoil's slope along the chord.</summary>
        public static Vector3 Normal(Wing w, float f, float c, int side)
        {
            float chord = w.RootChord + (w.TipChord - w.RootChord) * f, t = w.RootT + (w.TipT - w.RootT) * f;
            const float e = 1e-3f;
            float slope = (Half(c + e, t) - Half(c - e, t)) / (2f * e) / chord;
            return Vector3.Normalize(Vector3.Normalize(w.Thick) * side - new Vector3(0, 0, 1) * slope);
        }

        /// <summary>A point on a loft's ring (Godot axes) at its own t, angle a, and the ring's outward normal there.</summary>
        public static (Vector3 p, Vector3 n) OnLoft(Loft l, float t, float a)
        {
            var (rx, ry, cy) = l.At(t);
            float ca = MathF.Cos(a), sa = MathF.Sin(a);
            float px = MathF.Sign(ca) * MathF.Pow(MathF.Abs(ca), 0.8f), py = MathF.Sign(sa) * MathF.Pow(MathF.Abs(sa), 0.8f);
            var n = new Vector3(rx > 1e-4f ? MathF.Sign(px) * MathF.Pow(MathF.Abs(px), 1.5f) / rx : 0f, ry > 1e-4f ? MathF.Sign(py) * MathF.Pow(MathF.Abs(py), 1.5f) / ry : 0f, 0f);
            return (new Vector3(l.Cx + px * rx, cy + py * ry, l.Z0 + t * l.Length), n.LengthSquared() > 0f ? Vector3.Normalize(n) : Vector3.UnitY);
        }

        // ------------------------------------------------------------------ the drawn jet as convex pieces (for distances)

        private static readonly Dictionary<JetLook, (Vector3[][] pieces, Vector3[] centres, float[] radii)> _built = new Dictionary<JetLook, (Vector3[][], Vector3[], float[])>();

        /// <summary>The drawn surfaces as convex pieces, sim axes, nothing moved in: thin fuselage slices, canopies, nozzles, rails, and narrow spanwise strips of each surface.</summary>
        public static Vector3[][] Pieces(JetLook look) => Build(look).pieces;
        public static (Vector3[] centres, float[] radii) Spheres(JetLook look) { var b = Build(look); return (b.centres, b.radii); }

        private static (Vector3[][] pieces, Vector3[] centres, float[] radii) Build(JetLook look)
        {
            lock (_built)
            {
                if (_built.TryGetValue(look, out var done)) return done;
                var jet = Of(look);
                var list = new List<Vector3[]>();
                var zs = new SortedSet<float>();
                float front = jet.Lofts.Min(l => l.Z0), back = jet.Lofts.Max(l => l.Z0 + l.Length);
                foreach (var l in jet.Lofts) { zs.Add(l.Z0); zs.Add(l.Z0 + l.Length); }
                for (float z = front; z < back; z += 0.1f) zs.Add(z);
                for (int i = 1; i < 10; i++) zs.Add(front + 0.01f * i);
                var st = zs.ToList();
                for (int i = 0; i + 1 < st.Count; i++)
                {
                    float z0 = st[i], z1 = st[i + 1];
                    var pts = new List<Vector3>();
                    foreach (var l in jet.Lofts)
                    {
                        if (z0 < l.Z0 - 1e-4f || z1 > l.Z0 + l.Length + 1e-4f) continue;
                        foreach (float z in new[] { z0, z1 })
                            for (int k = 0; k < 32; k++) pts.Add(S(OnLoft(l, Math.Clamp((z - l.Z0) / l.Length, 0f, 1f), k * MathF.Tau / 32f).p));
                    }
                    if (pts.Count > 0) list.Add(pts.ToArray());
                }
                foreach (var (c, sc) in jet.Canopies)
                {
                    var pts = new List<Vector3>();
                    for (int i = 0; i <= 16; i++)
                    for (int k = 0; k < 24; k++)
                    {
                        float th = MathF.PI * i / 16f, ph = MathF.Tau * k / 24f;
                        pts.Add(S(c + new Vector3(MathF.Sin(th) * MathF.Cos(ph), MathF.Sin(th) * MathF.Sin(ph), MathF.Cos(th)) * sc));
                    }
                    list.Add(pts.ToArray());
                }
                foreach (var (at, r, len) in jet.Nozzles)
                {
                    var pts = new List<Vector3>();
                    for (int k = 0; k < 32; k++)
                    {
                        float a = k * MathF.Tau / 32f;
                        pts.Add(S(at + new Vector3(1.18f * r * MathF.Cos(a), 1.18f * r * MathF.Sin(a), -len / 2f)));
                        pts.Add(S(at + new Vector3(r * MathF.Cos(a), r * MathF.Sin(a), len / 2f)));
                    }
                    list.Add(pts.ToArray());
                }
                foreach (var (at, len) in jet.Rails)
                {
                    var pts = new List<Vector3>();
                    for (int k = 0; k < 12; k++)
                    {
                        float a = k * MathF.Tau / 12f;
                        foreach (float dz in new[] { -len / 2f, len / 2f }) pts.Add(S(at + new Vector3(0.07f * MathF.Cos(a), 0.07f * MathF.Sin(a), dz)));
                    }
                    list.Add(pts.ToArray());
                }
                foreach (var w in jet.Wings)
                {
                    const int strips = 16, chordSteps = 30;
                    for (int s = 0; s < strips; s++)
                    {
                        var pts = new List<Vector3>();
                        foreach (float f in new[] { s / (float)strips, (s + 1) / (float)strips })
                            for (int k = 0; k <= chordSteps; k++)
                            {
                                float c = 0.5f - 0.5f * MathF.Cos(MathF.PI * k / chordSteps);
                                pts.Add(S(On(w, f, c, 1)));
                                pts.Add(S(On(w, f, c, -1)));
                            }
                        list.Add(pts.ToArray());
                    }
                }
                var pieces = list.ToArray();
                var centres = new Vector3[pieces.Length];
                var radii = new float[pieces.Length];
                for (int i = 0; i < pieces.Length; i++)
                {
                    Vector3 lo = pieces[i][0], hi = lo;
                    foreach (var p in pieces[i]) { lo = Vector3.Min(lo, p); hi = Vector3.Max(hi, p); }
                    centres[i] = (lo + hi) / 2f;
                    radii[i] = pieces[i].Max(p => (p - centres[i]).Length());
                }
                return _built[look] = (pieces, centres, radii);
            }
        }

        /// <summary>Distance from a body-frame point (sim axes) to the drawn jet; 0 inside.</summary>
        public static float PointDistance(JetLook look, Vector3 p)
        {
            var b = Build(look);
            var pt = new[] { p };
            return Closest(1, b.pieces.Length, (_, j) => (p - b.centres[j]).Length() - b.radii[j],
                           (_, j) => Convex.Distance(pt, b.pieces[j], Quaternion.Identity, Vector3.Zero));
        }

        /// <summary>Distance between the drawn surfaces of two jets: b turned by rot and moved by off into a's body frame.</summary>
        public static float Distance(JetLook la, JetLook lb, Quaternion rot, Vector3 off)
        {
            var pa = Pieces(la);
            var pb = Pieces(lb);
            var (ca, ra) = Spheres(la);
            var (cbs, rb) = Spheres(lb);
            var cb = new Vector3[pb.Length];
            for (int j = 0; j < pb.Length; j++) cb[j] = Vector3.Transform(cbs[j], rot) + off;
            return Closest(pa.Length, pb.Length, (i, j) => (cb[j] - ca[i]).Length() - ra[i] - rb[j],
                           (i, j) => Convex.Distance(pa[i], pb[j], rot, off));
        }

        /// <summary>
        /// The least distance over every pair of pieces, given each pair's lower bound (bounding spheres) and its exact
        /// distance: the pair with the lowest bound first, then only the pairs whose bound is under the best so far.
        /// </summary>
        public static float Closest(int na, int nb, Func<int, int, float> bound, Func<int, int, float> exact)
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
        public static float PassGap(JetLook la, JetLook lb, Quaternion rot, Vector3 off, Vector3 d)
        {
            if (_flat == null || _flatRot != rot || _flatD != d || _flatLooks != (la, lb))
            {
                Vector3 P(Vector3 v) => v - Vector3.Dot(v, d) * d;
                var pa = Pieces(la).Select(p => p.Select(P).ToArray()).ToArray();
                var pb = Pieces(lb).Select(p => p.Select(v => P(Vector3.Transform(v, rot))).ToArray()).ToArray();
                Vector3 Mid(Vector3[] p) => p.Aggregate(Vector3.Zero, (s, v) => s + v) / p.Length;
                var ca = pa.Select(Mid).ToArray();
                var cb = pb.Select(Mid).ToArray();
                _flat = (pa, pb, ca, cb,
                         pa.Select((p, i) => p.Max(v => (v - ca[i]).Length())).ToArray(),
                         pb.Select((p, i) => p.Max(v => (v - cb[i]).Length())).ToArray());
                _flatRot = rot;
                _flatD = d;
                _flatLooks = (la, lb);
            }
            var (fa, fb, fca, fcb, fra, frb) = _flat.Value;
            Vector3 shift = off - Vector3.Dot(off, d) * d;
            return Closest(fa.Length, fb.Length, (i, j) => (fcb[j] + shift - fca[i]).Length() - fra[i] - frb[j],
                           (i, j) => Convex.Distance(fa[i], fb[j], Quaternion.Identity, shift));
        }

        private static (Vector3[][], Vector3[][], Vector3[], Vector3[], float[], float[])? _flat;
        private static Quaternion _flatRot;
        private static Vector3 _flatD;
        private static (JetLook, JetLook) _flatLooks;
    }

    /// <summary>The mid-air hull (Flight.JetHull) against the drawn jet, and scripted passes against the drawn gap.</summary>
    public class JetHullTests
    {
        private static JetHull Hull(JetLook look) => JetHull.Drawn(look);
        private static readonly JetLook[] Looks = { JetLook.F16, JetLook.SuperHornet, JetLook.Mirage2000 };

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

        // ------------------------------------------------------------------ the hull against the drawn jet

        /// <summary>Points on the drawn jet (sim axes), named, each with its outward normal.</summary>
        private static IEnumerable<(string name, Vector3 p, Vector3 n)> DrawnPoints(JetLook look, float[] fs, float[] cs, int around)
        {
            var jet = Drawn.Of(look);
            foreach (var w in jet.Wings)
            {
                foreach (float f in new[] { 0f, 1f })
                    foreach (float c in new[] { 0f, 1f })
                        yield return ($"{w.Name} corner f{f} c{c}", Drawn.S(Drawn.On(w, f, c, 0)), Drawn.S(Drawn.Normal(w, f, c == 0f ? 0.001f : 0.999f, 1)));
                foreach (float f in fs)
                    foreach (float c in cs)
                        foreach (int side in new[] { -1, 1 })
                            yield return ($"{w.Name} f{f} c{c} side{side}", Drawn.S(Drawn.On(w, f, c, side)), Drawn.S(Drawn.Normal(w, f, c, side)));
                foreach (float f in new[] { 0f, 1f })
                    foreach (int side in new[] { -1, 1 })
                        yield return ($"{w.Name} f{f} thickest side{side}", Drawn.S(Drawn.On(w, f, 0.3f, side)), Drawn.S(Drawn.Normal(w, f, 0.3f, side)));
            }
            foreach (var l in jet.Lofts)
            {
                yield return ($"{l.Name} front", Drawn.S(Drawn.OnLoft(l, 0f, 0f).p - new Vector3(Drawn.OnLoft(l, 0f, 0f).p.X - l.Cx, 0f, 0f)), Drawn.S(-Vector3.UnitZ));
                foreach (float t in new[] { 0.05f, 0.15f, 0.3f, 0.45f, 0.6f, 0.75f, 0.9f, 0.98f })
                    for (int k = 0; k < around; k++)
                    {
                        var (p, n) = Drawn.OnLoft(l, t, k * MathF.Tau / around);
                        yield return ($"{l.Name} t{t} ring {k}", Drawn.S(p), Drawn.S(n));
                    }
            }
            foreach (var (c, sc) in jet.Canopies)
            {
                yield return ("canopy top", Drawn.S(c + new Vector3(0, sc.Y, 0)), Vector3.UnitY);
                yield return ("canopy side", Drawn.S(c + new Vector3(sc.X, 0, 0)), Vector3.UnitX);
            }
            foreach (var (at, r, len) in jet.Nozzles)
            {
                yield return ("nozzle end", Drawn.S(at + new Vector3(0, 0, len / 2f)), -Vector3.UnitZ);
                yield return ("nozzle rim top", Drawn.S(at + new Vector3(0, r, len / 2f)), Vector3.UnitY);
                yield return ("nozzle front, side", Drawn.S(at + new Vector3(1.18f * r * MathF.Sign(at.X + 1e-3f), 0, -len / 2f)), Vector3.UnitX * MathF.Sign(at.X + 1e-3f));
            }
            foreach (var (at, len) in jet.Rails)
            {
                float side = MathF.Sign(at.X);
                foreach (float dz in new[] { -len / 2f, len / 2f })
                    yield return ($"rail end {dz:+0.0;-0.0} side {side}", Drawn.S(at + new Vector3(0.07f * side, 0, dz)), Vector3.UnitX * side);
            }
        }

        private static readonly float[] Grid = { 0.2f, 0.5f, 0.8f };

        [TestCase(JetLook.F16)]
        [TestCase(JetLook.SuperHornet)]
        [TestCase(JetLook.Mirage2000)]
        public void EveryDrawnPointIsInsideTheHull(JetLook look)
        {
            var hull = Hull(look);
            var outside = DrawnPoints(look, Grid, Grid, 16).Where(p => hull.SurfaceDistance(p.p) > 1e-4f)
                .Select(p => $"{p.name}: {hull.SurfaceDistance(p.p):0.000} m out").ToList();
            Assert.That(outside, Is.Empty, string.Join("\n", outside));
        }

        /// <summary>
        /// Points 0.3 m out from the drawn surface along its normal, wherever that leaves them 0.3 m clear of the whole
        /// drawn jet (not over another part): the hull may reach them but not past.
        /// </summary>
        [TestCase(JetLook.F16)]
        [TestCase(JetLook.SuperHornet)]
        [TestCase(JetLook.Mirage2000)]
        public void TheHullOverboundsTheDrawnJetByAtMostThirtyCentimetres(JetLook look)
        {
            var hull = Hull(look);
            const float d = 0.3f;
            var cs = new[] { 0.2f, 0.4f, 0.6f, 0.8f };
            var checkedPoints = DrawnPoints(look, Grid, cs, 12).Select(p => (p.name, q: p.p + p.n * d))
                .Where(p => Drawn.PointDistance(look, p.q) >= d - 0.005f).ToList();
            Assert.That(checkedPoints.Count, Is.GreaterThan(150), "enough points clear of the jet to say something (the Mirage, fewest parts, has ~180)");
            var inside = checkedPoints.Where(p => hull.SurfaceDistance(p.q) < -0.005f).Select(p => $"{p.name}: {-hull.SurfaceDistance(p.q):0.000} m in").ToList();
            Assert.That(inside, Is.Empty, string.Join("\n", inside));
        }

        [TestCase(JetLook.F16)]
        [TestCase(JetLook.SuperHornet)]
        [TestCase(JetLook.Mirage2000)]
        public void PointsAMetreClearOfTheDrawnJetAreOutside(JetLook look)
        {
            var jet = Drawn.Of(look);
            var hull = Hull(look);
            var spine = jet.Lofts.First(l => l.Name == "spine");
            var wing = jet.Wings.First(w => w.Name == "right wing");
            var fin = jet.Wings.First(w => w.Name.EndsWith("fin") && !w.Name.Contains("ventral") && (w.Name == "fin" || w.Name.StartsWith("right")));
            var body = jet.Lofts.First(l => l.Name == "body");
            var (cc, cs) = jet.Canopies[0];
            var points = new (string, Vector3)[]
            {
                ("above the canopy", Drawn.S(cc + new Vector3(0, cs.Y + 1f, 0))),
                ("above the spine aft of the canopy", Drawn.S(Drawn.OnLoft(spine, 0.4f, MathF.PI / 2f).p + Vector3.UnitY)),
                ("above mid-span, mid-chord", Drawn.S(Drawn.On(wing, 0.5f, 0.5f, 1) + Vector3.UnitY)),
                ("beside the fin", Drawn.S(Drawn.On(fin, 0.5f, 0.5f, 1) + Vector3.Normalize(fin.Thick))),
                ("ahead of the nose", Drawn.S(Drawn.OnLoft(body, 0f, 0f).p - new Vector3(0, 0, 1f))),
            };
            foreach (var (name, p) in points)
            {
                Assert.That(Drawn.PointDistance(look, p), Is.GreaterThan(0.99f), $"{name} is a metre clear of the drawn jet");
                Assert.That(hull.SurfaceDistance(p), Is.GreaterThan(0.5f), name);
            }
        }

        [Test]
        public void TheHullScalesWithTheAirframeAndTheSetting()
        {
            var frame = new Airframe { Span = 23f, Height = 3f, Length = 15f };
            var wide = JetHull.For(JetLook.F16, frame, 1f);
            var wing = Drawn.F16.Wings.First(w => w.Name == "right wing");
            var tip = Drawn.S(Drawn.On(wing, 1f, 0.5f, 0) * new Vector3(2f, 1f, 1f));
            Assert.That(wide.SurfaceDistance(tip), Is.LessThanOrEqualTo(0f));
            Assert.That(JetHull.Drawn(JetLook.F16).SurfaceDistance(tip), Is.GreaterThan(4f));
            Assert.That(JetHull.For(JetLook.F16, FlightDefaults.Frame, 1f), Is.SameAs(JetHull.Drawn(JetLook.F16)));
            Assert.That(JetHull.For(JetLook.SuperHornet, FlightDefaults.Frame, 1f), Is.SameAs(JetHull.Drawn(JetLook.SuperHornet)));
            Assert.That(JetHull.For(JetLook.F16, FlightDefaults.Frame, 2f).Bound, Is.EqualTo(2f * JetHull.Drawn(JetLook.F16).Bound).Within(1e-3));
        }

        [Test]
        public void TheGameJetsAreDrawnAsTheF16AndTheSuperHornet()
        {
            Assert.That(AircraftDefs.RateJet.Look, Is.EqualTo(JetLook.F16Model));
            Assert.That(AircraftDefs.RadiusJet.Look, Is.EqualTo(JetLook.SuperHornetModel));
            Assert.That(AircraftDefs.Base.Look, Is.EqualTo(JetLook.F16));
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
            public AircraftDef A = Delta, B = Delta;
        }

        private static readonly Vector3 Origin = new Vector3(0, 5000, 0);

        // The passes fly the looks built in code: their drawn shape is known exactly, so the gap is too. The game's jets,
        // drawn from model files, go through the same World.Collide; JetModelHullTests holds their hulls to the files.
        private static readonly AircraftDef Delta = new AircraftDef { Type = AircraftType.RateJet, Name = "Mirage", Look = JetLook.Mirage2000 };
        private static readonly AircraftDef Viper = new AircraftDef { Type = AircraftType.RadiusJet, Name = "F-16", Look = JetLook.F16 };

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
        private static Pass OneCircle(AircraftDef b = null, string name = "one-circle, 100 m/s each, b wider")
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
                Name = name, Closing = 2f * v, Straight = false, FarOffset = 25f, B = b ?? Delta,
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
            yield return HeadOn("head-on, wing over the other's inner wing", o => new Vector3(6.3f, o, 0));
            yield return HeadOn("head-on, wing over wing", o => new Vector3(7.5f, o, 0));
            yield return HeadOn("head-on, fin into wing", o => new Vector3(3f, o, 0));
            yield return HeadOn("head-on, belly over canopy", o => new Vector3(0, o, 0));
            yield return Crossing("crossing 90°, level, b above", Vector3.UnitY, o => new Vector3(0, o, 0));
            yield return Crossing("crossing 90°, b banked 90°, above", Vector3.UnitZ, o => new Vector3(0, o, 0));
            yield return Crossing("crossing 90°, level, b ahead", Vector3.UnitY, o => new Vector3(o, 0, o) / MathF.Sqrt(2f));
            yield return OneCircle();
            // Two different shapes meet: a Mirage 2000 (9.1 m span) and an F-16.
            var tips = HeadOn("Mirage v F-16 head-on, wingtip into wingtip", o => new Vector3(o, 0, 0));
            tips.B = Viper;
            yield return tips;
            yield return OneCircle(Viper, "Mirage v F-16 one-circle, 100 m/s each, F-16 wider");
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
                return Drawn.PassGap(p.A.Look, p.B.Look, rot, off, Vector3.Normalize(off1 - off));
            }
            float span = 10f / p.Closing, step = 0.5f / p.Closing, best = float.MaxValue, at = 0f;
            for (float t = -span; t <= span; t += step)
            {
                var (rot, off) = Relative(p, t, o);
                float d = Drawn.Distance(p.A.Look, p.B.Look, rot, off);
                if (d < best) { best = d; at = t; }
            }
            float fine = 0.02f / p.Closing;
            for (float t = at - 2f * step; t <= at + 2f * step; t += fine)
            {
                var (rot, off) = Relative(p, t, o);
                best = MathF.Min(best, Drawn.Distance(p.A.Look, p.B.Look, rot, off));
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
            var a = w.Spawn(p.A.Type, 0, Origin, Vector3.UnitZ, 220f, null);
            var b = w.Spawn(p.B.Type, 1, Origin + new Vector3(0, 0, 100), -Vector3.UnitZ, 220f, null);
            a.Def = p.A;
            b.Def = p.B;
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
                swept = MathF.Min(swept, Drawn.Distance(p.A.Look, p.B.Look, rot, off));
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
