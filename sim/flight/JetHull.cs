using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Globalization;
using System.Numerics;

namespace AllTheCircles.Sim.Flight
{
    /// <summary>
    /// The jet's shape for mid-airs: the jet players see (game/flight/JetModel.cs, one per <see cref="JetLook"/>), as
    /// convex parts plus one skin. Each part is the convex hull of a few points (the "core"), set <see cref="Inset"/>
    /// inside the drawn surface, so the core grown by the skin is the drawn jet to within a few centimetres on its faces
    /// (a skin past its edges and tips): fuselage slices (every loft present over the slice), canopy, nozzles, wingtip
    /// rails, and spanwise strips of every lifting surface. sim/ cannot reference game/, so the numbers are copied from
    /// JetModel: <c>BuildF16</c>, <c>BuildMirage</c> and <c>BuildSuperHornet</c> (each loft's lambda and every AddWing, AddStab, AddFin,
    /// Surface, AddTip, AddNozzle, AddSpine and AddCanopy call), and <c>MeshBuilder.Loft</c>'s super-ellipse and
    /// <c>MeshBuilder.Surface</c>'s airfoil (<c>Half</c>). Hinged surfaces are taken at zero deflection. JetModel builds
    /// nose toward −Z (Godot); here everything is built in its numbers and then turned to sim's +Z forward. The gun's hit
    /// shape is not this: it stays <see cref="Airframe"/>'s span, height and length.
    /// The looks drawn from model files have their cores in <see cref="JetHullModels"/>, made with the model.
    /// The looks drawn from model files have their cores in <see cref="JetHullModels"/>, made with the model.
    /// </summary>
    public sealed class JetHull
    {
        /// <summary>m: one skin round every part. Two jets collide when their cores come within twice this.</summary>
        public const float Skin = 0.25f;
        /// <summary>
        /// m: how far inside the drawn surface the core's points are set. A hair under the skin, so the straight edges
        /// between sampled points still reach the drawn curves between them.
        /// </summary>
        private const float Inset = Skin - 0.02f;
        /// <summary>The default airframe's span, height and length: an airframe this size gets the hull as drawn.</summary>
        public const float DefaultSpan = 11.5f, DefaultHeight = 3f, DefaultLength = 15f;

        /// <summary>Body-frame core points of each part (sim axes: +X right, +Y up, +Z forward).</summary>
        public readonly Vector3[][] Parts;
        /// <summary>Each part's bounding sphere (of its core).</summary>
        public readonly Vector3[] Centres;
        public readonly float[] Radii;
        /// <summary>m: this hull's skin.</summary>
        public readonly float SkinRadius;
        /// <summary>m from the jet's centre to the furthest point of the hull, skin included.</summary>
        public readonly float Bound;

        private static readonly JetHull F16 = new JetHull(BuildParts(F16Shape()), Skin);
        private static readonly JetHull SuperHornet = new JetHull(BuildParts(SuperHornetShape()), Skin);
        private static readonly JetHull Mirage = new JetHull(BuildParts(MirageShape()), Skin);
        // The jets drawn from model files: their cores are worked out from the same files (tools/JetModels/build.py).
        private static readonly JetHull F16Model = new JetHull(ReadParts(JetHullModels.F16), Skin);
        private static readonly JetHull SuperHornetModel = new JetHull(ReadParts(JetHullModels.F18F), Skin);

        /// <summary>The jet drawn with <paramref name="look"/>, at its drawn size.</summary>
        public static JetHull Drawn(JetLook look) => look switch
        {
            JetLook.SuperHornet => SuperHornet,
            JetLook.Mirage2000 => Mirage,
            JetLook.F16Model => F16Model,
            JetLook.SuperHornetModel => SuperHornetModel,
            _ => F16,
        };

        private static Vector3[][] ReadParts(string text)
        {
            var parts = new List<Vector3[]>();
            foreach (string line in text.Split('\n', StringSplitOptions.RemoveEmptyEntries))
            {
                string[] n = line.Split(' ', StringSplitOptions.RemoveEmptyEntries);
                if (n.Length < 3) continue;
                float Cm(int i) => int.Parse(n[i], CultureInfo.InvariantCulture) * 0.01f;
                var p = new Vector3[n.Length / 3];
                for (int i = 0; i < p.Length; i++) p[i] = Sim(new Vector3(Cm(3 * i), Cm(3 * i + 1), Cm(3 * i + 2)));
                parts.Add(p);
            }
            return parts.ToArray();
        }

