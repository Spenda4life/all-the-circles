using System;
using System.Collections.Generic;
using System.Numerics;

namespace AllTheCircles.Sim.Flight
{
    /// <summary>
    /// A flooded gorge cut through the mountains down to sea level (owner, 2026-12-30: cliffs, and a cavern you'd have to be
    /// bold to fly through), one near the middle of each start spot. Part of the way it runs under the mountain, as a cavern:
    /// there the ground above is left alone, and <see cref="Inside"/> says where the hollow is.
    /// </summary>
    public sealed class Gorge
    {
        public const float Water = 18f;        // m deep
        public const float HalfWidth = 85f;    // m from the middle to the foot of the cliffs, give or take a fifth
        public const float CliffHeight = 480f; // m...
        public const float CliffSlope = 4.5f;  // ...at this slope (77 degrees)
        public const float UpperSlope = 1.8f;  // above the cliffs, where the mountain is higher still
        public const float Ragged = 22f;       // m: how far the cliffs wander in and out
        public const float CavernLength = 1000f, CavernHalfWidth = 58f, CavernHeight = 100f; // m, give or take a tenth

        private const float Step = 25f; // m between the path's points

        /// <summary>Its middle line, evenly spaced, in metres on the map (east, north).</summary>
        public readonly Vector2[] Path;
        /// <summary>How far along the path the cavern starts and ends (m).</summary>
        public readonly float CavernFrom, CavernTo;
        public float Length => (Path.Length - 1) * Step;
        private readonly Vector2 _middle; // of the cavern...
        private readonly float _reach;    // ...and how far from it any of it lies

        private Gorge(float cavernFrom, params float[] km)
        {
            Path = Smooth(km);
            CavernFrom = cavernFrom;
            CavernTo = cavernFrom + CavernLength;
            _middle = At((CavernFrom + CavernTo) / 2f);
            _reach = CavernLength / 2f + 2f * CavernHalfWidth;
        }

        /// <summary>The point this far along (m).</summary>
        public Vector2 At(float along)
        {
            float f = Math.Clamp(along / Step, 0f, Path.Length - 1.001f);
            return Vector2.Lerp(Path[(int)f], Path[(int)f + 1], f - (int)f);
        }

        public Vector2 Heading(float along) => Vector2.Normalize(At(along + Step) - At(along - Step));

        /// <summary>Half its width at the water; it narrows to a creek at both ends.</summary>
        public float WidthAt(float along) =>
            HalfWidth * (1f + 0.13f * MathF.Sin(along / 310f) + 0.08f * MathF.Sin(along / 97f)) * Math.Clamp(Math.Min(along, Length - along) / 900f, 0.2f, 1f);
        public static float CavernWidthAt(float along) => CavernHalfWidth * (1f + 0.07f * MathF.Sin(along / 71f) + 0.04f * MathF.Sin(along / 23f));
        public static float CavernHeightAt(float along) => CavernHeight * (1f + 0.07f * MathF.Sin(along / 83f) + 0.04f * MathF.Sin(along / 19f));

        /// <summary>Whether a point (metres on the map) is in the cavern's hollow: half an ellipse over the water.</summary>
        public bool Inside(float east, float up, float north)
        {
            var p = new Vector2(east, north);
            if (up < 0f || up > CavernHeight * 1.2f || Vector2.DistanceSquared(p, _middle) > _reach * _reach) return false;
            float best = float.MaxValue, along = 0f;
            for (int i = (int)(CavernFrom / Step); i * Step < CavernTo; i++)
            {
                Vector2 way = Path[i + 1] - Path[i];
                float t = Math.Clamp(Vector2.Dot(p - Path[i], way) / way.LengthSquared(), 0f, 1f);
                float off = Vector2.DistanceSquared(p, Path[i] + way * t);
                if (off < best) { best = off; along = (i + t) * Step; }
            }
            float w = CavernWidthAt(along), h = CavernHeightAt(along);
            return best / (w * w) + up * up / (h * h) < 1f;
        }

