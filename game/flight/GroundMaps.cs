using System;
using System.Threading.Tasks;
using AllTheCircles.Sim.Flight;
using Godot;

namespace AllTheCircles.Game
{
    /// <summary>
    /// What the ground's shader needs to know of a map besides its heights, worked out once per map on worker threads: which
    /// way each cell faces, where the sun doesn't reach, how much sky it sees, where water would run, and the river's course.
    /// Only for the look: nothing here is used by the sim.
    /// </summary>
    public sealed class GroundMaps
    {
        private const int N = Terrain.Size;

        /// <summary>The slope east and north (rise over run), 2 half floats a cell.</summary>
        public Image Slopes { get; private set; }
        /// <summary>A byte each: sun (0 in a mountain's shadow), open sky, water running over it, and hollow (0) to ridge (255).</summary>
        public Image Land { get; private set; }
        /// <summary>The river over the part of the map it runs through: off its middle in half widths, metres along it, its level, and how white it runs (0 to 1).</summary>
        public Image River { get; private set; }
        /// <summary>Where that part starts and its size, in cells.</summary>
        public Rect2I RiverAt { get; private set; }

        private readonly float[] _h;

        public GroundMaps(Terrain terrain, Vector3 sun)
        {
            _h = terrain.Heights;
            var land = new byte[N * N * 4];
            Parallel.Invoke(() => Slopes = MakeSlopes(), () => Sun(land, sun), () => Sky(land), () => Water(land), () => Ridges(land), () => MakeRiver(terrain));
            Land = Image.CreateFromData(N, N, false, Image.Format.Rgba8, land);
            Land.GenerateMipmaps();
        }

        private static int W(int i) => i & (N - 1);

        private float At(float i, float j)
        {
            int i0 = (int)MathF.Floor(i), j0 = (int)MathF.Floor(j);
            float u = i - i0, v = j - j0;
            float a = _h[W(j0) * N + W(i0)], b = _h[W(j0) * N + W(i0 + 1)], c = _h[W(j0 + 1) * N + W(i0)], d = _h[W(j0 + 1) * N + W(i0 + 1)];
            return a + (b - a) * u + (c - a + (a - b - c + d) * u) * v;
        }

        private Image MakeSlopes()
        {
            var s = new Half[N * N * 2];
            Parallel.For(0, N, j =>
            {
                for (int i = 0; i < N; i++)
                {
                    s[(j * N + i) * 2] = (Half)((_h[j * N + W(i + 1)] - _h[j * N + W(i - 1)]) / (2f * Terrain.Cell));
                    s[(j * N + i) * 2 + 1] = (Half)((_h[W(j + 1) * N + i] - _h[W(j - 1) * N + i]) / (2f * Terrain.Cell));
                }
            });
            var img = Image.CreateFromData(N, N, false, Image.Format.Rgh, System.Runtime.InteropServices.MemoryMarshal.AsBytes(s.AsSpan()).ToArray());
            img.GenerateMipmaps();
            return img;
        }

        /// <summary>Walks from each cell towards the sun; the edge of a shadow is softer the farther off the ridge that throws it.</summary>
        private void Sun(byte[] land, Vector3 sun)
        {
            float flat = MathF.Sqrt(sun.X * sun.X + sun.Z * sun.Z), rise = sun.Y / flat, e = sun.X / flat, n = -sun.Z / flat; // sim north is -Z
            float top = 0f;
            foreach (float h in _h) top = Math.Max(top, h);
            Parallel.For(0, N, j =>
            {
                for (int i = 0; i < N; i++)
                {
                    float h = _h[j * N + i], lit = 1f;
                    for (float s = 1f; lit > 0f; s = s * 1.06f + 0.35f)
                    {
                        float ray = h + s * Terrain.Cell * rise;
                        if (ray > top) break;
                        lit = Math.Min(lit, 0.5f + (ray - At(i + e * s, j + n * s)) / (14f + s * Terrain.Cell * 0.035f));
                    }
                    land[(j * N + i) * 4] = (byte)(255f * Math.Clamp(lit, 0f, 1f));
                }
            });
        }

        /// <summary>The share of the sky a cell sees, from the horizon in eight directions out to 4 km. Every other cell, the rest between them.</summary>
        private void Sky(byte[] land)
        {
            const int M = N / 2;
            var open = new float[M * M];
            Parallel.For(0, M, j =>
            {
                for (int i = 0; i < M; i++)
                {
                    float h = _h[j * 2 * N + i * 2], sum = 0f;
                    for (int d = 0; d < 8; d++)
                    {
                        var (sin, cos) = MathF.SinCos(d * MathF.PI / 4f);
                        float up = 0f;
                        for (float s = 1.5f; s < 80f; s *= 1.8f) up = Math.Max(up, (At(i * 2 + cos * s, j * 2 + sin * s) - h) / (s * Terrain.Cell));
                        sum += 1f - up / MathF.Sqrt(1f + up * up);
                    }
                    open[j * M + i] = sum / 8f;
                }
            });
            Parallel.For(0, N, j =>
            {
                for (int i = 0; i < N; i++)
                {
                    int i0 = i / 2, j0 = j / 2, i1 = (i0 + (i & 1)) % M, j1 = (j0 + (j & 1)) % M;
                    land[(j * N + i) * 4 + 1] = (byte)(255f * (open[j0 * M + i0] + open[j0 * M + i1] + open[j1 * M + i0] + open[j1 * M + i1]) / 4f);
                }
            });
        }

