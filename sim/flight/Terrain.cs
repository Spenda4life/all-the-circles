using System;
using System.Numerics;
using System.Threading.Tasks;

namespace AllTheCircles.Sim.Flight
{
    /// <summary>
    /// The ground: a height grid that repeats every <see cref="Tile"/> metres in both directions, so the world never ends.
    /// Built from a seed, so every machine makes the same one. The game draws exactly these heights (bilinear between
    /// samples), so what you see is what you hit. Sea level is 0; below it is water.
    /// </summary>
    public sealed class Terrain
    {
        public const int Size = 2048;    // samples per side
        public const float Cell = 50f;   // metres between samples
        public const float Tile = Size * Cell;

        private static readonly Lazy<Terrain> _shared = new Lazy<Terrain>(() => Environment.GetEnvironmentVariable("ATC_GRID") is string f ? new Terrain(f) : new Terrain()); // STANDIN
        /// <summary>The ground everyone flies over, built once per run on first use (a second or two).</summary>
        public static Terrain Shared => _shared.Value;

        public readonly float[] Heights;
        public readonly int Seed;
        /// <summary>The sample that lies at the sim's x = 0, z = 0 (<see cref="At"/>).</summary>
        public readonly int OriginI, OriginJ;
        public float Min { get; private set; }
        public float Max { get; private set; }

        private static readonly Lazy<Terrain> _island = new Lazy<Terrain>(() => new Terrain(IslandSeed, -1, true));
        /// <summary>
        /// Attack and defend's own map (owner, 2026-12-25 and 29): a small island chain with the airbase on the middle one, at
        /// the map's middle, and nothing but sea round it.
        /// </summary>
        public static Terrain Island => _island.Value;
        private const int IslandSeed = 11;

        private Terrain(string file) // STANDIN
        {
            Heights = new float[Size * Size];
            Buffer.BlockCopy(System.IO.File.ReadAllBytes(file), 0, Heights, 0, Size * Size * 4);
            OriginI = OriginJ = Size / 2;
            Min = float.MaxValue; Max = float.MinValue;
            foreach (float h in Heights) { Min = Math.Min(Min, h); Max = Math.Max(Max, h); }
            if (Environment.GetEnvironmentVariable("ATC_RIVER") is not string r) return;
            var b = System.IO.File.ReadAllBytes(r);
            River = new Vector4[b.Length / 16];
            for (int k = 0; k < River.Length; k++) River[k] = new Vector4(BitConverter.ToSingle(b, k * 16), BitConverter.ToSingle(b, k * 16 + 4), BitConverter.ToSingle(b, k * 16 + 8), BitConverter.ToSingle(b, k * 16 + 12));
        }

        /// <summary>The river from its source down: x, z, the water's level and its width, m, where the map's own origin is. Null: none.</summary>
        public readonly Vector4[] River;

        public Terrain(int seed = 7) : this(seed, -1) { }

        /// <summary>Builds with at most <paramref name="threads"/> worker threads (-1: as many as the machine has).
        /// Every cell is computed on its own, so the heights are the same whatever the thread count.</summary>
        public Terrain(int seed, int threads, bool island = false)
        {
            Seed = seed;
            Heights = new float[Size * Size];
            Parallel.For(0, Size, new ParallelOptions { MaxDegreeOfParallelism = threads }, j =>
            {
                for (int i = 0; i < Size; i++)
                    Heights[j * Size + i] = island ? GenerateIsland(i / (float)Size, j / (float)Size) : Generate(i / (float)Size, j / (float)Size);
            });
            Min = float.MaxValue;
            Max = float.MinValue;
            foreach (float h in Heights) { Min = Math.Min(Min, h); Max = Math.Max(Max, h); }
        }

        private Terrain(Terrain map, int i, int j)
        {
            Heights = map.Heights;
            Seed = map.Seed;
            Min = map.Min;
            Max = map.Max;
            OriginI = i;
            OriginJ = j;
        }

        /// <summary>The same map with a match's middle at the sim's origin: the heights are shared, only where they are read from moves.</summary>
        public Terrain At(StartSpot spot) => new Terrain(this, Wrap(spot.East), Wrap(spot.North));

        private static int Wrap(int i) => i & (Size - 1); // Size is a power of two

        public float Sample(int i, int j)
        {
            return Heights[Wrap(j + OriginJ) * Size + Wrap(i + OriginI)];
        }

