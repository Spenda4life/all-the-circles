using System.Collections.Generic;
using Godot;

namespace AllTheCircles.Game
{
    /// <summary>
    /// The cloud a hard turn pulls out of damp air, over both wings: a real volume. A tight hull around each wing is drawn,
    /// and its shader walks each pixel's view ray through a density made of the wing's own shape (baked once per jet type
    /// from the model: where the skin is, how thick the cloud stands on it, where it starts and dies) and a small tiling 3D noise
    /// that streams back with the air. The ray stops at whatever solid the screen already shows, so the wing, body and fins cut it.
    /// The stall's cloud is the same substance at a bigger dose. One draw call per jet, none when there is no cloud.
    /// </summary>
    public sealed partial class WingVapour : MeshInstance3D
    {
        // The looks, for tuning. The rest is in the shader's constants and Shape.Bake.
        private const float RiseTime = 0.2f, FallTime = 0.085f; // s: gone in about 0.25 s after the g goes
        private const float FlowSpeed = 15f;    // m/s backward over the wing; the true airspeed would only strobe
        private const float StallFlow = 0.55f;  // the stalled air's share of it: it hangs and tumbles
        private const float NoiseTile = 3.4f;   // m
        private const float DrawDistance = 3000f;

        private const float Off = 0.004f;       // below this nothing is drawn

        private Shape _shape;
        private ShaderMaterial _mat;
        private float _wing, _stall, _flow, _clock;
        private int _frames;
        private bool _big;

        /// <summary>For a jet from the model file <paramref name="model"/>; the rest is the right wing's planform. Without a file the wing is taken as flat.</summary>
        public static WingVapour Create(string model, Vector3 rootLE, float rootChord, Vector3 tipLE, float tipChord)
        {
            string key = model ?? $"{rootLE}{tipLE}";
            if (!Shapes.TryGetValue(key, out var shape)) Shapes[key] = shape = new Shape(model, rootLE, rootChord, tipLE, tipChord);
            _shader ??= new Shader { Code = Graphics.Simple ? SheetCode : Code };
            var mat = new ShaderMaterial { Shader = _shader, RenderPriority = 1 }; // after the heat haze, which redraws the screen without it
            if (!Graphics.Simple) mat.SetShaderParameter("noise", _noise ??= Noise());
            mat.SetShaderParameter("map", shape.Map);
            mat.SetShaderParameter("map_box", new Vector4(shape.MaxX, shape.Z0, shape.Z1, 0f));
            var v = new WingVapour
            {
                _shape = shape, _mat = mat, MaterialOverride = mat, CastShadow = ShadowCastingSetting.Off,
                GIMode = GIModeEnum.Disabled, VisibilityRangeEnd = DrawDistance,
            };
            v.UseHull(false);
            return v;
        }

        /// <summary>How much cloud the flight state asks for, 0..1 each; called every drawn frame. The lag, the growth and the breathing are added here.</summary>
        public void Set(float wing, float stall, float dt, bool frozen)
        {
            if (!frozen)
            {
                _wing = Follow(_wing, wing, dt);
                _stall = Follow(_stall, stall, dt);
                _clock += dt;
                // One tile is one lap, so the noise never jumps however long the match; the shader uses whole multiples of it.
                _flow = Mathf.PosMod(_flow + dt * FlowSpeed * Mathf.Lerp(1f, StallFlow, _stall) / NoiseTile, 16f);
            }
            // Drawn for the first frames so its shader is ready before it's needed.
            Visible = Mathf.Max(_wing, _stall) > Off || ++_frames < 4;
            if (!Visible) return;
            UseHull(_stall > Off);
            float breath = 1f + 0.07f * Mathf.Sin(_clock * 9.1f) + 0.05f * Mathf.Sin(_clock * 23.7f + 1f);
            _mat.SetShaderParameter("dose", new Vector2(_wing * breath, _stall));
            _mat.SetShaderParameter("flow", _flow);
            _mat.SetShaderParameter("sun", GlobalBasis.Inverse() * FlightWorld.SunDirection);
        }

