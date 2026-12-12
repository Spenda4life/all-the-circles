using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Numerics;

namespace AllTheCircles.Sim.Flight
{
    /// <summary>
    /// The jet's shape for mid-airs: the jet players see (game/flight/JetModel.cs), as convex parts plus one skin.
    /// Each part is the convex hull of a few points (the "core"), set <see cref="Inset"/> inside the drawn surface, so the
    /// core grown by the skin is the drawn jet to within a few centimetres on its faces (a skin past its edges and tips): fuselage slices, canopy, nozzle, and chordwise
    /// strips of each wing, stabilator and the fin. sim/ cannot reference game/, so the numbers are copied from JetModel
    /// (its <c>_Ready</c>: the fuselage, intake and spine lofts, the canopy sphere, the wings' rootLE/tipLE and chords,
    /// the stabilators, the fin, the nozzle cylinder) and from <c>MeshBuilder.Surface</c>'s airfoil (<c>Half</c>).
    /// JetModel builds nose toward −Z (Godot); here everything is built in its numbers and then turned to sim's +Z
    /// forward. The gun's hit shape is not this: it stays <see cref="Airframe"/>'s span, height and length.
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
        /// <summary>The size JetModel draws (and the default airframe's span, height and length).</summary>
        public const float DrawnSpan = 11.5f, DrawnHeight = 3f, DrawnLength = 15f;

        /// <summary>Body-frame core points of each part (sim axes: +X right, +Y up, +Z forward).</summary>
        public readonly Vector3[][] Parts;
        /// <summary>Each part's bounding sphere (of its core).</summary>
        public readonly Vector3[] Centres;
        public readonly float[] Radii;
        /// <summary>m: this hull's skin.</summary>
        public readonly float SkinRadius;
        /// <summary>m from the jet's centre to the furthest point of the hull, skin included.</summary>
        public readonly float Bound;

        /// <summary>The drawn jet at its drawn size.</summary>
        public static readonly JetHull Drawn = new JetHull(BuildParts(), Skin);