        /// <summary>Ground height at sim x, z (metres), bilinear between samples. Water is not included.</summary>
        public float Height(float x, float z)
        {
            float fx = x / Cell, fz = z / Cell;
            float west = MathF.Floor(fx), south = MathF.Floor(fz), u = fx - west, v = fz - south;
            int i = (int)west + OriginI, j = (int)south + OriginJ;
            int i0 = Wrap(i), i1 = Wrap(i + 1), j0 = Wrap(j) * Size, j1 = Wrap(j + 1) * Size;
            var h = Heights;
            float a = h[j0 + i0], b = h[j0 + i1], c = h[j1 + i0], d = h[j1 + i1];
            return (a + (b - a) * u) * (1f - v) + (c + (d - c) * u) * v;
        }

        /// <summary>What a jet would hit: the ground or the sea.</summary>
        public float Surface(float x, float z) => Math.Max(Height(x, z), 0f);

        private const float Steepest = 3.2f; // m up per m along: no slope of either map is steeper (LineOfSightTests)

        /// <summary>
        /// Whether no ground or sea rises above the straight line between two points. High over the ground it steps as far as the
        /// steepest slope would need to reach the line, so a look across the map costs a few dozen samples.
        /// </summary>
        public bool Clear(Vector3 from, Vector3 to)
        {
            if (Math.Min(from.Y, to.Y) > Max) return true;
            float east = to.X - from.X, north = to.Z - from.Z, up = to.Y - from.Y, along = MathF.Sqrt(east * east + north * north);
            if (along < 1f) return true;
            float closing = Steepest + MathF.Abs(up / along);
            for (float s = Cell / 2f; s < along;)
            {
                float t = s / along, clear = from.Y + up * t - Surface(from.X + east * t, from.Z + north * t);
                if (clear < 0f) return false;
                s += Math.Max(clear / closing, Cell / 2f);
            }
            return true;
        }

        // ------------------------------------------------------------------ generation

        /// <summary>Height at a point of the tile, given as 0..1 in each direction.</summary>
        private float Generate(float x, float y)
        {
            // Large land masses and seas.
            float continent = Fbm(x, y, 3, 4, 0.5f, 11) + 0.3f;
            float land = SmoothStep(-0.08f, 0.22f, continent);
            // Rolling hills everywhere on land.
            float hills = Fbm(x, y, 14, 6, 0.5f, 23);
            // Ridged mountains over about half the land, mostly inland, cut by valleys a few kilometres wide.
            float mask = SmoothStep(-0.1f, 0.35f, Fbm(x, y, 4, 2, 0.5f, 37) + (continent - 0.3f) * 0.6f);
            float ridges = Ridged(x, y, 9, 6, 51);

            float h = -260f + land * (300f + hills * 170f + SmoothStep(0.25f, 0.9f, continent) * 250f);
            h += land * mask * ridges * 2700f;
            // Mountain islands out at sea, so no fight is over empty water.
            float isle = SmoothStep(0.2f, 0.5f, Fbm(x, y, 9, 3, 0.45f, 71));
            h += (1f - land) * isle * (280f + ridges * 1300f);
            return h;
        }

        public const float PlainHeight = 22f; // m: the airbase's level ground
        /// <summary>All of the island chain is inside this (m from the middle): beyond it ships have deep water.</summary>
        public const float IslandReach = 5500f;
        private const float SeaDepth = 200f;

        /// <summary>One of the chain: its middle along the chain and to the right of it, its half-axes the same way, and its hills (m). The base's is first, and flat.</summary>
        private static readonly (float Along, float Right, float Long, float Wide, float Hills)[] Isles =
        {
            (0f, 0f, 1500f, 1000f, 0f), (2900f, 350f, 750f, 500f, 110f), (4500f, 900f, 420f, 300f, 55f), (-2750f, -450f, 650f, 450f, 90f), (-4200f, -1150f, 380f, 280f, 45f),
        };

