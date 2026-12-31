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
        public static readonly Vector3 SunDirection = new Vector3(-0.50f, 0.52f, -0.69f).Normalized(); // towards the sun

        private MeshInstance3D _ground;
        private ShaderMaterial _streakMaterial, _groundMaterial;
        private readonly System.Collections.Generic.List<ShaderMaterial> _land = new System.Collections.Generic.List<ShaderMaterial>(); // the ground's and the trees'

        public const float CloudBase = 2300f, CloudTop = 3300f;

        public override void _Ready()
        {
            BuildSky();
            BuildGround();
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
            var maps = Maps(terrain);
            Set("heights", maps.Heights);
            Set("slopes", maps.Slopes);
            Set("land", maps.Land);
            Set("river", maps.River);
            Set("river_at", maps.River == null ? Vector4.Zero : new Vector4(maps.RiverAt.Position.X, maps.RiverAt.Position.Y, maps.RiverAt.Size.X, maps.RiverAt.Size.Y) * Terrain.Cell);
            // Half a cell on: a texture's samples sit in the middle of its texels, the height grid's on whole cells.
            Set("origin", new Vector2(terrain.OriginI + 0.5f, terrain.OriginJ + 0.5f) * Terrain.Cell);
            Set("field", field == null ? Vector4.Zero : new Vector4(field.Position.X, field.Position.Z, Mathf.Sin(field.Heading), Mathf.Cos(field.Heading)));
            BurnField(0f);
        }

        private void Set(string name, Variant value) { foreach (var m in _land) m.SetShaderParameter(name, value); }

        private sealed record MapTextures(ImageTexture Heights, ImageTexture Slopes, ImageTexture Land, ImageTexture River, Rect2I RiverAt);

        /// <summary>Each map on the graphics card, made the first time it is shown.</summary>
        private static readonly System.Collections.Generic.Dictionary<float[], MapTextures> _maps = new System.Collections.Generic.Dictionary<float[], MapTextures>();

        private static MapTextures Maps(Terrain terrain)
        {
            if (_maps.TryGetValue(terrain.Heights, out var made)) return made;
            var bytes = new byte[Terrain.Size * Terrain.Size * 4];
            System.Buffer.BlockCopy(terrain.Heights, 0, bytes, 0, bytes.Length);
            var img = Image.CreateFromData(Terrain.Size, Terrain.Size, false, Image.Format.Rf, bytes);
            img.GenerateMipmaps();
            var clock = System.Diagnostics.Stopwatch.StartNew();
            var maps = new GroundMaps(terrain, SunDirection);
            GD.Print($"[ground] maps in {clock.ElapsedMilliseconds} ms");
            return _maps[terrain.Heights] = new MapTextures(ImageTexture.CreateFromImage(img), ImageTexture.CreateFromImage(maps.Slopes), ImageTexture.CreateFromImage(maps.Land),
                maps.River == null ? null : ImageTexture.CreateFromImage(maps.River), maps.RiverAt);
        }

        /// <summary>How scorched the ground round the airfield's buildings is, 0 to 1.</summary>
        public void BurnField(float burnt) => _groundMaterial.SetShaderParameter("burnt", burnt);

        /// <summary>Call every frame after the camera has moved. <paramref name="air"/> is the jet's velocity (m/s).</summary>
        public void Follow(Camera3D cam, Vector3 air)
        {
            Vector3 p = cam.GlobalPosition;
            Set("eye", p);
            Set("haze", Env.FogEnabled ? 1f : 0f);
            _streakMaterial.SetShaderParameter("air", air);
        }

        // ------------------------------------------------------------------ sky and light

        private void BuildSky()
        {
            var sky = new ShaderMaterial { Shader = new Shader { Code = GroundShader.Sky } };
            sky.SetShaderParameter("sun_dir", SunDirection);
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
                AdjustmentSaturation = 1.2f,
                AdjustmentContrast = 1.14f,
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

        private const int Rings = 7;
        private const int RingCells = 128;    // squares from the middle of a ring to its edge
        private const float FinestCell = 12.5f; // m
        private const float GridReach = RingCells * FinestCell * (1 << (Rings - 1)); // 102 km: past the haze

        /// <summary>
        /// Seven rings of squares round the camera, each twice as coarse as the one inside it. The corners stay put over the land
        /// (the vertex shader moves the rings by whole squares), so the ground doesn't shimmer as the camera flies over it.
        /// </summary>
        private void BuildGround()
        {
            Terrain ??= new Terrain();
            const int n = RingCells * 2 + 1;
            var verts = new System.Collections.Generic.List<Vector3>();
            var uvs = new System.Collections.Generic.List<Vector2>();
            var idx = new System.Collections.Generic.List<int>();
            for (int ring = 0; ring < Rings; ring++)
            {
                float cell = FinestCell * (1 << ring);
                int hole = ring == 0 ? 0 : RingCells / 2 - 4, first = verts.Count; // overlaps the ring inside by a little
                for (int j = -RingCells; j <= RingCells; j++)
                for (int i = -RingCells; i <= RingCells; i++) { verts.Add(new Vector3(i * cell, 0f, j * cell)); uvs.Add(new Vector2(cell, 0f)); }
                for (int j = -RingCells; j < RingCells; j++)
                for (int i = -RingCells; i < RingCells; i++)
                {
                    if (i >= -hole && i < hole && j >= -hole && j < hole) continue;
                    int v0 = first + (j + RingCells) * n + i + RingCells, v1 = v0 + 1, v2 = v0 + n, v3 = v2 + 1;
                    // Godot's front faces wind clockwise seen from outside (here: from above).
                    idx.AddRange(new[] { v0, v1, v2, v1, v3, v2 });
                }
            }
            var arrays = new Godot.Collections.Array();
            arrays.Resize((int)Mesh.ArrayType.Max);
            arrays[(int)Mesh.ArrayType.Vertex] = verts.ToArray();
            arrays[(int)Mesh.ArrayType.TexUV] = uvs.ToArray();
            arrays[(int)Mesh.ArrayType.Index] = idx.ToArray();
            var mesh = new ArrayMesh();
            mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, arrays);
            mesh.CustomAabb = new Aabb(new Vector3(-1e6f, -500f, -1e6f), new Vector3(2e6f, 6000f, 2e6f));

            var mat = new ShaderMaterial { Shader = new Shader { Code = GroundShader.Ground } };
            mat.SetShaderParameter("ring", (float)RingCells);
            mat.SetShaderParameter("runway", new Vector2(AirfieldDef.RunwayLength, AirfieldDef.RunwayWidth) / 2f);
            mat.SetShaderParameter("waves", Noise(512, 0.02f, 4, true, 6f));
            foreach (string name in new[] { "rock", "forest", "open", "scree" }) mat.SetShaderParameter(name + "_map", GD.Load<Texture2D>($"res://game/textures/{name}.png"));
            _groundMaterial = mat;
            _land.Add(mat);
            _ground = new MeshInstance3D { Name = "Ground", Mesh = mesh, MaterialOverride = mat, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off };
            AddChild(_ground);
            Trees(9f, 0f, 650f, 6, 3);
            Trees(17f, 640f, 2100f, 4, 1);

            Set("tile", Terrain.Tile);
            Set("cell", Terrain.Cell);
            Set("sun_dir", SunDirection);
            Set("cloud_tile", CloudTile);
            Set("cloud_base", CloudBase);
            Set("detail", Noise(512, 0.012f, 3, false));
            Show(Terrain);
        }

        /// <summary>Firs between two distances from the camera, one to a square of <paramref name="spacing"/> m where there is forest: a few cones on top of each other.</summary>
        private void Trees(float spacing, float from, float to, int sides, int cones)
        {
            var v = new System.Collections.Generic.List<Vector3>();
            var n = new System.Collections.Generic.List<Vector3>();
            for (int c = 0; c < cones; c++)
            {
                float foot = 0.06f + 0.62f * c / cones, tip = c == cones - 1 ? 1f : foot + 0.95f / cones + 0.12f, r = 0.5f * (1f - 0.72f * c / cones);
                for (int s = 0; s < sides; s++)
                {
                    Vector3 Out(float at) => new Vector3(Mathf.Cos(at * Mathf.Tau / sides + c), 0f, Mathf.Sin(at * Mathf.Tau / sides + c));
                    Vector3 a = Out(s), b = Out(s + 1), up = Vector3.Up * 0.55f;
                    v.Add(a * r + Vector3.Up * foot); v.Add(b * r + Vector3.Up * foot); v.Add(Vector3.Up * tip);
                    n.Add((a + up).Normalized()); n.Add((b + up).Normalized()); n.Add((a + b + Vector3.Up * 2f).Normalized());
                }
            }
            var arrays = new Godot.Collections.Array();
            arrays.Resize((int)Mesh.ArrayType.Max);
            arrays[(int)Mesh.ArrayType.Vertex] = v.ToArray();
            arrays[(int)Mesh.ArrayType.Normal] = n.ToArray();
            var mesh = new ArrayMesh();
            mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, arrays);

            int half = Mathf.CeilToInt(to / spacing);
            var spots = new System.Collections.Generic.List<Vector3>();
            for (int j = -half; j <= half; j++)
            for (int i = -half; i <= half; i++)
            {
                float d = new Vector2(i, j).Length() * spacing;
                if (d < to + spacing && d > from - 2f * spacing) spots.Add(new Vector3(i, 0f, j));
            }
            var mm = new MultiMesh { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, Mesh = mesh, InstanceCount = spots.Count, CustomAabb = new Aabb(new Vector3(-1e6f, -1000f, -1e6f), new Vector3(2e6f, 7000f, 2e6f)) };
            for (int i = 0; i < spots.Count; i++) mm.SetInstanceTransform(i, new Transform3D(Basis.Identity, spots[i]));
            var mat = new ShaderMaterial { Shader = new Shader { Code = GroundShader.Trees } };
            mat.SetShaderParameter("spacing", spacing);
            mat.SetShaderParameter("from", from);
            mat.SetShaderParameter("to", to);
            _land.Add(mat);
            AddChild(new MultiMeshInstance3D { Name = "Trees", Multimesh = mm, MaterialOverride = mat, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off });
        }

        private static NoiseTexture2D Noise(int size, float frequency, int octaves, bool normal, float bump = 4f) => new NoiseTexture2D
        {
            Width = size, Height = size, Seamless = true, GenerateMipmaps = true, AsNormalMap = normal, BumpStrength = bump,
            Noise = new FastNoiseLite { Frequency = frequency, FractalOctaves = octaves, NoiseType = FastNoiseLite.NoiseTypeEnum.SimplexSmooth },
        };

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

            Set("cloud_shade", CloudShadows(puffs));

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

        /// <summary>Where the clouds stop the sun, seen along its rays: one <see cref="CloudTile"/> square at the height of their bases.</summary>
        private static ImageTexture CloudShadows(System.Collections.Generic.List<(Vector3 pos, float r, float seed)> puffs)
        {
            const int n = 512;
            const float cell = CloudTile / n;
            var clear = new float[n * n];
            System.Array.Fill(clear, 1f);
            foreach (var (pos, r, _) in puffs)
            {
                Vector3 at = (pos - SunDirection * ((pos.Y - CloudBase) / SunDirection.Y)) / cell;
                float wide = r / cell * 1.1f;
                for (int j = Mathf.FloorToInt(at.Z - wide); j <= at.Z + wide; j++)
                for (int i = Mathf.FloorToInt(at.X - wide); i <= at.X + wide; i++)
                {
                    float d = ((i - at.X) * (i - at.X) + (j - at.Z) * (j - at.Z)) / (wide * wide);
                    if (d < 1f) clear[(j & (n - 1)) * n + (i & (n - 1))] *= 1f - 0.75f * (1f - d);
                }
            }
            var img = Image.CreateFromData(n, n, false, Image.Format.L8, System.Array.ConvertAll(clear, c => (byte)(255f * (1f - c))));
            img.GenerateMipmaps();
            return ImageTexture.CreateFromImage(img);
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