        private static readonly ConcurrentDictionary<(JetLook, Vector3, float), JetHull> Cache = new ConcurrentDictionary<(JetLook, Vector3, float), JetHull>();

        private JetHull(Vector3[][] parts, float skin)
        {
            Parts = parts;
            SkinRadius = skin;
            Centres = new Vector3[parts.Length];
            Radii = new float[parts.Length];
            for (int i = 0; i < parts.Length; i++)
            {
                Vector3 lo = parts[i][0], hi = parts[i][0];
                foreach (var p in parts[i]) { lo = Vector3.Min(lo, p); hi = Vector3.Max(hi, p); }
                Vector3 c = (lo + hi) * 0.5f;
                float r = 0f;
                foreach (var p in parts[i]) r = MathF.Max(r, (p - c).Length());
                Centres[i] = c;
                Radii[i] = r;
                Bound = MathF.Max(Bound, c.Length() + r + skin);
            }
        }

        /// <summary>
        /// The hull of a jet drawn with <paramref name="look"/> on <paramref name="frame"/>: scaled per axis by the
        /// airframe's span, height and length against the default airframe's (so a harness variant of another size stays
        /// in proportion), and as a whole by <paramref name="scale"/> (<see cref="SimConfig.CollisionScale"/>).
        /// </summary>
        public static JetHull For(JetLook look, Airframe frame, float scale)
        {
            var axes = new Vector3(frame.Span / DefaultSpan, frame.Height / DefaultHeight, frame.Length / DefaultLength);
            var drawn = Drawn(look);
            if (axes == Vector3.One && scale == 1f) return drawn;
            return Cache.GetOrAdd((look, axes, scale), k =>
            {
                var parts = new Vector3[drawn.Parts.Length][];
                for (int i = 0; i < parts.Length; i++)
                {
                    parts[i] = new Vector3[drawn.Parts[i].Length];
                    for (int j = 0; j < parts[i].Length; j++) parts[i][j] = drawn.Parts[i][j] * k.Item2 * k.Item3;
                }
                return new JetHull(parts, Skin * k.Item3);
            });
        }

        /// <summary>Body-frame distance from <paramref name="p"/> to the hull's surface: negative inside.</summary>
        public float SurfaceDistance(Vector3 p)
        {
            var pt = new[] { p };
            float best = float.MaxValue;
            for (int i = 0; i < Parts.Length; i++)
            {
                if ((p - Centres[i]).Length() - Radii[i] > best) continue;
                best = MathF.Min(best, Convex.Distance(pt, Parts[i], Quaternion.Identity, Vector3.Zero));
            }
            return best - SkinRadius;
        }

        /// <summary>
        /// Whether hull <paramref name="b"/>, turned by <paramref name="rot"/> and moved by <paramref name="off"/> into
        /// <paramref name="a"/>'s body frame, touches <paramref name="a"/>: some part of each within the two skins.
        /// </summary>
        public static bool Touch(JetHull a, JetHull b, Quaternion rot, Vector3 off)
        {
            float skins = a.SkinRadius + b.SkinRadius;
            if (off.Length() > a.Bound + b.Bound) return false;
            for (int j = 0; j < b.Parts.Length; j++)
            {
                Vector3 cb = Vector3.Transform(b.Centres[j], rot) + off;
                float rb = b.Radii[j] + skins;
                if (cb.Length() > a.Bound + rb) continue;
                for (int i = 0; i < a.Parts.Length; i++)
                {
                    if ((cb - a.Centres[i]).Length() > rb + a.Radii[i]) continue;
                    if (Convex.Within(a.Parts[i], b.Parts[j], rot, off, skins)) return true;
                }
            }
            return false;
        }

        // ------------------------------------------------------------------ building (JetModel's numbers)

