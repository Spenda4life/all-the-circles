using AllTheCircles.Sim;
using AllTheCircles.Sim.Flight;
using Godot;

namespace AllTheCircles.Game
{
    /// <summary>
    /// Everything around the jet: sky, sun, haze, ground, sea, clouds and the air streaks that show speed.
    /// All procedural; nothing is loaded from files. Ground, sea, clouds and streaks follow the camera, so the world has no edge.
    /// </summary>
    public partial class FlightWorld : Node3D
    {
        public Terrain Terrain;
        public DirectionalLight3D Sun;
        /// <summary>The sky, light and haze (the debrief's top-down view turns the haze off: it looks down through kilometres of it).</summary>
        public Godot.Environment Env;
        /// <summary>Off while the debrief looks straight down: they hide the jets under them.</summary>
        public bool CloudsVisible { get => _clouds.Visible; set => _clouds.Visible = value; }
        private Node3D _clouds;
        public static readonly Vector3 SunDirection = new Vector3(-0.45f, 0.62f, -0.64f).Normalized(); // towards the sun

        private MeshInstance3D _ground, _sea;
        private readonly GorgeView _gorges = new GorgeView { Name = "Gorges" };
        private NoiseTexture2D _detail; // the noise every ground, rock and waterfall texture is made of
        private ShaderMaterial _streakMaterial, _groundMaterial;

        public const float CloudBase = 2300f, CloudTop = 3300f;

        public override void _Ready()
        {
            BuildSky();
            BuildGround();
            BuildSea();
            BuildClouds();
            BuildStreaks();
        }

        /// <summary>
        /// Draws this map with its origin in the middle: each match starts at its own spot, attack and defend on a map of its own.
        /// With the runway, taxiway and apron of <paramref name="field"/> painted on it (null: none).
        /// </summary>
        public void Show(Terrain terrain, GroundTarget field = null)
        {
            Terrain = terrain;
            _groundMaterial.SetShaderParameter("heights", Heights(terrain));
            _groundMaterial.SetShaderParameter("origin", GorgeView.Origin(terrain));
            var (mouths, sizes) = GorgeView.Mouths(terrain);
            _groundMaterial.SetShaderParameter("mouth_count", mouths.Length);
            if (mouths.Length > 0) { _groundMaterial.SetShaderParameter("mouths", mouths); _groundMaterial.SetShaderParameter("mouth_sizes", sizes); }
            _gorges.Show(terrain, Heights(terrain), _detail);
            _groundMaterial.SetShaderParameter("field", field == null ? Vector4.Zero : new Vector4(field.Position.X, field.Position.Z, Mathf.Sin(field.Heading), Mathf.Cos(field.Heading)));
            BurnField(0f);
        }

        /// <summary>Each map's heights on the graphics card, made the first time it is shown.</summary>
        private readonly System.Collections.Generic.Dictionary<float[], ImageTexture> _heights = new System.Collections.Generic.Dictionary<float[], ImageTexture>();

        private ImageTexture Heights(Terrain terrain)
        {
            if (_heights.TryGetValue(terrain.Heights, out var made)) return made;
            var bytes = new byte[Terrain.Size * Terrain.Size * 4];
            System.Buffer.BlockCopy(terrain.Heights, 0, bytes, 0, bytes.Length);
            var img = Image.CreateFromData(Terrain.Size, Terrain.Size, false, Image.Format.Rf, bytes);
            img.GenerateMipmaps();
            return _heights[terrain.Heights] = ImageTexture.CreateFromImage(img);
        }

        /// <summary>How scorched the ground round the airfield's buildings is, 0 to 1.</summary>
        public void BurnField(float burnt) => _groundMaterial.SetShaderParameter("burnt", burnt);

        /// <summary>Call every frame after the camera has moved. <paramref name="air"/> is the jet's velocity (m/s).</summary>
        public void Follow(Camera3D cam, Vector3 air)
        {
            Vector3 p = cam.GlobalPosition;
            float snap = Terrain.Cell * 2f;
            _ground.Position = new Vector3(Mathf.Snapped(p.X, snap), 0f, Mathf.Snapped(p.Z, snap));
            _sea.Position = new Vector3(Mathf.Snapped(p.X, 1000f), 0f, Mathf.Snapped(p.Z, 1000f));
            _streakMaterial.SetShaderParameter("air", air);
        }