        private static float Follow(float now, float to, float dt)
        {
            now = Mathf.Lerp(to, now, Mathf.Exp(-dt / (to > now ? RiseTime : FallTime)));
            return now < Off && to <= 0f ? 0f : now;
        }

        private void UseHull(bool big)
        {
            if (Graphics.Simple) { Mesh ??= _sheet ??= Sheet(); return; }
            if (Mesh != null && big == _big) return;
            _big = big;
            var hull = big ? _shape.StallHull : _shape.WingHull;
            Mesh = hull.Mesh;
            _mat.SetShaderParameter("front", hull.Front);
            _mat.SetShaderParameter("aft", hull.Aft);
            _mat.SetShaderParameter("top", hull.Top);
            _mat.SetShaderParameter("bottom", hull.Bottom);
        }

        // ------------------------------------------------------------------ the wing's shape, baked

        private static readonly Dictionary<string, Shape> Shapes = new Dictionary<string, Shape>();
        private static Shader _shader;
        private static ImageTexture3D _noise;

        /// <summary>Six flat sides around one wing's cloud. Front, aft and top are lines over x: (at x = 0, slope).</summary>
        private struct Hull { public ArrayMesh Mesh; public Vector2 Front, Aft, Top; public float Bottom; }

        private sealed class Shape
        {
            private const int W = 64, H = 128;
            public readonly float MaxX, Z0, Z1;
            /// <summary>Over the wing's plan, |x| across and z down: skin height (m), cloud thickness (m), density 0..1, and how far back from its front (m, for the stall).</summary>
            public readonly ImageTexture Map;
            public readonly Hull WingHull, StallHull;