        private static Vector3 Sim(Vector3 g) => new Vector3(g.X, g.Y, -g.Z); // Godot (nose −Z) to sim (nose +Z)

        private static float Smooth(float a, float b, float t)
        {
            float x = Math.Clamp((t - a) / (b - a), 0f, 1f);
            return x * x * (3f - 2f * x);
        }

        /// <summary>A loft's section at its own 0..1 along: half-width, half-height, centre height.</summary>
        private delegate (float rx, float ry, float cy) Section(float t);

        /// <summary>The drawn jet as JetModel builds it (Godot axes, right side mirrored to the left where JetModel loops over sides).</summary>
        private sealed class Shape
        {
            public readonly List<(float z0, float length, float cx, Section section)> Lofts = new List<(float, float, float, Section)>();
            public readonly List<(Vector3 centre, Vector3 scale)> Canopies = new List<(Vector3, Vector3)>();
            /// <summary>JetModel.AddNozzle: a cylinder round z, <c>radius</c> at its back end and 1.18 times that at its front.</summary>
            public readonly List<(Vector3 at, float radius, float length)> Nozzles = new List<(Vector3, float, float)>();
            /// <summary>JetModel.AddTip's launch rail: a 0.07 m rod along z.</summary>
            public readonly List<(Vector3 at, float length)> Rails = new List<(Vector3, float)>();
            public readonly List<(Vector3 rootLE, float rootChord, Vector3 tipLE, float tipChord, Vector3 thick, float rootT, float tipT, int strips)> Surfaces =
                new List<(Vector3, float, Vector3, float, Vector3, float, float, int)>();

            public void Spine(float z0, float length, float y, float rx, float ry) => Lofts.Add((z0, length, 0f, t =>
            {
                float s = MathF.Max(0f, MathF.Sin(Math.Clamp(t, 0f, 1f) * MathF.PI)); // sin π is a hair under 0 in floats
                return (rx * MathF.Pow(s, 0.5f) + 0.01f, ry * MathF.Pow(s, 0.6f) + 0.01f, y);
            }));

            public void Tip(int side, Vector3 tipLE, float tipChord, float railLength) =>
                Rails.Add((M(tipLE, side) + new Vector3(0.04f * side, 0f, tipChord * 0.5f), railLength));
        }

        private static Vector3 M(Vector3 v, int side) => new Vector3(v.X * side, v.Y, v.Z);

        /// <summary>JetModel.BuildF16.</summary>
        private static Shape F16Shape()
        {
            var s = new Shape();
            s.Lofts.Add((-7.55f, 14.9f, 0f, t =>
            {
                float nose = Math.Clamp(t / 0.32f, 0f, 1f);
                float ns = MathF.Pow(MathF.Sin(nose * MathF.PI / 2f), 0.7f);
                return (0.62f * ns + Smooth(0.25f, 0.42f, t) * 0.26f - Smooth(0.78f, 1f, t) * 0.36f,
                        0.62f * ns + Smooth(0.3f, 0.45f, t) * 0.05f - Smooth(0.8f, 1f, t) * 0.15f,
                        -0.1f * (1f - nose));
            }));
            s.Lofts.Add((-3.1f, 6f, 0f, t =>
            {
                float open = Smooth(0f, 0.04f, t), fair = Smooth(0.5f, 1f, t);
                return ((0.6f - 0.25f * fair) * open + 0.02f, (0.42f - 0.3f * fair) * open + 0.02f, -0.62f + 0.35f * fair);
            }));
            s.Spine(-2.5f, 8f, 0.48f, 0.4f, 0.3f);
            s.Canopies.Add((new Vector3(0f, 0.62f, -4.15f), new Vector3(0.44f, 0.5f, 1.85f)));
            var up = Vector3.UnitY;
            Vector3 rootLE = new Vector3(0.8f, -0.05f, -1.07f), tipLE = new Vector3(4.7f, -0.05f, 2.2f);
            foreach (int side in new[] { -1, 1 })
            {
                s.Surfaces.Add((M(rootLE, side), 4.37f, M(tipLE, side), 1.1f, up, 0.09f, 0.035f, 4));
                s.Surfaces.Add((M(new Vector3(0.62f, -0.02f, -4.4f), side), 6.6f, M(new Vector3(1.3f, -0.04f, -0.6f), side), 2.6f, up, 0.03f, 0.04f, 2));
                s.Surfaces.Add((M(new Vector3(0.7f, -0.1f, 4.55f), side), 2.55f, M(new Vector3(2.85f, -0.48f, 6.4f), side), 0.95f, up, 0.05f, 0.025f, 2));
                s.Surfaces.Add((M(new Vector3(0.45f, -0.45f, 3.2f), side), 1.7f, M(new Vector3(0.72f, -1.15f, 4.2f), side), 0.9f,
                                new Vector3(0.96f * side, 0.28f, 0f), 0.03f, 0.015f, 1));
                s.Tip(side, tipLE + new Vector3(0.12f, 0f, 0f), 1.1f, 3f);
            }
            s.Surfaces.Add((new Vector3(0f, 0.55f, 2.4f), 4.1f, new Vector3(0f, 3.55f, 5.6f), 1.25f, Vector3.UnitX, 0.08f, 0.035f, 3));
            s.Nozzles.Add((new Vector3(0f, 0f, 7.35f), 0.5f, 1.1f));
            return s;
        }