        // ------------------------------------------------------------------ sky and light

        private void BuildSky()
        {
            var sky = new ProceduralSkyMaterial
            {
                SkyTopColor = new Color(0.16f, 0.34f, 0.66f),
                SkyHorizonColor = new Color(0.62f, 0.73f, 0.86f),
                SkyCurve = 0.12f,
                GroundBottomColor = new Color(0.24f, 0.29f, 0.33f),
                GroundHorizonColor = new Color(0.62f, 0.73f, 0.86f),
                GroundCurve = 0.05f,
                SunAngleMax = 18f,
                SunCurve = 0.08f,
            };
            var env = new Godot.Environment
            {
                BackgroundMode = Godot.Environment.BGMode.Sky,
                Sky = new Sky { SkyMaterial = sky, RadianceSize = Sky.RadianceSizeEnum.Size256 },
                AmbientLightSource = Godot.Environment.AmbientSource.Sky,
                AmbientLightSkyContribution = 1f,
                AmbientLightEnergy = 0.9f,
                ReflectedLightSource = Godot.Environment.ReflectionSource.Sky,
                TonemapMode = Godot.Environment.ToneMapper.Filmic,
                TonemapExposure = 1.0f,
                TonemapWhite = 6f,
                GlowEnabled = true,
                GlowIntensity = 0.5f,
                GlowBloom = 0.02f,
                GlowHdrThreshold = 1.4f,
                GlowBlendMode = Godot.Environment.GlowBlendModeEnum.Softlight,
                FogEnabled = true,
                FogMode = Godot.Environment.FogModeEnum.Exponential,
                FogLightColor = new Color(0.66f, 0.75f, 0.86f),
                FogLightEnergy = 1f,
                FogSunScatter = 0.25f,
                FogDensity = 0.000028f,
                FogAerialPerspective = 0.6f,
                FogSkyAffect = 0f,
                FogHeight = 1800f,
                FogHeightDensity = 0.00012f,
                AdjustmentEnabled = true,
                AdjustmentSaturation = 1.08f,
                AdjustmentContrast = 1.03f,
            };
            if (JetStyle.Detail)
            {
                // The detailed look: AgX tone mapping and ambient occlusion.
                env.TonemapMode = Godot.Environment.ToneMapper.Agx;
                env.TonemapExposure = 1.05f;
                env.SsaoEnabled = true;
                env.SsaoRadius = 1.2f;
                env.SsaoIntensity = 2.5f;
                env.GlowIntensity = 0.7f;
                env.GlowBloom = 0.04f;
            }
            Env = env;
            AddChild(new WorldEnvironment { Name = "Env", Environment = env });

            Sun = new DirectionalLight3D
            {
                Name = "Sun",
                LightColor = new Color(1f, 0.95f, 0.87f),
                LightEnergy = 1.5f,
                ShadowEnabled = true,
                DirectionalShadowMode = DirectionalLight3D.ShadowMode.Parallel2Splits,
                DirectionalShadowMaxDistance = 220f,
                ShadowBlur = 1.5f,
            };
            AddChild(Sun);
            Sun.LookAt(-SunDirection, Vector3.Up);
        }

        // ------------------------------------------------------------------ ground

        private const int GridSize = 360;   // quads per side
        private const float GridNear = 7f;  // metres between vertices under the camera
        private const float GridReach = 45000f;