        /// <summary>Rain falls on every cell and runs down to its lowest neighbour: how much passes through each, on a log scale.</summary>
        private void Water(byte[] land)
        {
            var from = new int[N * N];
            var key = new float[N * N];
            var rain = new float[N * N];
            for (int k = 0; k < from.Length; k++) { from[k] = k; key[k] = -_h[k]; rain[k] = 1f; }
            Array.Sort(key, from); // highest first
            foreach (int k in from)
            {
                int i = k & (N - 1), j = k / N, to = -1;
                float drop = 0f;
                for (int dj = -1; dj <= 1; dj++)
                for (int di = -1; di <= 1; di++)
                {
                    if (di == 0 && dj == 0) continue;
                    int o = W(j + dj) * N + W(i + di);
                    float d = (_h[k] - _h[o]) * (di != 0 && dj != 0 ? 0.7071f : 1f);
                    if (d > drop) { drop = d; to = o; }
                }
                if (to >= 0) rain[to] += rain[k];
            }
            Parallel.For(0, N, j =>
            {
                for (int i = 0; i < N; i++)
                {
                    // Spread over the neighbours a little: a stream's damp banks, not a line of squares.
                    float sum = 0f;
                    for (int dj = -1; dj <= 1; dj++)
                    for (int di = -1; di <= 1; di++) sum += MathF.Log2(rain[W(j + dj) * N + W(i + di)]) * (di == 0 ? 2f : 1f) * (dj == 0 ? 2f : 1f);
                    land[(j * N + i) * 4 + 2] = (byte)Math.Clamp(255f * (sum / 16f - 0.8f) / 7f, 0f, 255f);
                }
            });
        }

        private void Ridges(byte[] land) => Parallel.For(0, N, j =>
        {
            for (int i = 0; i < N; i++)
            {
                float around = (At(i - 3, j) + At(i + 3, j) + At(i, j - 3) + At(i, j + 3) + At(i - 2, j - 2) + At(i + 2, j - 2) + At(i - 2, j + 2) + At(i + 2, j + 2)) / 8f;
                land[(j * N + i) * 4 + 3] = (byte)Math.Clamp(127.5f + (_h[j * N + i] - around) * 2.6f, 0f, 255f);
            }
        });

        private void MakeRiver(Terrain terrain)
        {
            var course = terrain.River;
            if (course == null || course.Length < 2) return;
            const float Banks = 260f; // m past its edges the course is known to
            int Cell(float m, int origin) => (int)MathF.Floor(m / Terrain.Cell) + origin;
            int i0 = int.MaxValue, j0 = int.MaxValue, i1 = int.MinValue, j1 = int.MinValue;
            foreach (var p in course)
            {
                int i = Cell(p.X, terrain.OriginI), j = Cell(p.Y, terrain.OriginJ);
                i0 = Math.Min(i0, i); i1 = Math.Max(i1, i); j0 = Math.Min(j0, j); j1 = Math.Max(j1, j);
            }
            i0 -= 10; j0 -= 10; i1 += 10; j1 += 10;
            int w = i1 - i0 + 1, h = j1 - j0 + 1;
            var map = new float[w * h * 4];
            var best = new float[w * h];
            for (int k = 0; k < w * h; k++) { best[k] = float.MaxValue; map[k * 4] = 99f; }
            float along = 0f;
            for (int k = 0; k + 1 < course.Length; k++)
            {
                var a = course[k]; var b = course[k + 1];
                float dx = b.X - a.X, dz = b.Y - a.Y, len = MathF.Sqrt(dx * dx + dz * dz);
                if (len < 0.01f) continue;
                // How steeply it runs, over about 200 m either way.
                int up = Math.Max(k - 5, 0), down = Math.Min(k + 5, course.Length - 1);
                float run = 0f;
                for (int q = up; q < down; q++) run += new Vector2(course[q + 1].X - course[q].X, course[q + 1].Y - course[q].Y).Length();
                float white = Math.Clamp((course[up].Z - course[down].Z) / Math.Max(run, 1f) / 0.03f, 0f, 1f);
                float reach = a.W / 2f + Banks;
                int ia = Cell(Math.Min(a.X, b.X) - reach, terrain.OriginI) - i0, ib = Cell(Math.Max(a.X, b.X) + reach, terrain.OriginI) - i0 + 1;
                int ja = Cell(Math.Min(a.Y, b.Y) - reach, terrain.OriginJ) - j0, jb = Cell(Math.Max(a.Y, b.Y) + reach, terrain.OriginJ) - j0 + 1;
                for (int j = Math.Max(ja, 0); j <= Math.Min(jb, h - 1); j++)
                for (int i = Math.Max(ia, 0); i <= Math.Min(ib, w - 1); i++)
                {
                    float x = (i + i0 - terrain.OriginI) * Terrain.Cell - a.X, z = (j + j0 - terrain.OriginJ) * Terrain.Cell - a.Y;
                    float t = (x * dx + z * dz) / (len * len), c = Math.Clamp(t, 0f, 1f);
                    float ox = x - c * dx, oz = z - c * dz, off = MathF.Sqrt(ox * ox + oz * oz);
                    int o = j * w + i;
                    if (off > reach || off >= best[o]) continue;
                    best[o] = off;
                    float width = a.W + (b.W - a.W) * c;
                    map[o * 4] = MathF.Sign(x * dz - z * dx) * off / (width / 2f);
                    map[o * 4 + 1] = along + c * len;
                    map[o * 4 + 2] = a.Z + (b.Z - a.Z) * c;
                    map[o * 4 + 3] = white;
                }
                along += len;
            }
            RiverAt = new Rect2I(i0, j0, w, h);
            River = Image.CreateFromData(w, h, false, Image.Format.Rgbaf, System.Runtime.InteropServices.MemoryMarshal.AsBytes(map.AsSpan()).ToArray());
        }
    }
}