        /// <summary>JetModel.BuildSuperHornet (F/A-18F proportions). The canopy, a loft in JetModel, is taken as the ellipsoid round it.</summary>
        private static Shape SuperHornetShape()
        {
            var s = new Shape();
            s.Lofts.Add((-9.15f, 17.5f, 0f, t =>
            {
                float nose = Math.Clamp(t / 0.3f, 0f, 1f);
                float ns = MathF.Pow(MathF.Sin(nose * MathF.PI / 2f), 0.65f);
                return (0.56f * ns + Smooth(0.26f, 0.42f, t) * 0.36f - Smooth(0.62f, 1f, t) * 0.5f,
                        0.62f * ns + Smooth(0.25f, 0.4f, t) * 0.3f - Smooth(0.6f, 1f, t) * 0.55f,
                        -0.18f * (1f - ns) + 0.02f - Smooth(0.25f, 0.4f, t) * 0.08f);
            }));
            var up = Vector3.UnitY;
            foreach (int side in new[] { -1, 1 })
            {
                s.Lofts.Add((-2.2f, 10.9f, 0.72f * side, t =>
                {
                    float grow = Smooth(0f, 0.12f, t), taper = Smooth(0.62f, 1f, t);
                    return (0.3f + 0.36f * grow - 0.2f * taper, 0.3f + 0.42f * grow - 0.22f * taper, -0.12f + 0.06f * taper);
                }));
                s.Lofts.Add((-2.4f, 4.2f, 1.18f * side, t =>
                {
                    float open = Smooth(0f, 0.05f, t), fair = Smooth(0.45f, 1f, t);
                    return ((0.36f - 0.1f * fair) * open + 0.02f, (0.48f - 0.12f * fair) * open + 0.02f, -0.34f + 0.12f * fair);
                }));
                s.Surfaces.Add((M(new Vector3(0.5f, 0.24f, -5.7f), side), 6.3f, M(new Vector3(1.05f, 0.2f, -3.3f), side), 4.4f, up, 0.03f, 0.05f, 2));
                s.Surfaces.Add((M(new Vector3(1.05f, 0.2f, -3.3f), side), 4.4f, M(new Vector3(1.7f, 0.14f, -1.6f), side), 3.0f, up, 0.05f, 0.06f, 1));
                s.Surfaces.Add((M(new Vector3(1.7f, 0.14f, -1.6f), side), 3.0f, M(new Vector3(2.3f, 0.06f, -0.6f), side), 2.4f, up, 0.06f, 0.07f, 1));
                Vector3 rootLE = new Vector3(1.25f, 0.02f, -1.15f), tipLE = new Vector3(6.4f, 0.02f, 1.59f);
                s.Surfaces.Add((M(rootLE, side), 4.9f, M(tipLE, side), 1.75f, up, 0.14f, 0.05f, 4));
                s.Tip(side, tipLE + new Vector3(0.12f, 0f, 0f), 1.75f, 3f);
                s.Surfaces.Add((M(new Vector3(1.15f, -0.12f, 5.6f), side), 3.0f, M(new Vector3(3.75f, -0.28f, 8.0f), side), 1.0f, up, 0.07f, 0.03f, 2));
                float c20 = MathF.Cos(20f * MathF.PI / 180f), s20 = MathF.Sin(20f * MathF.PI / 180f);
                var cant = new Vector3(s20 * side, c20, 0f);
                var finRoot = new Vector3(1.0f * side, 0.55f, 1.7f);
                s.Surfaces.Add((finRoot, 3.9f, finRoot + cant * 2.65f + new Vector3(0f, 0f, 2.1f), 1.5f, new Vector3(cant.Y * side, -cant.X * side, 0f), 0.08f, 0.035f, 3));
                s.Nozzles.Add((new Vector3(0.6f * side, -0.08f, 8.75f), 0.44f, 0.9f));
            }
            s.Spine(-2.4f, 8.8f, 0.55f, 0.66f, 0.38f);
            s.Canopies.Add((new Vector3(0f, 0.6f, -3.55f), new Vector3(0.48f, 0.6f, 2.05f)));
            return s;
        }