            public Shape(string model, Vector3 rootLE, float rootChord, Vector3 tipLE, float tipChord)
            {
                float tipX = tipLE.X, rootTE = rootLE.Z + rootChord, tipTE = tipLE.Z + tipChord;
                MaxX = tipX + 0.9f;
                Z0 = rootLE.Z - 5f;
                Z1 = Mathf.Max(rootTE, tipTE) + 5f;
                float X(int i) => (i + 0.5f) / W * MaxX;
                float Z(int j) => Z0 + (j + 0.5f) / H * (Z1 - Z0);

                var skin = new float[W, H];
                for (int i = 0; i < W; i++) for (int j = 0; j < H; j++) skin[i, j] = float.NaN;
                if (model != null)
                    foreach (var part in JetMesh.Load(model))
                        if (part.Name.Length == 0 || part.Name.StartsWith("aileron")) part.TopHeights(skin, MaxX, Z0, Z1);

                // The front and back edge of each slice. Inboard, the body hides them: there the strake's front and the wing's back carry on.
                float[] le = new float[W], te = new float[W];
                for (int i = W - 1; i >= 0; i--)
                {
                    float x = X(i), f = Mathf.Clamp((x - rootLE.X) / (tipX - rootLE.X), 0f, 1.05f);
                    le[i] = Mathf.Lerp(rootLE.Z, tipLE.Z, f);
                    te[i] = Mathf.Lerp(rootTE, tipTE, f);
                    if (model == null || x > tipX) continue;
                    if (x < 0.85f) { le[i] = le[i + 1]; te[i] = te[i + 1]; continue; }
                    int a = 0;
                    while (a < H - 1 && float.IsNaN(skin[i, a])) a++;
                    le[i] = Z(a);
                }
                float apex = le[0];
                Smooth(le, 2);

                // Skin height everywhere: ahead of and behind the wing it carries on from the edge, behind it rising a
                // little, as the air leaves a wing at a high angle of attack.
                for (int i = 0; i < W; i++)
                {
                    float x = X(i), last = float.NaN;
                    for (int j = 0; j < H; j++)
                    {
                        float z = Z(j);
                        if (float.IsNaN(skin[i, j]) || z > te[i] || x > tipX) skin[i, j] = last; else last = skin[i, j];
                    }
                    int first = 0;
                    while (first < H && float.IsNaN(skin[i, first])) first++;
                    for (int j = 0; j < H; j++)
                    {
                        if (first == H) skin[i, j] = i > 0 && model != null && x > 1f ? skin[i - 1, j] : Mathf.Lerp(rootLE.Y, tipLE.Y, Mathf.Clamp((x - rootLE.X) / (tipX - rootLE.X), 0f, 1f)) + 0.1f;
                        else if (j < first) skin[i, j] = skin[i, first];
                    }
                }
                Blur(skin, 2);

                var thick = new float[W, H];
                var dens = new float[W, H];
                var img = Image.CreateEmpty(W, H, false, Image.Format.Rgbah);
                for (int i = 0; i < W; i++)
                for (int j = 0; j < H; j++)
                {
                    float x = X(i), z = Z(j), out01 = Mathf.Clamp((x - 0.9f) / (tipX - 0.9f), 0f, 1f);
                    float back = z - le[i], chord = Mathf.Max(te[i] - le[i], 0.5f), past = z - te[i];
                    float grown = Mathf.Clamp(back / Mathf.Min(chord, 3.2f), 0f, 1f);
                    // Nearly all of it is the vortex off the leading edge extension: a cone from the extension's tip that widens
                    // and rises as it goes back over the inner wing. The rest of the wing gets a thin film.
                    float cone = Mathf.Clamp((z - apex) / (rootTE - apex), 0f, 1.35f), size = tipX / 6.3f;
                    float core = x - Mathf.Lerp(1.0f, rootLE.X + 0.3f, Mathf.Min(cone * 1.3f, 1f));
                    core /= Mathf.Lerp(0.28f, 1.55f, cone) * size * (core < 0f ? 0.7f : 1f);
                    float vortex = Mathf.Exp(-core * core);
                    float film = Mathf.Lerp(0.36f, 0.2f, out01);
                    thick[i, j] = 0.13f + 0.35f * Mathf.Pow(grown, 0.65f) + 2.3f * size * Mathf.Pow(cone, 0.75f) * Mathf.Sqrt(vortex);
                    float tail = Mathf.Lerp(1.6f, 5.4f, vortex);
                    dens[i, j] = Step(0.02f, 0.45f, back) * (1f - Step(-0.6f, tail, past))
                               * (1f - Step(tipX - 0.7f, tipX + 0.15f, x)) * Step(0.15f, 1.0f, x)
                               * Mathf.Lerp(film, 1.25f, vortex);
                }
                for (int i = 0; i < W; i++)
                for (int j = 0; j < H; j++)
                    img.SetPixel(i, j, new Color(skin[i, j], thick[i, j], dens[i, j], Z(j) - le[i]));
                Map = ImageTexture.CreateFromImage(img);

                // The hulls: planes laid over every texel that can hold any cloud.
                Hull Around(bool stall)
                {
                    float maxX = 0f, bottom = 99f;
                    var pts = new List<Vector3>();
                    for (int i = 0; i < W; i++)
                    for (int j = 0; j < H; j++)
                    {
                        float back = Z(j) - le[i], d = stall ? StallDensity(X(i), back, tipX) : 0f;
                        if (Mathf.Max(dens[i, j], d) < 0.01f) continue;
                        maxX = Mathf.Max(maxX, X(i) + MaxX / W);
                        bottom = Mathf.Min(bottom, skin[i, j] - 0.08f);
                        pts.Add(new Vector3(X(i), skin[i, j] + (stall ? StallTop(thick[i, j], back) : thick[i, j]), Z(j)));
                    }
                    var hull = new Hull { Bottom = bottom };
                    Vector2 Lay(System.Func<Vector3, float> v, float sign)
                    {
                        // The line over x that holds every point on one side and lies closest to them on average.
                        Vector2 best = Vector2.Zero;
                        float least = float.MaxValue;
                        for (float slope = -1.5f; slope <= 2f; slope += 0.05f)
                        {
                            float at = float.MinValue;
                            foreach (var p in pts) at = Mathf.Max(at, sign * (v(p) - slope * p.X));
                            float mean = at + sign * slope * maxX * 0.5f;
                            if (mean < least) { least = mean; best = new Vector2(sign * at, slope); }
                        }
                        return best;
                    }
                    float cell = (Z1 - Z0) / H;
                    hull.Front = Lay(p => p.Z, -1f) - new Vector2(cell, 0f);
                    hull.Aft = Lay(p => p.Z, 1f) + new Vector2(cell, 0f);
                    hull.Top = Lay(p => p.Y, 1f);
                    var b = new MeshBuilder();
                    foreach (int side in new[] { -1, 1 })
                    {
                        int P(bool tip, bool aft, bool up)
                        {
                            float x = tip ? maxX : 0f;
                            var z = aft ? hull.Aft : hull.Front;
                            return b.Add(new Vector3(x * side, up ? hull.Top.X + hull.Top.Y * x : bottom, z.X + z.Y * x), Colors.White, new Vector2(side, maxX));
                        }
                        int a = P(false, false, false), c = P(true, false, false), d = P(true, true, false), e = P(false, true, false);
                        int f = P(false, false, true), g = P(true, false, true), h = P(true, true, true), k = P(false, true, true);
                        b.Quad(a, c, d, e, Vector3.Down); b.Quad(f, g, h, k, Vector3.Up);
                        b.Quad(a, c, g, f, Vector3.Forward); b.Quad(e, d, h, k, Vector3.Back);
                        b.Quad(a, e, k, f, Vector3.Left * side); b.Quad(c, d, h, g, Vector3.Right * side);
                    }
                    hull.Mesh = b.Build();
                    return hull;
                }
                WingHull = Around(false);
                StallHull = Around(true);
            }