        /// <summary>
        /// One square grid, fine in the middle and coarse at the edge, that slides with the camera. The vertex shader lifts
        /// each vertex to the terrain height, reading coarser (pre-blurred) heights where the grid is coarse so the far
        /// ground doesn't shimmer as it slides.
        /// </summary>
        private void BuildGround()
        {
            Terrain ??= new Terrain();
            float a = GridNear * GridSize / 2f, b = GridReach - a;
            float Map(float u) => Mathf.Sign(u) * (a * Mathf.Abs(u) + b * Mathf.Pow(Mathf.Abs(u), 4f));
            float Spacing(float u) => (a + 4f * b * Mathf.Pow(Mathf.Abs(u), 3f)) * 2f / GridSize;

            int n = GridSize + 1;
            var verts = new Vector3[n * n];
            var uvs = new Vector2[n * n];
            for (int j = 0; j < n; j++)
            for (int i = 0; i < n; i++)
            {
                float u = i * 2f / GridSize - 1f, v = j * 2f / GridSize - 1f;
                verts[j * n + i] = new Vector3(Map(u), 0f, Map(v));
                uvs[j * n + i] = new Vector2(Mathf.Max(Spacing(u), Spacing(v)), 0f);
            }
            var idx = new int[GridSize * GridSize * 6];
            int k = 0;
            for (int j = 0; j < GridSize; j++)
            for (int i = 0; i < GridSize; i++)
            {
                int v0 = j * n + i, v1 = v0 + 1, v2 = v0 + n, v3 = v2 + 1;
                // Godot's front faces wind clockwise seen from outside (here: from above).
                idx[k++] = v0; idx[k++] = v1; idx[k++] = v2;
                idx[k++] = v1; idx[k++] = v3; idx[k++] = v2;
            }
            var arrays = new Godot.Collections.Array();
            arrays.Resize((int)Mesh.ArrayType.Max);
            arrays[(int)Mesh.ArrayType.Vertex] = verts;
            arrays[(int)Mesh.ArrayType.TexUV] = uvs;
            arrays[(int)Mesh.ArrayType.Index] = idx;
            var mesh = new ArrayMesh();
            mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, arrays);
            mesh.CustomAabb = new Aabb(new Vector3(-GridReach, -500f, -GridReach), new Vector3(GridReach * 2f, 4000f, GridReach * 2f));

            var mat = new ShaderMaterial { Shader = new Shader { Code = GroundShader } };
            mat.SetShaderParameter("tile", Terrain.Tile);
            mat.SetShaderParameter("cell", Terrain.Cell);
            mat.SetShaderParameter("runway", new Vector2(AirfieldDef.RunwayLength, AirfieldDef.RunwayWidth) / 2f);
            _groundMaterial = mat;
            _detail = Noise(512, 0.012f, 3, false);
            mat.SetShaderParameter("detail", _detail);
            AddChild(_gorges);
            Show(Terrain);
            _ground = new MeshInstance3D { Name = "Ground", Mesh = mesh, MaterialOverride = mat, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off };
            AddChild(_ground);
        }

        private static NoiseTexture2D Noise(int size, float frequency, int octaves, bool normal, float bump = 4f) => new NoiseTexture2D
        {
            Width = size, Height = size, Seamless = true, GenerateMipmaps = true, AsNormalMap = normal, BumpStrength = bump,
            Noise = new FastNoiseLite { Frequency = frequency, FractalOctaves = octaves, NoiseType = FastNoiseLite.NoiseTypeEnum.SimplexSmooth },
        };