        /// <summary>JetModel.BuildMirage (the rate jet). The canopy, a loft in JetModel, is taken as the ellipsoid round it; the pitot probe and shock cones are left out (a few centimetres wide, inside the skin's reach).</summary>
        private static Shape MirageShape()
        {
            var s = new Shape();
            s.Lofts.Add((-7.2f, 14.1f, 0f, t =>
            {
                float nose = Math.Clamp(t / 0.33f, 0f, 1f);
                float ns = MathF.Pow(MathF.Sin(nose * MathF.PI / 2f), 0.7f);
                return (0.56f * ns + Smooth(0.3f, 0.45f, t) * 0.1f - Smooth(0.7f, 1f, t) * 0.12f,
                        0.62f * ns + Smooth(0.3f, 0.45f, t) * 0.08f - Smooth(0.75f, 1f, t) * 0.2f,
                        -0.12f * (1f - ns));
            }));
            var up = Vector3.UnitY;
            foreach (int side in new[] { -1, 1 })
            {
                s.Lofts.Add((-2.3f, 5.0f, 0.72f * side, t =>
                {
                    float open = Smooth(0f, 0.04f, t), fair = Smooth(0.55f, 1f, t);
                    return ((0.42f - 0.2f * fair) * open + 0.02f, (0.55f - 0.25f * fair) * open + 0.02f, -0.05f - 0.05f * fair);
                }));
                s.Surfaces.Add((M(new Vector3(1.05f, 0.25f, -1.9f), side), 1.1f, M(new Vector3(1.55f, 0.27f, -1.25f), side), 0.35f, up, 0.02f, 0.01f, 1));
                Vector3 rootLE = new Vector3(0.7f, -0.22f, -1.4f), tipLE = new Vector3(4.45f, -0.22f, 4.6f);
                s.Surfaces.Add((M(rootLE, side), 7.6f, M(tipLE, side), 1.0f, up, 0.24f, 0.035f, 4));
                s.Tip(side, tipLE + new Vector3(0.1f, 0f, 0f), 1.0f, 2.6f);
            }
            s.Surfaces.Add((new Vector3(0f, 0.5f, 1.4f), 4.6f, new Vector3(0f, 3.25f, 5.0f), 1.0f, Vector3.UnitX, 0.09f, 0.03f, 3));
            s.Spine(-2.2f, 7.4f, 0.42f, 0.36f, 0.3f);
            s.Nozzles.Add((new Vector3(0f, 0f, 6.95f), 0.5f, 1.0f));
            s.Canopies.Add((new Vector3(0f, 0.5f, -3.05f), new Vector3(0.42f, 0.54f, 1.35f)));
            return s;
        }