        private static readonly ConcurrentDictionary<(Vector3, float), JetHull> Cache = new ConcurrentDictionary<(Vector3, float), JetHull>();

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
        /// The hull for an airframe, scaled per axis by its span, height and length against the drawn jet's (so the
        /// harness's variants stay consistent), and as a whole by <paramref name="scale"/> (<see cref="SimConfig.CollisionScale"/>).
        /// </summary>
        public static JetHull For(Airframe frame, float scale)
        {
            var axes = new Vector3(frame.Span / DrawnSpan, frame.Height / DrawnHeight, frame.Length / DrawnLength);
            if (axes == Vector3.One && scale == 1f) return Drawn;
            return Cache.GetOrAdd((axes, scale), k =>
            {
                var parts = new Vector3[Drawn.Parts.Length][];
                for (int i = 0; i < parts.Length; i++)
                {
                    parts[i] = new Vector3[Drawn.Parts[i].Length];
                    for (int j = 0; j < parts[i].Length; j++) parts[i][j] = Drawn.Parts[i][j] * k.Item1 * k.Item2;
                }
                return new JetHull(parts, Skin * k.Item2);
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

        private static Vector3 Sim(float x, float y, float z) => new Vector3(x, y, -z); // Godot (nose −Z) to sim (nose +Z)

        private static float Smooth(float a, float b, float t)
        {
            float x = Math.Clamp((t - a) / (b - a), 0f, 1f);
            return x * x * (3f - 2f * x);
        }

        // JetModel: body.Loft(64, 28, t => ...), z = −7.6 + 15t.
        private static (float, float, float) Body(float t)
        {
            float nose = Math.Clamp(t / 0.3f, 0f, 1f);
            float noseShape = MathF.Pow(MathF.Sin(nose * MathF.PI / 2f), 0.75f);
            float rx = 0.86f * noseShape + Smooth(0.27f, 0.42f, t) * 0.32f - Smooth(0.8f, 1f, t) * 0.56f;
            float ry = 0.7f * noseShape + Smooth(0.25f, 0.4f, t) * 0.08f - Smooth(0.82f, 1f, t) * 0.2f;
            float cy = -0.18f * (1f - nose) + 0.04f;
            return (rx, ry, cy);
        }

        // JetModel: intake.Loft(24, 16, t => ...), z = −2.6 + 7.2t, at x = ±1.02.
        private static (float, float, float) Intake(float t)
        {
            float open = Smooth(0f, 0.12f, t), close = 1f - Smooth(0.7f, 1f, t);
            return (0.42f * open * close + 0.02f, 0.5f * MathF.Max(open, 0.6f) * close + 0.02f, -0.3f);
        }

        // JetModel: spine.Loft(24, 16, t => ...), z = −2.2 + 9t.
        private static (float, float, float) Spine(float t)
        {
            float s = MathF.Max(0f, MathF.Sin(Math.Clamp(t, 0f, 1f) * MathF.PI)); // sin π is a hair under 0 in floats
            return (0.42f * MathF.Pow(s, 0.5f) + 0.01f, 0.32f * MathF.Pow(s, 0.6f) + 0.01f, 0.62f);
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
                into.Add(Sim(cx + x, s.cy + y, z));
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
                    float along = c * chord + Inset * dh / nl, across = h - Inset / nl;
                    along = Math.Clamp(along, 0f, chord);
                    across = MathF.Max(across, 0f);
                    pts.Add(le + back * along + thick * across);
                    pts.Add(le + back * along - thick * across);
                }
                var o = new Vector3[pts.Count];
                for (int i = 0; i < o.Length; i++) o[i] = Sim(pts[i].X, pts[i].Y, pts[i].Z);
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

        private static Vector3[][] BuildParts()
        {
            var parts = new List<Vector3[]>();

            // Fuselage: slices between stations, each the body, spine and intake rings present over the whole slice.
            // Closer stations in the nose, where the section changes fastest, and at every loft's start and end.
            var zs = new SortedSet<float> { -7.6f, -2.6f, 4.6f, -2.2f, 6.8f, 7.4f };
            for (float z = -7.6f; z < -4f; z += 0.3f) zs.Add(MathF.Round(z, 2));
            for (float z = -4f; z < 7.4f; z += 0.6f) zs.Add(MathF.Round(z, 2));
            zs.Add(-7.5f); zs.Add(-7.45f);
            var st = new List<float>(zs);
            for (int i = 0; i + 1 < st.Count; i++)
            {
                float z0 = st[i], z1 = st[i + 1];
                var pts = new List<Vector3>();
                foreach (float z in new[] { z0, z1 })
                {
                    Ring(pts, 0f, z, Body((z + 7.6f) / 15f));
                    if (z0 >= -2.6f && z1 <= 4.6f)
                        foreach (int side in new[] { -1, 1 }) Ring(pts, 1.02f * side, z, Intake((z + 2.6f) / 7.2f));
                    if (z0 >= -2.2f && z1 <= 6.8f) Ring(pts, 0f, z, Spine((z + 2.2f) / 9f));
                }
                parts.Add(pts.ToArray());
            }

            // Canopy: JetModel's sphere at (0, 0.6, −3.1) scaled (0.48, 0.5, 1.75), its surface moved in along the normal.
            {
                var c = new Vector3(0f, 0.6f, -3.1f);
                var r = new Vector3(0.48f, 0.5f, 1.75f);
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
                    q += c;
                    pts.Add(Sim(q.X, q.Y, q.Z));
                }
                parts.Add(pts.ToArray());
            }

            // Nozzle: JetModel's cylinder, radius 0.6 at z 7.2 to 0.5 at z 8.3, centred 0.04 up.
            {
                var pts = new List<Vector3>();
                foreach (var (z, rad) in new[] { (7.2f, 0.6f), (8.3f, 0.5f) })
                    for (int j = 0; j < 16; j++)
                    {
                        float a = j * MathF.Tau / 16f, ri = rad - Inset;
                        pts.Add(Sim(ri * MathF.Cos(a), 0.04f + ri * MathF.Sin(a), z));
                    }
                // The nozzle's end face sits on the hull's back edge: its centre point, not moved in.
                pts.Add(Sim(0f, 0.04f, 8.3f));
                parts.Add(pts.ToArray());
            }

            var up = new Vector3(0f, 1f, 0f);
            foreach (int side in new[] { -1, 1 })
            {
                // Wings: rootLE (0.9, −0.12, −1.3) chord 5.1, tipLE (5.75, −0.12, 2.5) chord 1.35, thickness 0.2 to 0.07.
                Surface(parts, new Vector3(0.9f * side, -0.12f, -1.3f), 5.1f, new Vector3(5.75f * side, -0.12f, 2.5f), 1.35f, up, 0.2f, 0.07f, 4);
                // Stabilators: (0.7, −0.05, 4.9) chord 2.6 to (3.05, −0.05, 6.45) chord 1.0, thickness 0.12 to 0.05.
                Surface(parts, new Vector3(0.7f * side, -0.05f, 4.9f), 2.6f, new Vector3(3.05f * side, -0.05f, 6.45f), 1.0f, up, 0.12f, 0.05f, 2);
            }
            // Fin and rudder: finRoot (0, 0.55, 2.4) chord 4.4 to finTip (0, 3.55, 5.3) chord 1.45, thickness across, 0.2 to 0.07.
            Surface(parts, new Vector3(0f, 0.55f, 2.4f), 4.4f, new Vector3(0f, 3.55f, 5.3f), 1.45f, new Vector3(1f, 0f, 0f), 0.2f, 0.07f, 3);

            return parts.ToArray();
        }
    }
}