        /// <summary>Cuts it into a height grid of the map. <paramref name="ragged"/>: noise, -1 to 1, at a cell.</summary>
        public void Carve(float[] heights, Func<int, int, float> ragged)
        {
            const int size = Terrain.Size;
            for (int k = 0; k < Path.Length - 1; k += 2)
            {
                float along = k * Step;
                if (along > CavernFrom && along < CavernTo) continue;
                Vector2 p = Path[k];
                float width = WidthAt(along);
                // As far as the slopes could reach up to the highest ground there is.
                const float reach = HalfWidth + CliffHeight / CliffSlope + 2600f / UpperSlope;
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
        private static float Wall(float off)
        {
            const float cliff = CliffHeight / CliffSlope;
            return off <= 0f ? -Water : off <= cliff ? off * CliffSlope - Water : CliffHeight - Water + (off - cliff) * UpperSlope;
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

        /// <summary>The map's gorges, one for each of <see cref="StartSpots.All"/>, in its order: where the cavern starts (m along), then the way it goes (km).</summary>
        public static readonly IReadOnlyList<Gorge> All = new[]
        {
            new Gorge(12600f,
                27.34f, -11.58f,  26.78f, -11.78f,  26.26f, -12.06f,  25.8f, -12.43f,  25.3f, -12.75f,  24.73f, -12.91f,  24.15f, -13.02f,  23.62f, -13.27f,
                23.2f, -13.69f,  22.76f, -14.09f,  22.2f, -14.29f,  21.61f, -14.33f,  21.05f, -14.5f,  20.66f, -14.94f,  20.43f, -15.49f,  20.09f, -15.96f,
                19.58f, -16.27f,  19.11f, -16.62f,  18.83f, -17.14f,  18.72f, -17.72f,  18.49f, -18.26f,  18.01f, -18.61f,  17.43f, -18.73f,  16.86f, -18.86f,
                16.36f, -19.18f,  15.85f, -19.47f,  15.26f, -19.53f,  14.72f, -19.29f,  14.22f, -18.98f,  13.64f, -18.91f,  13.07f, -19.06f,  12.48f, -19.06f,
                11.99f, -18.75f,  11.67f, -18.25f,  11.35f, -17.76f,  10.86f, -17.43f,  10.32f, -17.18f,  9.86f, -16.8f,  9.54f, -16.3f,  9.15f, -15.86f,
                8.62f, -15.6f,  8.05f, -15.44f,  7.53f, -15.16f,  7.13f, -14.73f),
            new Gorge(6100f,
                38.76f, -6.61f,  39.28f, -6.91f,  39.77f, -7.26f,  40.32f, -7.49f,  40.91f, -7.62f,  41.45f, -7.87f,  41.83f, -8.34f,  42.2f, -8.81f,
                42.72f, -9.1f,  43.32f, -9.17f,  43.92f, -9.19f,  44.49f, -9.37f,  45.03f, -9.64f,  45.62f, -9.74f,  46.2f, -9.63f,  46.79f, -9.7f,
                47.18f, -10.14f,  47.23f, -10.73f,  47.14f, -11.32f,  47.32f, -11.89f,  47.58f, -12.44f,  47.63f, -13.03f,  47.41f, -13.58f,  47.16f, -14.13f,
                47.16f, -14.73f,  47.32f, -15.31f,  47.28f, -15.91f,  46.93f, -16.39f,  46.51f, -16.82f,  46.32f, -17.38f,  46.38f, -17.98f,  46.36f, -18.58f,
                46.09f, -19.12f,  45.71f, -19.58f,  45.38f, -20.08f,  45.17f, -20.65f,  44.96f, -21.21f),
            new Gorge(12000f,
                -14.61f, 10.43f,  -14.12f, 10.1f,  -13.55f, 9.93f,  -13.01f, 9.69f,  -12.55f, 9.31f,  -12.09f, 8.94f,  -11.51f, 8.82f,  -10.97f, 9.06f,
                -10.49f, 9.4f,  -9.92f, 9.55f,  -9.32f, 9.59f,  -8.77f, 9.79f,  -8.37f, 10.23f,  -8.08f, 10.75f,  -7.65f, 11.15f,  -7.09f, 11.36f,
                -6.53f, 11.56f,  -6.08f, 11.94f,  -5.59f, 12.28f,  -5.01f, 12.3f,  -4.54f, 11.94f,  -4.18f, 11.46f,  -3.74f, 11.07f,  -3.19f, 10.85f,
                -2.64f, 10.62f,  -2.23f, 10.19f,  -1.96f, 9.66f,  -1.56f, 9.23f,  -0.99f, 9.1f,  -0.43f, 9.27f,  0.14f, 9.44f,  0.73f, 9.37f,
                1.32f, 9.25f,  1.88f, 9.06f,  2.37f, 8.73f),
            new Gorge(3700f,
                -7.75f, -23.39f,  -8.33f, -23.28f,  -8.82f, -22.94f,  -9.34f, -22.64f,  -9.93f, -22.6f,  -10.53f, -22.69f,  -11.12f, -22.67f,  -11.64f, -22.38f,
                -12.08f, -21.97f,  -12.63f, -21.74f,  -13.23f, -21.72f,  -13.82f, -21.62f,  -14.27f, -21.24f,  -14.56f, -20.71f,  -14.91f, -20.23f,  -15.45f, -19.98f,
                -16.03f, -19.82f,  -16.54f, -19.52f,  -16.87f, -19.02f,  -17.17f, -18.5f,  -17.65f, -18.14f,  -18.2f, -17.9f,  -18.62f, -17.49f,  -18.78f, -16.92f,
                -18.85f, -16.32f,  -19.12f, -15.79f,  -19.59f, -15.42f,  -20.07f, -15.07f,  -20.39f, -14.57f,  -20.49f, -13.98f),
            new Gorge(12300f,
                16.64f, 24.66f,  16.03f, 24.68f,  15.43f, 24.75f,  14.85f, 24.92f,  14.26f, 24.97f,  13.67f, 24.82f,  13.08f, 24.76f,  12.52f, 24.98f,
                12f, 25.29f,  11.42f, 25.45f,  10.85f, 25.29f,  10.31f, 25.02f,  9.72f, 24.91f,  9.15f, 25.09f,  8.59f, 25.32f,  8f, 25.29f,
                7.45f, 25.04f,  6.88f, 24.87f,  6.29f, 24.98f,  5.73f, 25.21f,  5.14f, 25.28f,  4.56f, 25.13f,  3.98f, 24.93f,  3.39f, 24.8f,
                2.82f, 24.61f),
            new Gorge(14600f,
                -27.78f, 13.39f,  -28.38f, 13.39f,  -28.98f, 13.38f,  -29.56f, 13.25f,  -30.15f, 13.14f,  -30.74f, 13.24f,  -31.3f, 13.45f,  -31.89f, 13.59f,
                -32.48f, 13.53f,  -33.06f, 13.38f,  -33.65f, 13.45f,  -34.2f, 13.7f,  -34.77f, 13.85f,  -35.35f, 13.7f,  -35.89f, 13.44f,  -36.48f, 13.36f,
                -37.01f, 13.63f,  -37.43f, 14.06f,  -37.96f, 14.32f,  -38.56f, 14.35f,  -39.16f, 14.41f,  -39.65f, 14.74f,  -40.07f, 15.18f,  -40.61f, 15.41f,
                -41.2f, 15.3f,  -41.74f, 15.04f,  -42.3f, 14.82f,  -42.88f, 14.69f,  -43.38f, 14.36f,  -43.6f, 13.81f,  -43.67f, 13.22f,  -43.88f, 12.66f,
                -44.22f, 12.16f),
            new Gorge(4250f,
                43.05f, -38.56f,  42.47f, -38.5f,  41.88f, -38.56f,  41.3f, -38.46f,  40.75f, -38.25f,  40.18f, -38.11f,  39.59f, -38.19f,  39.03f, -38.35f,
                38.44f, -38.37f,  37.85f, -38.35f,  37.27f, -38.43f,  36.69f, -38.37f,  36.23f, -38.01f,  36.05f, -37.46f,  35.95f, -36.87f,  35.67f, -36.37f,
                35.17f, -36.05f,  34.64f, -35.8f,  34.2f, -35.4f,  33.89f, -34.9f,  33.49f, -34.47f),
        };
    }
}