        /// <summary>A Loft's section ring (super-ellipse |x/rx|^2.5 + |y/ry|^2.5 = 1, as MeshBuilder.Loft draws it), each point moved <see cref="Inset"/> in along its normal, never past the centre.</summary>
        private static void Ring(List<Vector3> into, float cx, float z, (float rx, float ry, float cy) s, int around = 16)
        {
            for (int j = 0; j < around; j++)
            {
                float a = j * MathF.Tau / around;
                float ca = MathF.Cos(a), sa = MathF.Sin(a);
                float px = MathF.Sign(ca) * MathF.Pow(MathF.Abs(ca), 0.8f), py = MathF.Sign(sa) * MathF.Pow(MathF.Abs(sa), 0.8f);
                // Gradient of the super-ellipse: (sign·|px|^1.5 / rx, sign·|py|^1.5 / ry).
                float nx = s.rx > 1e-4f ? MathF.Sign(px) * MathF.Pow(MathF.Abs(px), 1.5f) / s.rx : 0f;
                float ny = s.ry > 1e-4f ? MathF.Sign(py) * MathF.Pow(MathF.Abs(py), 1.5f) / s.ry : 0f;
                float nl = MathF.Sqrt(nx * nx + ny * ny);
                float x = px * s.rx, y = py * s.ry;
                if (nl > 1e-6f)
                {
                    float ix = x - Inset * nx / nl, iy = y - Inset * ny / nl;
                    x = MathF.Sign(ix) != MathF.Sign(x) ? 0f : ix;
                    y = MathF.Sign(iy) != MathF.Sign(y) ? 0f : iy;
                }
                into.Add(Sim(new Vector3(cx + x, s.cy + y, z)));
            }
        }

        // MeshBuilder.Surface's symmetric airfoil: half-thickness at chord fraction c for thickness t (and its slope).
        private static float Half(float c, float t) =>
            5f * t * (0.2969f * MathF.Sqrt(c) - 0.126f * c - 0.3516f * c * c + 0.2843f * c * c * c - 0.1036f * c * c * c * c) / 0.1f * 0.5f;
        private static float HalfSlope(float c, float t) =>
            5f * t * (0.2969f * 0.5f / MathF.Sqrt(c) - 0.126f - 2f * 0.3516f * c + 3f * 0.2843f * c * c - 4f * 0.1036f * c * c * c) / 0.1f * 0.5f;

        /// <summary>
        /// A lifting surface as MeshBuilder.Surface builds it (chord along Godot +Z, thickness along <paramref name="thick"/>),
        /// cut into <paramref name="strips"/> spanwise strips, each a part: its two end sections' airfoils, every point moved
        /// <see cref="Inset"/> in along the airfoil's normal and never past the chord line, plus the leading and trailing edges.
        /// </summary>
        private static void Surface(List<Vector3[]> parts, Vector3 rootLE, float rootChord, Vector3 tipLE, float tipChord, Vector3 thick, float rootT, float tipT, int strips)
        {
            var back = new Vector3(0f, 0f, 1f);
            Vector3[] Section(float f)
            {
                Vector3 le = Vector3.Lerp(rootLE, tipLE, f);
                float chord = rootChord + (tipChord - rootChord) * f, t = rootT + (tipT - rootT) * f;
                var pts = new List<Vector3> { le, le + back * chord };
                const int steps = 12;
                for (int k = 1; k < steps; k++)
                {
                    float c = 0.5f - 0.5f * MathF.Cos(MathF.PI * k / steps);
                    float h = Half(c, t), dh = HalfSlope(c, t) / chord; // slope per metre of chord
                    float nl = MathF.Sqrt(1f + dh * dh);
                    float along = Math.Clamp(c * chord + Inset * dh / nl, 0f, chord), across = MathF.Max(h - Inset / nl, 0f);
                    pts.Add(le + back * along + thick * across);
                    pts.Add(le + back * along - thick * across);
                }
                var o = new Vector3[pts.Count];
                for (int i = 0; i < o.Length; i++) o[i] = Sim(pts[i]);
                return o;
            }
            var prev = Section(0f);
            for (int s = 1; s <= strips; s++)
            {
                var next = Section(s / (float)strips);
                var part = new Vector3[prev.Length + next.Length];
                prev.CopyTo(part, 0);
                next.CopyTo(part, prev.Length);
                parts.Add(part);
                prev = next;
            }
        }