        private const string GroundShader = @"
shader_type spatial;
render_mode cull_back, diffuse_burley;

uniform sampler2D heights : filter_linear_mipmap, repeat_enable;
uniform sampler2D detail : filter_linear_mipmap_anisotropic, repeat_enable;
uniform float tile;
uniform float cell;
uniform vec2 origin;
varying vec3 wpos;

uniform vec4 field;        // the airfield: sim x, z, and the way its runway lies (0, 0: none)
uniform vec2 runway;       // half its length and width
uniform float burnt;

// The caverns' mouths, left open: x, z and the way in (sim), and half the width and the height of the opening.
uniform int mouth_count = 0;
uniform vec4 mouths[14];
uniform vec2 mouth_sizes[14];

bool in_mouth(vec3 p) {
    for (int i = 0; i < mouth_count; i++) {
        vec2 d = vec2(p.x, -p.z) - mouths[i].xy;
        if (dot(d, d) > 16000.0) continue;
        float across = dot(d, vec2(mouths[i].w, -mouths[i].z)) / mouth_sizes[i].x, up = p.y / mouth_sizes[i].y;
        return across * across + up * up < 1.0;
    }
    return false;
}

// Godot z is sim -z; the height grid is in sim x, z.
float H(vec2 xz, float lod) {
    return textureLod(heights, (vec2(xz.x, -xz.y) + origin) / tile, lod).r;
}

// How much of a pixel (blur m wide) a rectangle covers.
float slab(vec2 p, vec2 at, vec2 size, float blur) {
    vec2 d = abs(p - at) - size, w = min(vec2(1.0), 2.0 * size / blur);
    vec2 c = 1.0 - smoothstep(vec2(-0.5 * blur), vec2(0.5 * blur), d);
    return c.x * c.y * w.x * w.y;
}

// The airfield's paving over the ground's colour. p: across it to the right, and along it (m from its middle).
vec3 paved(vec3 col, vec2 p, float blur, float fine, float grain, float snow) {
    const float RUN = -150.0, TAXI = -100.0;
    float L = runway.x, W = runway.y;
    vec3 asphalt = vec3(0.085, 0.09, 0.1) * (0.85 + 0.3 * grain), concrete = vec3(0.40, 0.395, 0.37) * (0.88 + 0.24 * fine);
    vec3 white = vec3(0.85), yellow = vec3(0.8, 0.6, 0.08);
    // Mown grass round it all, or snow rolled flat.
    vec3 lawn = mix(vec3(0.27, 0.34, 0.13), vec3(0.62, 0.65, 0.70), snow);
    col = mix(col, lawn * (0.94 + 0.12 * step(0.5, fract(p.y / 60.0))), 0.7 * slab(p, vec2(RUN + 45.0, 0.0), vec2(125.0, L + 60.0), 40.0));
    // Taxiway, its links to the runway, and the apron the hangars stand on.
    float taxi = slab(p, vec2(TAXI, 0.0), vec2(9.0, L - 8.0), blur);
    vec2 q = vec2(p.x, abs(p.y)); // links at both ends and either side of the middle
    taxi = max(taxi, max(slab(q, vec2(0.5 * (RUN + TAXI), L - 17.0), vec2(30.0, 9.0), blur), slab(q, vec2(0.5 * (RUN + TAXI), 200.0), vec2(30.0, 9.0), blur)));
    float apron = slab(p, vec2(-14.0, 0.0), vec2(82.0, 92.0), blur);
    col = mix(col, asphalt * 1.7, taxi);
    col = mix(col, concrete, apron);
    vec2 joint = abs(fract(p / 10.0) - 0.5) * 10.0;
    col *= 1.0 - 0.25 * apron * (1.0 - smoothstep(0.1, 0.1 + 0.5 * blur, 5.0 - max(joint.x, joint.y))) * clamp(1.0 - blur / 3.0, 0.0, 1.0);
    float lead = max(slab(p, vec2(TAXI, 0.0), vec2(0.3, L - 17.0), blur), max(slab(p, vec2(-50.0, 0.0), vec2(0.3, 70.0), blur), slab(vec2(p.x, abs(p.y)), vec2(-75.0, 70.0), vec2(25.0, 0.3), blur)));
    for (int i = -1; i <= 1; i++) lead = max(lead, slab(p, vec2(-19.0, 34.0 * float(i)), vec2(31.0, 0.3), blur));
    col = mix(col, yellow, lead);
    // The runway: edge lines, centre dashes, threshold bars, aiming points, and the rubber where they touch down.
    float strip = slab(p, vec2(RUN, 0.0), vec2(W, L), blur);
    float x = p.x - RUN, a = abs(x), end = L - abs(p.y);
    vec3 run = asphalt * (1.0 - 0.35 * slab(vec2(x, end), vec2(0.0, 260.0), vec2(8.0, 190.0), 30.0));
    float marks = slab(vec2(a, p.y), vec2(W - 1.5, 0.0), vec2(0.6, L - 3.0), blur);
    marks = max(marks, slab(vec2(x, abs(fract(p.y / 50.0) - 0.5) * 50.0), vec2(0.0), vec2(0.5, 15.0), blur) * step(60.0, end));
    for (int i = 0; i < 5; i++) marks = max(marks, slab(vec2(a, end), vec2(3.0 + 3.6 * float(i), 22.0), vec2(1.1, 16.0), blur));
    marks = max(marks, slab(vec2(a, end), vec2(9.0, 300.0), vec2(3.5, 24.0), blur));
    marks = max(marks, slab(vec2(a, end), vec2(9.0, 150.0), vec2(2.5, 11.0), blur));
    col = mix(col, mix(run, white, marks * (0.8 + 0.2 * grain)), strip);
    // Scorched ground round the buildings.
    float scorch = burnt * (1.0 - smoothstep(20.0, 105.0, length(p) + (fine - 0.5) * 90.0 + (grain - 0.5) * 30.0));
    return mix(col, vec3(0.035, 0.03, 0.028), 0.9 * scorch);
}

void vertex() {
    vec3 w = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
    float lod = max(0.0, log2(UV.x / cell));
    VERTEX.y = H(w.xz, lod);
    wpos = vec3(w.x, VERTEX.y, w.z);
}

void fragment() {
    if (wpos.y < 130.0 && in_mouth(wpos)) discard;
    vec2 xz = wpos.xz;
    float lod = max(0.0, log2(max(length(fwidth(xz)), 1e-3) / cell));
    float e = cell * exp2(lod);
    float hl = H(xz - vec2(e, 0.0), lod), hr = H(xz + vec2(e, 0.0), lod);
    float hd = H(xz - vec2(0.0, e), lod), hu = H(xz + vec2(0.0, e), lod);
    vec3 n = normalize(vec3(hl - hr, 2.0 * e, hd - hu));

    float h = wpos.y;
    float slope = 1.0 - n.y;
    float dist = length(wpos - CAMERA_POSITION_WORLD);
    float big = texture(detail, xz / 23000.0).r;
    float mid = texture(detail, xz / 3100.0).r;
    float fine = texture(detail, xz / 260.0).r;
    float grain = texture(detail, xz / 37.0).r;
    // Cliffs: seen from above a texture would smear down them, so it is laid on their face, in level bands.
    float cliff = smoothstep(0.4, 0.62, slope);
    if (cliff > 0.0) {
        float side = n.z * n.z / max(n.x * n.x + n.z * n.z, 1e-4);
        float f2 = mix(texture(detail, wpos.zy / 260.0).r, texture(detail, wpos.xy / 260.0).r, side);
        float g2 = mix(texture(detail, wpos.zy / 41.0).r, texture(detail, wpos.xy / 41.0).r, side);
        float bands = texture(detail, vec2((xz.x + xz.y) / 5200.0, (h + 30.0 * f2) / 210.0)).r;
        fine = mix(fine, clamp(0.45 * f2 + 0.55 * bands + 1.1 * (bands - 0.5), 0.0, 1.0), cliff);
        grain = mix(grain, g2, cliff);
    }

    vec3 grass = mix(vec3(0.20, 0.27, 0.11), vec3(0.31, 0.35, 0.15), mid);
    vec3 forest = mix(vec3(0.08, 0.14, 0.07), vec3(0.12, 0.18, 0.09), fine);
    vec3 dry = vec3(0.45, 0.42, 0.27);
    vec3 col = mix(grass, forest, smoothstep(0.48, 0.58, big * 0.7 + mid * 0.3 + (fine - 0.5) * 0.08));
    col = mix(col, dry, smoothstep(0.62, 0.7, mid) * (1.0 - smoothstep(0.42, 0.55, big)) * (1.0 - smoothstep(0.03, 0.08, slope)));
    vec3 rock = mix(vec3(0.33, 0.31, 0.29), vec3(0.50, 0.47, 0.42), fine);
    col = mix(col, rock, smoothstep(0.16, 0.3, slope + max(h - 1100.0, 0.0) / 1400.0 + (fine - 0.5) * 0.2 + (grain - 0.5) * 0.08));
    vec3 face = mix(vec3(0.13, 0.115, 0.105), vec3(0.47, 0.41, 0.34), clamp((fine - 0.5) * 1.9 + (grain - 0.5) * 0.7 + 0.5, 0.0, 1.0));
    col = mix(col, face, cliff);
    col = mix(col, vec3(0.74, 0.69, 0.53), 1.0 - smoothstep(3.0, 16.0, h + (fine - 0.5) * 10.0));
    float snow = smoothstep(2150.0, 2400.0, h + (mid - 0.5) * 300.0 + (fine - 0.5) * 200.0) * (1.0 - smoothstep(0.18, 0.3, slope + (fine - 0.5) * 0.25));
    snow *= smoothstep(0.45, 0.7, grain * 0.6 + fine * 0.7);
    col = mix(col, vec3(0.78, 0.8, 0.84), snow);
    col *= mix(1.0, 0.82 + 0.36 * grain, exp(-dist / 2500.0));

    if (field.zw != vec2(0.0)) {
        vec2 s = vec2(xz.x, -xz.y) - field.xy, p = vec2(dot(s, vec2(field.w, -field.z)), dot(s, field.zw));
        if (max(abs(p.x), abs(p.y)) < 900.0) col = paved(col, p, max(length(fwidth(xz)) * 0.7, 0.02), fine, grain, smoothstep(2050.0, 2300.0, h));
    }

    // Less sky reaches the bottom of a valley.
    float round_it = 0.25 * (H(xz + vec2(280.0, 0.0), 2.0) + H(xz - vec2(280.0, 0.0), 2.0) + H(xz + vec2(0.0, 280.0), 2.0) + H(xz - vec2(0.0, 280.0), 2.0));
    col *= 1.0 - 0.5 * clamp((round_it - max(h, 0.0)) / 500.0, 0.0, 1.0);

    ALBEDO = col;
    ROUGHNESS = mix(0.95, 0.55, snow);
    SPECULAR = 0.25;
    NORMAL = normalize((VIEW_MATRIX * vec4(n, 0.0)).xyz);
}
";