            // These two repeat the shader's stall lines (see density there).
            private static float StallDensity(float x, float back, float tipX) => Step(0f, 0.8f, back) * (1f - Step(4f, 8.5f, back)) * Step(0.1f, 1.1f, x) * (1f - Step(tipX - 0.7f, tipX + 0.5f, x));
            private static float StallTop(float thick, float back) => thick * 1.25f + 0.6f + 1.3f * Step(0f, 6f, back);

            private static float Step(float a, float b, float t)
            {
                float x = Mathf.Clamp((t - a) / (b - a), 0f, 1f);
                return x * x * (3f - 2f * x);
            }

            private static void Smooth(float[] v, int times)
            {
                for (; times > 0; times--)
                {
                    var o = (float[])v.Clone();
                    for (int i = 1; i < v.Length - 1; i++) v[i] = (o[i - 1] + 2f * o[i] + o[i + 1]) / 4f;
                }
            }

            private static void Blur(float[,] v, int times)
            {
                for (; times > 0; times--)
                {
                    var o = (float[,])v.Clone();
                    for (int i = 0; i < W; i++)
                    for (int j = 0; j < H; j++)
                    {
                        float s = 0f;
                        for (int a = -1; a <= 1; a++) for (int b = -1; b <= 1; b++) s += o[Mathf.Abs(Mathf.Min(i + a, W - 1)), Mathf.Clamp(j + b, 0, H - 1)];
                        v[i, j] = s / 9f;
                    }
                }
            }
        }

        /// <summary>A tiling block of cloudy noise (three octaves of gradient noise), stretched to use the whole range.</summary>
        private static ImageTexture3D Noise()
        {
            const int N = 48;
            var rng = new System.Random(7);
            var val = new float[N * N * N];
            float weight = 1f;
            foreach (int cells in new[] { 4, 8, 16 })
            {
                var grad = new Vector3[cells * cells * cells];
                for (int i = 0; i < grad.Length; i++)
                    grad[i] = new Vector3((float)rng.NextDouble() - 0.5f, (float)rng.NextDouble() - 0.5f, (float)rng.NextDouble() - 0.5f).Normalized();
                for (int z = 0, at = 0; z < N; z++) for (int y = 0; y < N; y++) for (int x = 0; x < N; x++, at++)
                {
                    float fx = x * cells / (float)N, fy = y * cells / (float)N, fz = z * cells / (float)N, sum = 0f;
                    int ix = (int)fx, iy = (int)fy, iz = (int)fz;
                    fx -= ix; fy -= iy; fz -= iz;
                    for (int c = 0; c < 8; c++)
                    {
                        int cx = c & 1, cy = (c >> 1) & 1, cz = c >> 2;
                        float dx = fx - cx, dy = fy - cy, dz = fz - cz;
                        Vector3 g = grad[(ix + cx) % cells + cells * ((iy + cy) % cells + cells * ((iz + cz) % cells))];
                        sum += (dx * g.X + dy * g.Y + dz * g.Z) * Fade(1f - Mathf.Abs(dx)) * Fade(1f - Mathf.Abs(dy)) * Fade(1f - Mathf.Abs(dz));
                    }
                    val[at] += sum * weight;
                }
                weight *= 0.55f;
            }
            var slices = new Godot.Collections.Array<Image>();
            for (int z = 0; z < N; z++)
            {
                var bytes = new byte[N * N];
                for (int i = 0; i < bytes.Length; i++) bytes[i] = (byte)Mathf.Clamp(127.5f + val[z * N * N + i] * 215f, 0f, 255f);
                slices.Add(Image.CreateFromData(N, N, false, Image.Format.R8, bytes));
            }
            var tex = new ImageTexture3D();
            tex.Create(Image.Format.R8, N, N, N, false, slices);
            return tex;
        }

