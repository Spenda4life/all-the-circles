using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Runtime.CompilerServices;
using AllTheCircles.Sim;
using AllTheCircles.Sim.Flight;
using NUnit.Framework;

namespace AllTheCircles.Tests
{
    /// <summary>
    /// The mid-air hulls of the two jets drawn from model files, held to those files (game/models/*.jet, format in
    /// tools/JetModels/build.py). Fails when a model changes and its hull is not rebuilt with it.
    /// </summary>
    public class JetModelHullTests
    {
        private static (Vector3[] v, Vector3[] n, int[] i) Read(JetLook look, [CallerFilePath] string here = "")
        {
            string file = Path.Combine(Path.GetDirectoryName(here), "..", "..", "game", "models", look == JetLook.F16Model ? "f16.jet" : "f18f.jet");
            using var r = new BinaryReader(File.OpenRead(file));
            Assert.That(r.ReadUInt32(), Is.EqualTo(0x3154454A));
            var v = new List<Vector3>(); var n = new List<Vector3>(); var idx = new List<int>();
            for (int parts = r.ReadInt32(); parts > 0; parts--)
            {
                r.ReadBytes(r.ReadInt32());
                Vector3 V() => new Vector3(r.ReadSingle(), r.ReadSingle(), r.ReadSingle());
                Vector3 pivot = V();
                V();
                int verts = r.ReadInt32(), tris = r.ReadInt32(), first = v.Count;
                for (int k = 0; k < verts; k++)
                {
                    v.Add(Drawn.S(pivot + new Vector3(r.ReadInt16(), r.ReadInt16(), r.ReadInt16()) / 2000f));
                    n.Add(Drawn.S(Vector3.Normalize(new Vector3(r.ReadSByte(), r.ReadSByte(), r.ReadSByte()))));
                    r.ReadByte();
                }
                for (int k = 0; k < tris * 3; k++) idx.Add(first + (verts < 65536 ? r.ReadUInt16() : r.ReadInt32()));
            }
            return (v.ToArray(), n.ToArray(), idx.ToArray());
        }

        private static float ToTriangle(Vector3 p, Vector3 a, Vector3 b, Vector3 c)
        {
            Vector3 ab = b - a, ac = c - a, n = Vector3.Cross(ab, ac);
            float nn = n.LengthSquared();
            if (nn > 1e-14f)
            {
                Vector3 ap = p - a;
                float u = Vector3.Dot(Vector3.Cross(ap, ac), n) / nn, w = Vector3.Dot(Vector3.Cross(ab, ap), n) / nn;
                if (u >= 0f && w >= 0f && u + w <= 1f) return MathF.Abs(Vector3.Dot(ap, n)) / MathF.Sqrt(nn);
            }
            float Edge(Vector3 s, Vector3 e)
            {
                Vector3 d = e - s;
                float t = d.LengthSquared() > 1e-12f ? Math.Clamp(Vector3.Dot(p - s, d) / d.LengthSquared(), 0f, 1f) : 0f;
                return (p - s - d * t).Length();
            }
            return MathF.Min(Edge(a, b), MathF.Min(Edge(b, c), Edge(c, a)));
        }

        private static bool Hits(Vector3 p, Vector3 way, Vector3 a, Vector3 b, Vector3 c)
        {
            Vector3 ab = b - a, ac = c - a, q = Vector3.Cross(way, ac);
            float det = Vector3.Dot(ab, q);
            if (MathF.Abs(det) < 1e-9f) return false;
            Vector3 ap = p - a, r = Vector3.Cross(ap, ab);
            float u = Vector3.Dot(ap, q) / det, w = Vector3.Dot(way, r) / det;
            return u >= 0f && w >= 0f && u + w <= 1f && Vector3.Dot(ac, r) / det > 0f;
        }