        // ------------------------------------------------------------------ sea

        private void BuildSea()
        {
            var mat = new ShaderMaterial { Shader = new Shader { Code = SeaShader } };
            mat.SetShaderParameter("waves", Noise(512, 0.02f, 4, true, 6f));
            _sea = new MeshInstance3D
            {
                Name = "Sea",
                Mesh = new PlaneMesh { Size = new Vector2(GridReach * 2.2f, GridReach * 2.2f) },
                MaterialOverride = mat,
                CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
            };
            AddChild(_sea);
        }

        private const string SeaShader = @"
shader_type spatial;
render_mode cull_back;
uniform sampler2D waves : hint_normal, filter_linear_mipmap_anisotropic, repeat_enable;
varying vec3 wpos;
void vertex() { wpos = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz; }
void fragment() {
    vec2 uv = wpos.xz / 420.0;
    float dist = length(wpos - CAMERA_POSITION_WORLD);
    vec3 a = texture(waves, uv + TIME * vec2(0.006, 0.004)).rgb;
    vec3 b = texture(waves, uv * 0.31 - TIME * vec2(0.002, 0.003)).rgb;
    NORMAL_MAP = normalize(mix(a, b, 0.5) * 2.0 - 1.0) * 0.5 + 0.5;
    NORMAL_MAP_DEPTH = mix(0.7, 0.15, smoothstep(2000.0, 20000.0, dist));
    ALBEDO = vec3(0.015, 0.06, 0.09);
    ROUGHNESS = mix(0.06, 0.2, smoothstep(2000.0, 25000.0, dist));
    SPECULAR = 0.6;
}
";