        private static float Fade(float t) => t * t * t * (t * (t * 6f - 15f) + 10f);

        // ------------------------------------------------------------------ for Graphics.Simple

        private static ArrayMesh _sheet;

        /// <summary>A flat net over each wing, one unit long and wide; the shader lays it on the cloud.</summary>
        private static ArrayMesh Sheet()
        {
            const int across = 12, back = 20;
            var b = new MeshBuilder();
            foreach (int side in new[] { -1, 1 })
            {
                var at = new int[across + 1, back + 1];
                for (int i = 0; i <= across; i++) for (int j = 0; j <= back; j++) at[i, j] = b.Add(new Vector3(side * i / (float)across, 0f, j / (float)back), Colors.White);
                for (int i = 0; i < across; i++) for (int j = 0; j < back; j++) b.Quad(at[i, j], at[i + 1, j], at[i + 1, j + 1], at[i, j + 1], Vector3.Up);
            }
            var mesh = b.Build();
            mesh.CustomAabb = new Aabb(new Vector3(-9f, -4f, -12f), new Vector3(18f, 10f, 28f));
            return mesh;
        }

        /// <summary>The cloud as one see-through sheet at half its height, from the same map: no walk through it and no look at the screen's depth.</summary>
        private const string SheetCode = @"
shader_type spatial;
render_mode unshaded, blend_mix, depth_draw_never, cull_disabled, shadows_disabled;
uniform sampler2D map : filter_linear, repeat_disable;
uniform vec4 map_box;              // widest x, first z, last z
uniform vec2 dose = vec2(0.0);     // wing cloud, stall cloud
uniform float flow = 0.0;
varying float thick;
varying vec2 at;
void vertex() {
    float x = abs(VERTEX.x) * map_box.x;
    vec4 m = textureLod(map, vec2(abs(VERTEX.x), VERTEX.z), 0.0);
    at = vec2(x, mix(map_box.y, map_box.z, VERTEX.z));
    float stall = dose.y * smoothstep(0.0, 0.8, m.a) * (1.0 - smoothstep(4.0, 8.5, m.a)) * smoothstep(0.1, 1.1, x) * (1.0 - smoothstep(map_box.x - 1.6, map_box.x - 0.4, x));
    thick = max(m.b * clamp(dose.x * 1.95 - 0.65 * abs(VERTEX.x), 0.0, 1.05), stall * 1.1);
    VERTEX = vec3(sign(VERTEX.x) * x, m.r + 0.06 + m.g * 0.45 + 0.6 * stall, at.y);
}
void fragment() {
    float streaks = 0.86 + 0.14 * sin(at.x * 9.0 + sin(at.y * 1.3 - flow * 12.5664) * 1.2) * sin(at.y * 2.1 - flow * 25.1327 + at.x * 2.0);
    ALBEDO = vec3(0.93, 0.95, 0.98);
    ALPHA = clamp(thick * streaks, 0.0, 1.0) * 0.8;
}
";

        // ------------------------------------------------------------------ the shader