        private static Vector3[][] BuildParts(Shape shape)
        {
            var parts = new List<Vector3[]>();

            // Fuselage: slices between stations, each every loft present over the whole slice. Closer stations in the
            // nose, where the section changes fastest, at every loft's start and end, and just behind each start.
            float front = float.MaxValue, back = float.MinValue;
            var zs = new SortedSet<float>();
            foreach (var l in shape.Lofts)
            {
                zs.Add(l.z0);
                zs.Add(l.z0 + l.length);
                foreach (float f in new[] { 0.02f, 0.04f, 0.07f, 0.12f }) zs.Add(l.z0 + f * l.length); // intakes open within a few % of their loft
                front = MathF.Min(front, l.z0);
                back = MathF.Max(back, l.z0 + l.length);
            }
            zs.Add(front + 0.05f);
            zs.Add(front + 0.1f);
            for (float z = front; z < front + 4f; z += 0.3f) zs.Add(MathF.Round(z, 2));
            for (float z = front + 4f; z < back; z += 0.6f) zs.Add(MathF.Round(z, 2));
            var st = new List<float>(zs);
            for (int i = 0; i + 1 < st.Count; i++)
            {
                float z0 = st[i], z1 = st[i + 1];
                var pts = new List<Vector3>();
                foreach (var l in shape.Lofts)
                {
                    if (z0 < l.z0 - 1e-4f || z1 > l.z0 + l.length + 1e-4f) continue;
                    foreach (float z in new[] { z0, z1 }) Ring(pts, l.cx, z, l.section(Math.Clamp((z - l.z0) / l.length, 0f, 1f)));
                }
                if (pts.Count > 0) parts.Add(pts.ToArray());
            }

            // Canopies: JetModel's unit sphere scaled, its surface moved in along the normal.
            foreach (var (c, r) in shape.Canopies)
            {
                var pts = new List<Vector3>();
                for (int i = 0; i <= 8; i++)
                for (int j = 0; j < 12; j++)
                {
                    float th = MathF.PI * i / 8f, ph = MathF.Tau * j / 12f;
                    var u = new Vector3(MathF.Sin(th) * MathF.Cos(ph), MathF.Sin(th) * MathF.Sin(ph), MathF.Cos(th));
                    var p = u * r;
                    var n = Vector3.Normalize(p / (r * r));
                    var q = p - n * Inset;
                    if (MathF.Sign(q.X) != MathF.Sign(p.X)) q.X = 0f;
                    if (MathF.Sign(q.Y) != MathF.Sign(p.Y)) q.Y = 0f;
                    if (MathF.Sign(q.Z) != MathF.Sign(p.Z)) q.Z = 0f;
                    pts.Add(Sim(q + c));
                }
                parts.Add(pts.ToArray());
            }

            // Nozzles: rings moved in, and the end face's centre on the hull's back edge.
            foreach (var (at, radius, length) in shape.Nozzles)
            {
                var pts = new List<Vector3>();
                foreach (var (dz, rad) in new[] { (-length / 2f, radius * 1.18f), (length / 2f, radius) })
                    for (int j = 0; j < 16; j++)
                    {
                        float a = j * MathF.Tau / 16f, ri = MathF.Max(rad - Inset, 0f);
                        pts.Add(Sim(at + new Vector3(ri * MathF.Cos(a), ri * MathF.Sin(a), dz)));
                    }
                pts.Add(Sim(at + new Vector3(0f, 0f, length / 2f)));
                parts.Add(pts.ToArray());
            }

            // Wingtip rails: thinner than the skin, so the core is the rod's axis.
            foreach (var (at, length) in shape.Rails)
                parts.Add(new[] { Sim(at - new Vector3(0f, 0f, length / 2f)), Sim(at + new Vector3(0f, 0f, length / 2f)) });

            foreach (var w in shape.Surfaces)
                Surface(parts, w.rootLE, w.rootChord, w.tipLE, w.tipChord, w.thick, w.rootT, w.tipT, w.strips);

            return parts.ToArray();
        }
    }
}