        // ------------------------------------------------------------------ clouds

        private const float CloudTile = 36000f;

        /// <summary>
        /// Fair-weather cumulus: clusters of soft, camera-facing puffs between <see cref="CloudBase"/> and
        /// <see cref="CloudTop"/>. Their positions repeat every <see cref="CloudTile"/> metres around the camera
        /// (done in the shader), so a few thousand puffs fill the sky in every direction.
        /// </summary>
        private void BuildClouds()
        {
            var rng = new RandomNumberGenerator { Seed = 99 };
            var puffs = new System.Collections.Generic.List<(Vector3 pos, float r, float seed)>();
            for (int c = 0; c < 260; c++)
            {
                var centre = new Vector3(rng.RandfRange(0, CloudTile), CloudBase, rng.RandfRange(0, CloudTile));
                float size = rng.RandfRange(300f, 1100f), tall = rng.RandfRange(0.3f, 1f), stretch = rng.RandfRange(0.45f, 1f);
                float turn = rng.Randf() * Mathf.Tau;
                int count = (int)(size / 28f);
                for (int i = 0; i < count; i++)
                {
                    float ang = rng.Randf() * Mathf.Tau, along = Mathf.Sqrt(rng.Randf());
                    // Big, overlapping puffs in the middle and top; smaller ones round the edges.
                    float r = rng.RandfRange(150f, 300f) * (1f - along * 0.5f) * Mathf.Lerp(0.6f, 1f, size / 1100f);
                    var off = new Vector3(Mathf.Cos(ang) * along * size, 0f, Mathf.Sin(ang) * along * size * stretch).Rotated(Vector3.Up, turn);
                    float height = (1f - along * along) * (CloudTop - CloudBase) * tall * rng.RandfRange(0.3f, 1f);
                    puffs.Add((centre + off + new Vector3(0, r * 0.3f + height, 0), r, rng.Randf()));
                }
            }

            var mm = new MultiMesh
            {
                TransformFormat = MultiMesh.TransformFormatEnum.Transform3D,
                UseCustomData = true,
                Mesh = new QuadMesh { Size = new Vector2(2f, 2f) },
                InstanceCount = puffs.Count,
            };
            for (int i = 0; i < puffs.Count; i++)
            {
                mm.SetInstanceTransform(i, new Transform3D(Basis.Identity, puffs[i].pos));
                mm.SetInstanceCustomData(i, new Color(puffs[i].r, puffs[i].seed, 0f, 0f));
            }
            mm.CustomAabb = new Aabb(new Vector3(-1e6f, 0f, -1e6f), new Vector3(2e6f, 6000f, 2e6f));

            var mat = new ShaderMaterial { Shader = new Shader { Code = CloudShader } };
            mat.SetShaderParameter("shape", Noise(256, 0.03f, 4, false));
            mat.SetShaderParameter("tile", CloudTile);
            mat.SetShaderParameter("sun_dir", SunDirection);
            mat.SetShaderParameter("base", CloudBase);
            mat.SetShaderParameter("top", CloudTop);
            var inst = _clouds = new MultiMeshInstance3D { Name = "Clouds", Multimesh = mm, MaterialOverride = mat, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off };
            AddChild(inst);
        }

