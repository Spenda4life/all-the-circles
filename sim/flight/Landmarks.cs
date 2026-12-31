using System;
using System.Collections.Generic;
using System.Numerics;

namespace AllTheCircles.Sim.Flight
{
    /// <summary>
    /// A place cut out of the mountains down to the sea, with cliffs round it. There are two, each the only one of its kind on
    /// the map (owner, 2026-12-31: recognizable landmarks, not repeated): a winding gorge, and a bay under a waterfall.
    /// </summary>
    public sealed class Landmark
    {
        public const float Water = 18f;      // m deep
        public const float CliffSlope = 5.5f; // m up per m along (80 degrees)
        private const float UpperSlope = 1.8f; // above the shelf, where the mountain is higher still
        private const float Ragged = 22f;    // m: how far the cliffs wander in and out
        private const float Step = 25f;      // m between the path's points

        public readonly string Name;
        /// <summary>Its middle line, evenly spaced, in metres on the map (east, north).</summary>
        public readonly Vector2[] Path;
        public readonly float HalfWidth, CliffHeight; // m: at the water, give or take a fifth; and above it
        private readonly float _shelf; // m: how wide the ledge on top of the cliffs is
        private readonly float _taper; // m: over how much of each end it narrows to a creek
        public float Length => (Path.Length - 1) * Step;

        private Landmark(string name, float halfWidth, float cliffHeight, float shelf, float taper, params float[] km)
        {
            Name = name;
            HalfWidth = halfWidth;
            CliffHeight = cliffHeight;
            _shelf = shelf;
            _taper = taper;
            Path = Smooth(km);
        }

        /// <summary>The point this far along (m).</summary>
        public Vector2 At(float along)
        {
            float f = Math.Clamp(along / Step, 0f, Path.Length - 1.001f);
            return Vector2.Lerp(Path[(int)f], Path[(int)f + 1], f - (int)f);
        }

        public Vector2 Heading(float along) => Vector2.Normalize(At(along + Step) - At(along - Step));

        private float WidthAt(float along)
        {
            float width = HalfWidth * (1f + 0.13f * MathF.Sin(along / 310f) + 0.08f * MathF.Sin(along / 97f));
            return _taper > 0f ? width * Math.Clamp(Math.Min(along, Length - along) / _taper, 0.2f, 1f) : width;
        }

        /// <summary>Cuts it into a height grid of the map. <paramref name="ragged"/>: noise, -1 to 1, at a cell.</summary>
        public void Carve(float[] heights, Func<int, int, float> ragged)
        {
            const int size = Terrain.Size;
            // As far as the slopes could reach up to the highest ground there is.
            float reach = HalfWidth * 1.25f + CliffHeight / CliffSlope + _shelf + (3100f - CliffHeight) / UpperSlope;
            for (int k = 0; k < Path.Length; k += 2)
            {
                Vector2 p = Path[k];
                float width = WidthAt(k * Step);
                int i0 = (int)MathF.Floor((p.X - reach) / Terrain.Cell), i1 = (int)MathF.Ceiling((p.X + reach) / Terrain.Cell);
                int j0 = (int)MathF.Floor((p.Y - reach) / Terrain.Cell), j1 = (int)MathF.Ceiling((p.Y + reach) / Terrain.Cell);
                for (int j = j0; j <= j1; j++)
                    for (int i = i0; i <= i1; i++)
                    {
                        ref float h = ref heights[(j & (size - 1)) * size + (i & (size - 1))];
                        float east = i * Terrain.Cell - p.X, north = j * Terrain.Cell - p.Y;
                        float off = MathF.Sqrt(east * east + north * north) - width;
                        if (Wall(off - Ragged) >= h) continue;
                        h = Math.Min(h, Wall(off + Ragged * ragged(i, j)));
                    }
            }
        }

        /// <summary>The height of its side this far out from the foot of the cliff (m).</summary>
        private float Wall(float off)
        {
            float cliff = (CliffHeight + Water) / CliffSlope;
            if (off <= 0f) return -Water;
            if (off <= cliff) return off * CliffSlope - Water;
            return CliffHeight + Math.Min(off - cliff, _shelf) * 0.12f + Math.Max(off - cliff - _shelf, 0f) * UpperSlope;
        }

        /// <summary>A curve through points given in km (east, north), as points <see cref="Step"/> apart.</summary>
        private static Vector2[] Smooth(float[] km)
        {
            int n = km.Length / 2;
            Vector2 P(int i) => i < 0 ? 2f * P(0) - P(1) : i >= n ? 2f * P(n - 1) - P(n - 2) : new Vector2(km[2 * i], km[2 * i + 1]) * 1000f;
            var path = new List<Vector2> { P(0) };
            Vector2 last = P(0);
            float left = Step;
            for (int i = 0; i < n - 1; i++)
                for (int k = 1; k <= 60; k++)
                {
                    Vector2 q = Between(P(i - 1), P(i), P(i + 1), P(i + 2), k / 60f);
                    float d = Vector2.Distance(last, q);
                    while (d >= left)
                    {
                        last = Vector2.Lerp(last, q, left / d);
                        path.Add(last);
                        d -= left;
                        left = Step;
                    }
                    left -= d;
                    last = q;
                }
            return path.ToArray();
        }

        /// <summary>The Catmull-Rom curve from b to c.</summary>
        private static Vector2 Between(Vector2 a, Vector2 b, Vector2 c, Vector2 d, float t) =>
            0.5f * (2f * b + (c - a) * t + (2f * a - 5f * b + 4f * c - d) * (t * t) + (3f * b - a - 3f * c + d) * (t * t * t));

        /// <summary>At the South range start: a river cut right through the mountains, from the plain on one side to the plain on the other.</summary>
        public static readonly Landmark Gorge = new Landmark("The gorge", 85f, 460f, 0f, 900f,
            27.34f, -11.58f,  26.78f, -11.78f,  26.26f, -12.06f,  25.8f, -12.43f,  25.3f, -12.75f,  24.73f, -12.91f,  24.15f, -13.02f,  23.62f, -13.27f,
            23.2f, -13.69f,  22.76f, -14.09f,  22.2f, -14.29f,  21.61f, -14.33f,  21.05f, -14.5f,  20.66f, -14.94f,  20.43f, -15.49f,  20.09f, -15.96f,
            19.58f, -16.27f,  19.11f, -16.62f,  18.83f, -17.14f,  18.72f, -17.72f,  18.49f, -18.26f,  18.01f, -18.61f,  17.43f, -18.73f,  16.86f, -18.86f,
            16.36f, -19.18f,  15.85f, -19.47f,  15.26f, -19.53f,  14.72f, -19.29f,  14.22f, -18.98f,  13.64f, -18.91f,  13.07f, -19.06f,  12.48f, -19.06f,
            11.99f, -18.75f,  11.67f, -18.25f,  11.35f, -17.76f,  10.86f, -17.43f,  10.32f, -17.18f,  9.86f, -16.8f,  9.54f, -16.3f,  9.15f, -15.86f,
            8.62f, -15.6f,  8.05f, -15.44f,  7.53f, -15.16f,  7.13f, -14.73f);

        /// <summary>At the South coast start: a round bay in the headland, open to the south. The waterfall comes down at its head, where the path ends.</summary>
        public static readonly Landmark Falls = new Landmark("The falls", 600f, 680f, 260f, 0f,
            40.3f, -42.4f,  40.25f, -41.9f,  40.2f, -41.3f);

        public static readonly IReadOnlyList<Landmark> All = new[] { Gorge, Falls };
    }
}