        [TestCase(JetLook.F16Model)]
        [TestCase(JetLook.SuperHornetModel)]
        public void TheHullHoldsTheDrawnJet(JetLook look)
        {
            var (v, _, _) = Read(look);
            var hull = JetHull.Drawn(look);
            // Every fourth vertex; aerials and other bits thinner than a hand may stick out a little.
            var outside = v.Where((_, k) => k % 4 == 0).Select(p => (p, d: hull.SurfaceDistance(p))).Where(x => x.d > 0.05f).OrderByDescending(x => x.d).ToList();
            TestContext.Progress.WriteLine($"REPORT {look}: {outside.Count} of {v.Length / 4} vertices more than 5 cm outside, worst {(outside.Count > 0 ? outside[0].d : 0f):0.00} m at {(outside.Count > 0 ? outside[0].p : default)}");
            Assert.That(outside.Count, Is.LessThan(v.Length / 4 / 100), string.Join("\n", outside.Take(20)));
            Assert.That(outside.Count == 0 ? 0f : outside[0].d, Is.LessThan(0.4f), string.Join("\n", outside.Take(20)));
        }

        [TestCase(JetLook.F16Model)]
        [TestCase(JetLook.SuperHornetModel)]
        public void TheHullReachesAtMostThirtyCentimetresPastTheDrawnJet(JetLook look)
        {
            var (v, n, i) = Read(look);
            var hull = JetHull.Drawn(look);
            const float d = 0.3f;
            // Not the insides of the intakes, the engine duct and the cockpit: the hull fills those, and nothing can fly in
            // there. A point is in one when the jet is above it, below it and on both sides.
            bool Enclosed(Vector3 p) => new[] { Vector3.UnitX, -Vector3.UnitX, Vector3.UnitY, -Vector3.UnitY }.All(way =>
            {
                for (int t = 0; t < i.Length; t += 3)
                    if (Hits(p, way, v[i[t]], v[i[t + 1]], v[i[t + 2]])) return true;
                return false;
            });
            float Clear(Vector3 p)
            {
                float best = float.MaxValue;
                for (int t = 0; t < i.Length; t += 3)
                    if ((v[i[t]] - p).LengthSquared() < 36f) best = MathF.Min(best, ToTriangle(p, v[i[t]], v[i[t + 1]], v[i[t + 2]]));
                return best;
            }
            var points = Enumerable.Range(0, v.Length).Where(k => k % 19 == 0).Select(k => v[k] + n[k] * d).AsParallel().Where(p => Clear(p) >= d - 0.005f && !Enclosed(p)).ToList();
            Assert.That(points.Count, Is.GreaterThan(150));
            var inside = points.Select(p => (p, d: -hull.SurfaceDistance(p))).Where(x => x.d > 0.005f).OrderByDescending(x => x.d).ToList();
            TestContext.Progress.WriteLine($"REPORT {look}: {inside.Count} of {points.Count} points 0.3 m clear are inside the hull, worst {(inside.Count > 0 ? inside[0].d : 0f):0.00} m at {(inside.Count > 0 ? inside[0].p : default)}");
            Assert.That(inside.Count, Is.LessThan(points.Count / 50), string.Join("\n", inside.Take(20)));
            Assert.That(inside.Count == 0 ? 0f : inside[0].d, Is.LessThan(0.3f), string.Join("\n", inside.Take(20)));
        }

        [Test]
        public void TheTwoJetsAreTheirRealSizes()
        {
            Vector3 Size(JetLook look) { var v = Read(look).v; return v.Aggregate(Vector3.Max) - v.Aggregate(Vector3.Min); }
            Vector3 f16 = Size(JetLook.F16Model), f18 = Size(JetLook.SuperHornetModel);
            Assert.That(f16.Z, Is.EqualTo(15.06f).Within(0.05f));
            Assert.That(f16.X, Is.EqualTo(10f).Within(0.15f));
            Assert.That(f18.Z, Is.EqualTo(18.3f).Within(0.05f));
            Assert.That(f18.X, Is.EqualTo(13f).Within(0.15f));
        }
    }
}