        /// <summary>The island map's height at a point of the tile, its middle at (0, 0). The chain lies the way the runway does.</summary>
        private float GenerateIsland(float x, float y)
        {
            float east = (x < 0.5f ? x : x - 1f) * Tile, north = (y < 0.5f ? y : y - 1f) * Tile, high = -SeaDepth;
            if (east * east + north * north > IslandReach * IslandReach) return high;
            float sin = MathF.Sin(AirfieldDef.RunwayLies), cos = MathF.Cos(AirfieldDef.RunwayLies);
            float along = east * sin + north * cos, right = east * cos - north * sin;
            float shore = 0.25f * Fbm(x, y, 110, 4, 0.5f, 11);
            foreach (var isle in Isles)
            {
                float a = (along - isle.Along) / isle.Long, r = (right - isle.Right) / isle.Wide;
                float inland = 1f - MathF.Sqrt(a * a + r * r); // 1 at its middle, 0 at its half-axes
                if (inland < -0.6f) continue;
                float h = -SeaDepth + SmoothStep(-0.4f, 0.12f, inland + shore) * (SeaDepth + 8f);
                if (isle.Hills > 0f) h += SmoothStep(0.05f, 0.7f, inland + shore) * isle.Hills * (0.4f + Ridged(x, y, 90, 5, 51));
                else h = SimMath.Lerp(h, PlainHeight, SmoothStep(0.08f, 0.35f, inland));
                high = Math.Max(high, h);
            }
            return high;
        }

        private float Fbm(float x, float y, int cells, int octaves, float gain, int salt)
        {
            float sum = 0f, amp = 1f, norm = 0f;
            for (int o = 0; o < octaves; o++)
            {
                int p = cells << o;
                sum += amp * Perlin(x * p, y * p, p, Seed * 131 + salt + o * 7);
                norm += amp;
                amp *= gain;
            }
            return sum / norm * 1.6f;
        }

        /// <summary>Sharp crests: 1 - |noise|, squared, with each octave weighted by the one before (fewer crests on slopes).</summary>
        private float Ridged(float x, float y, int cells, int octaves, int salt)
        {
            float sum = 0f, amp = 0.5f, weight = 1f, norm = 0f;
            for (int o = 0; o < octaves; o++)
            {
                int p = cells << o;
                float r = 1f - MathF.Abs(Perlin(x * p, y * p, p, Seed * 131 + salt + o * 7));
                r *= r;
                r *= weight;
                weight = SimMath.Clamp01(r * 1.6f);
                sum += r * amp;
                norm += amp;
                amp *= 0.5f;
            }
            return sum / norm;
        }

        private static float SmoothStep(float a, float b, float v)
        {
            float t = SimMath.Clamp01((v - a) / (b - a));
            return t * t * (3f - 2f * t);
        }

        /// <summary>Gradient noise on a lattice that repeats every <paramref name="period"/> cells. Roughly -1..1.</summary>
        private static float Perlin(float x, float y, int period, int seed)
        {
            int x0 = (int)MathF.Floor(x), y0 = (int)MathF.Floor(y);
            float fx = x - x0, fy = y - y0;
            float u = fx * fx * fx * (fx * (fx * 6f - 15f) + 10f), v = fy * fy * fy * (fy * (fy * 6f - 15f) + 10f);
            float g00 = Grad(x0, y0, period, seed, fx, fy), g10 = Grad(x0 + 1, y0, period, seed, fx - 1f, fy);
            float g01 = Grad(x0, y0 + 1, period, seed, fx, fy - 1f), g11 = Grad(x0 + 1, y0 + 1, period, seed, fx - 1f, fy - 1f);
            float a = g00 + (g10 - g00) * u, b = g01 + (g11 - g01) * u;
            return (a + (b - a) * v) * 1.414f;
        }

        private static readonly float[] GradX = new float[16], GradY = new float[16];

        static Terrain()
        {
            for (int k = 0; k < 16; k++) { GradX[k] = MathF.Cos(k * MathF.PI / 8f + 0.2f); GradY[k] = MathF.Sin(k * MathF.PI / 8f + 0.2f); }
        }

        private static float Grad(int ix, int iy, int period, int seed, float dx, float dy)
        {
            ix = ((ix % period) + period) % period;
            iy = ((iy % period) + period) % period;
            uint h = (uint)ix * 0x8da6b343u ^ (uint)iy * 0xd8163841u ^ (uint)seed * 0xcb1ab31fu;
            h ^= h >> 15; h *= 0x2c1b3c6du; h ^= h >> 12; h *= 0x297a2d39u; h ^= h >> 15;
            int k = (int)(h >> 28);
            return GradX[k] * dx + GradY[k] * dy;
        }
    }
}