        private const string CloudShader = @"
shader_type spatial;
render_mode unshaded, blend_mix, depth_draw_never, cull_disabled, shadows_disabled;

uniform sampler2D shape : filter_linear_mipmap, repeat_enable;
uniform float tile;
uniform vec3 sun_dir;
uniform float base;
uniform float top;
varying vec3 centre;
varying vec3 wpos;
varying float radius;
varying float seed;
varying float fade;

void vertex() {
    radius = INSTANCE_CUSTOM.x;
    seed = INSTANCE_CUSTOM.y;
    vec3 cam = CAMERA_POSITION_WORLD;
    vec3 c = MODEL_MATRIX[3].xyz;
    c.xz = cam.xz + mod(c.xz - cam.xz + tile * 0.5, tile) - tile * 0.5;
    centre = c;
    vec3 right = INV_VIEW_MATRIX[0].xyz, up = INV_VIEW_MATRIX[1].xyz;
    wpos = c + (right * VERTEX.x + up * VERTEX.y) * radius;
    float d = length(c - cam);
    fade = smoothstep(radius * 0.5, radius * 1.8, d) * (1.0 - smoothstep(tile * 0.36, tile * 0.5, length(c.xz - cam.xz)));
    POSITION = PROJECTION_MATRIX * VIEW_MATRIX * vec4(wpos, 1.0);
}

void fragment() {
    vec2 p = UV * 2.0 - 1.0;
    float r2 = dot(p, p);
    float n = texture(shape, UV * 0.6 + seed * 7.3).r;
    float n2 = texture(shape, UV * 1.7 - seed * 3.1).r;
    float body = clamp(1.0 - r2, 0.0, 1.0);
    float a = smoothstep(0.0, 0.6, body - (n - 0.5) * 0.8 - (n2 - 0.5) * 0.3) * smoothstep(1.0, 0.75, r2);
    // Flat bases: everything below the cloud base is cut away softly.
    a *= smoothstep(base - 10.0, base + 70.0, wpos.y) * fade;
    if (a < 0.004) discard;

    // Light: a sphere-ish normal, darker towards the cloud base, brighter rims towards the sun.
    vec3 vr = INV_VIEW_MATRIX[0].xyz, vu = INV_VIEW_MATRIX[1].xyz, vb = INV_VIEW_MATRIX[2].xyz;
    vec3 nrm = normalize(vr * p.x + vu * -p.y + vb * sqrt(max(1.0 - r2, 0.0)));
    float lit = clamp(dot(nrm, sun_dir) * 0.5 + 0.55, 0.0, 1.0);
    float y = clamp((wpos.y - base) / (top - base), 0.0, 1.0);
    vec3 shade = vec3(0.6, 0.65, 0.74);
    vec3 sun = vec3(1.05, 1.02, 0.97);
    vec3 col = mix(shade, sun, mix(0.35, 1.0, lit) * mix(0.45, 1.0, smoothstep(0.0, 0.6, y)));
    vec3 view = normalize(wpos - CAMERA_POSITION_WORLD);
    col += vec3(0.5, 0.45, 0.35) * pow(max(dot(view, sun_dir), 0.0), 10.0) * (1.0 - body) * 1.5;
    ALBEDO = col;
    ALPHA = a * 0.85;
}
";