        // Everything runs in the jet's own space with x mirrored to the right wing. The hull's back faces are drawn, so it
        // also works from inside the cloud; the ray's way in comes from the hull's planes.
        private const string Code = @"
shader_type spatial;
render_mode unshaded, blend_mix, depth_draw_never, depth_test_disabled, cull_front, shadows_disabled;
uniform sampler2D depth_tex : hint_depth_texture, filter_nearest, repeat_disable;
uniform sampler3D noise : filter_linear, repeat_enable;
uniform sampler2D map : filter_linear, repeat_disable;
uniform vec4 map_box;              // widest x, first z, last z
uniform vec2 dose = vec2(0.0);     // wing cloud, stall cloud
uniform float flow = 0.0;          // noise tiles streamed past
uniform vec3 sun = vec3(0.0, 1.0, 0.0);
uniform vec2 front; uniform vec2 aft; uniform vec2 top; uniform float bottom;
varying vec3 eye;
varying vec3 ray;
varying flat vec2 side;            // which wing, widest x of the hull

const float TILE = 3.4;            // m, as NoiseTile
const float THICKNESS = 2.4;       // how fast the cloud swallows light, per metre
const vec3 SUNLIT = vec3(1.42, 1.38, 1.3);
const vec3 SHADE = vec3(0.46, 0.55, 0.68);

void vertex() {
    side = UV;
    eye = inverse(mat3(MODEL_MATRIX)) * (CAMERA_POSITION_WORLD - MODEL_MATRIX[3].xyz);
    ray = VERTEX - eye;
    eye.x *= side.x; ray.x *= side.x;
}

// The map at p, and how tall the cloud stands there: the stall lifts it off the wing and lets it run on behind.
vec4 plan(vec3 p, out float tall) {
    vec4 m = textureLod(map, vec2(p.x / map_box.x, (p.z - map_box.y) / (map_box.z - map_box.y)), 0.0);
    tall = mix(m.g, m.g * 1.25 + 0.6 + 1.3 * smoothstep(0.0, 6.0, m.a), dose.y);
    return m;
}

// Cloud at p, 0..1, and its height in the cloud (0 on the skin, 1 at the top).
float density(vec3 p, out float up) {
    float tall;
    vec4 m = plan(p, tall);
    float h = p.y - m.r, back = m.a, body = m.b;
    if (dose.y > 0.0) body = max(m.b, dose.y * smoothstep(0.0, 0.8, back) * (1.0 - smoothstep(4.0, 8.5, back))
        * smoothstep(0.1, 1.1, p.x) * (1.0 - smoothstep(map_box.x - 1.6, map_box.x - 0.4, p.x)));
    up = h / tall;
    if (body < 0.004 || up > 1.0 || h < -0.08) return 0.0;
    float env = body * (1.0 - smoothstep(0.2, 1.0, up)) * smoothstep(-0.08, 0.02, h);
    // It spreads out from the root as the dose grows.
    float have = max(clamp(dose.x * 1.95 - 0.65 * p.x / map_box.x, 0.0, 1.05), dose.y * 1.1);
    env *= have;
    if (env < 0.02) return 0.0;
    // Long along the wing's chord, short across it: streaks; rounder, tumbling lumps in the stall. The fine set streams faster.
    float s = side.x * 0.37;
    vec3 q = vec3(p.x, h * 1.1, p.z) / TILE;
    float n = textureLod(noise, q * vec3(1.0, 1.0, mix(0.5, 0.75, dose.y)) + vec3(s, flow * 0.125, -flow * 0.375), 0.0).r;
    float fine = textureLod(noise, q * vec3(3.0, 2.0, mix(0.42, 1.3, dose.y)) + vec3(n * 0.12, s, -flow * 0.75), 0.0).r;
    n = mix(n, fine, 0.38);
    return smoothstep(0.0, 0.9, env * 1.12 - (1.0 - n) * mix(0.85, 1.1, dose.y)) * mix(0.2, 1.0, n);
}

void fragment() {
    float far_t = length(ray);
    vec3 dir = ray / far_t;
    // Stop at the solid scene.
    float raw = texture(depth_tex, SCREEN_UV).r;
#if CURRENT_RENDERER == RENDERER_COMPATIBILITY
    vec4 seen = INV_PROJECTION_MATRIX * vec4(vec3(SCREEN_UV, raw) * 2.0 - 1.0, 1.0);
#else
    vec4 seen = INV_PROJECTION_MATRIX * vec4(SCREEN_UV * 2.0 - 1.0, raw, 1.0);
#endif
    float solid = seen.z / seen.w / VERTEX.z * far_t;
    float t1 = min(far_t, solid);
    // The way in: the last of the hull's planes that the ray crosses inward.
    float t0 = 0.0;
    float d0; float d1;
    d0 = -eye.x;                                  d1 = -dir.x;                    if (d1 < 0.0) t0 = max(t0, -d0 / d1);
    d0 = eye.x - side.y;                          d1 = dir.x;                     if (d1 < 0.0) t0 = max(t0, -d0 / d1);
    d0 = bottom - eye.y;                          d1 = -dir.y;                    if (d1 < 0.0) t0 = max(t0, -d0 / d1);
    d0 = eye.y - top.x - top.y * eye.x;           d1 = dir.y - top.y * dir.x;     if (d1 < 0.0) t0 = max(t0, -d0 / d1);
    d0 = front.x + front.y * eye.x - eye.z;       d1 = front.y * dir.x - dir.z;   if (d1 < 0.0) t0 = max(t0, -d0 / d1);
    d0 = eye.z - aft.x - aft.y * eye.x;           d1 = dir.z - aft.y * dir.x;     if (d1 < 0.0) t0 = max(t0, -d0 / d1);
    if (t1 <= t0 || max(dose.x, dose.y) < 0.004) discard;

    // Close in on the cloud with a few cheap looks at the map: from where the ray dips under its top to where it leaves again.
    const int LOOKS = 8;
    float look = (t1 - t0) / float(LOOKS), over = 0.0, begin = -1.0, end = t1;
    for (int i = 0; i <= LOOKS; i++) {
        float t = t0 + look * float(i), tall;
        vec3 p = eye + dir * t;
        float skin = plan(p, tall).r, above = p.y - skin - tall;
        if (begin < 0.0) {
            if (above < 0.0) begin = i == 0 ? t0 : t - look * clamp(above / (above - over) + 0.15, 0.0, 1.0);
        }
        else if (above > 0.0 && over < 0.0 || p.y < skin - 0.1) { end = t; break; }
        over = above;
    }
    if (begin < 0.0) discard;

    // Steps fit the length of the way through, fewer from far off. The start is scattered so the steps don't show as bands.
    float span = end - begin;
    float count = ceil(clamp(span / 0.14, 5.0, 20.0) * mix(1.0, 0.5, smoothstep(80.0, 400.0, t0)));
    float len = span / count;
    float t = begin + len * fract(52.9829189 * fract(dot(floor(FRAGCOORD.xy), vec2(0.06711056, 0.00583715))));
    float through = 1.0, bright = 0.0;
    for (int i = 0; i < int(count); i++) {
        vec3 p = eye + dir * t;
        float up;
        float d = density(p, up);
        if (d > 0.0) {
            // Its own shade: the cloud left above on the way to the sun, and one look at the noise a step that way.
            float up2;
            float d2 = density(p + sun * 0.32, up2);
            float light = exp(-3.6 * d2 - 1.2 * d * (1.0 - clamp(up, 0.0, 1.0)));
            float stop = exp(-d * THICKNESS * mix(1.0, 0.6, dose.y) * len);
            bright += through * (1.0 - stop) * light;
            through *= stop;
            if (through < 0.03) break;
        }
        t += len;
    }
    float a = 1.0 - through;
    if (a < 0.003) discard;
    // With the sun under the wing the wing shades it; the sky still lights it.
    float lit = smoothstep(0.1, 0.8, bright / a) * mix(0.25, 1.0, smoothstep(-0.25, 0.35, sun.y));
    vec3 col = mix(SHADE, SUNLIT, lit);
    col += vec3(0.4, 0.36, 0.3) * pow(max(dot(dir, sun), 0.0), 8.0) * through;
    ALBEDO = col;
    ALPHA = a * 0.86;
}
";
    }
}