        // ------------------------------------------------------------------ speed streaks

        private const float StreakBox = 260f;

        /// <summary>
        /// Faint specks of moisture fixed in the air around the camera, drawn stretched along the jet's motion. They are
        /// what makes speed visible high up, where the ground is too far away to rush past.
        /// </summary>
        private void BuildStreaks()
        {
            var rng = new RandomNumberGenerator { Seed = 5 };
            const int count = 420;
            var mm = new MultiMesh
            {
                TransformFormat = MultiMesh.TransformFormatEnum.Transform3D,
                Mesh = new QuadMesh { Size = new Vector2(1f, 1f) },
                InstanceCount = count,
            };
            for (int i = 0; i < count; i++)
                mm.SetInstanceTransform(i, new Transform3D(Basis.Identity,
                    new Vector3(rng.RandfRange(0, StreakBox), rng.RandfRange(0, StreakBox), rng.RandfRange(0, StreakBox))));
            mm.CustomAabb = new Aabb(new Vector3(-1e6f, -1e5f, -1e6f), new Vector3(2e6f, 2e5f, 2e6f));
            _streakMaterial = new ShaderMaterial { Shader = new Shader { Code = StreakShader } };
            _streakMaterial.SetShaderParameter("box", StreakBox);
            AddChild(new MultiMeshInstance3D { Name = "Streaks", Multimesh = mm, MaterialOverride = _streakMaterial, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off });
        }

        private const string StreakShader = @"
shader_type spatial;
render_mode unshaded, blend_add, depth_draw_never, cull_disabled, shadows_disabled, fog_disabled;
uniform float box;
uniform vec3 air;
varying float alpha;
void vertex() {
    vec3 cam = CAMERA_POSITION_WORLD;
    vec3 c = MODEL_MATRIX[3].xyz;
    c = cam + mod(c - cam + box * 0.5, box) - box * 0.5;
    float speed = length(air);
    vec3 dir = speed > 1.0 ? air / speed : vec3(0.0, 0.0, -1.0);
    vec3 side = normalize(cross(dir, c - cam + vec3(0.0, 0.001, 0.0)));
    float len = clamp(speed * 0.018, 0.3, 7.0);
    vec3 w = c + dir * VERTEX.y * len + side * VERTEX.x * 0.05;
    float d = length(c - cam);
    alpha = smoothstep(130.0, 250.0, speed) * smoothstep(4.0, 12.0, d) * (1.0 - smoothstep(40.0, 110.0, d)) * 0.3;
    POSITION = PROJECTION_MATRIX * VIEW_MATRIX * vec4(w, 1.0);
}
void fragment() {
    float edge = 1.0 - abs(UV.x * 2.0 - 1.0);
    float tail = sin(UV.y * 3.14159);
    ALBEDO = vec3(0.9, 0.95, 1.0) * edge * tail * alpha;
}
";
    }
}
