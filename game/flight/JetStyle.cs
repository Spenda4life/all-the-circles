using AllTheCircles.Sim;
using Godot;

namespace AllTheCircles.Game
{
    /// <summary>
    /// How the jets are dressed (option D of the jet-looks review): painted skin with panel lines, camouflage, wear and
    /// team roundels, a canopy with pilots, wingtip missiles, and the burner effects. All built in code; no art assets.
    /// <c>--jetstyle=classic</c> draws the plain look from before (lighter on slow machines).
    /// </summary>
    public static class JetStyle
    {
        public static string Name = "fx";
        public static bool Detail => Name != "classic";
        public static bool Fx => Name != "classic";

        public static void ReadArgs()
        {
            foreach (string a in OS.GetCmdlineUserArgs())
                if (a.StartsWith("--jetstyle=")) Name = a.Substring(11);
        }

        /// <summary>
        /// A canopy built to the jet: raked windscreen, highest a third of the way back, a long tail fairing into the spine.
        /// Its lower half is buried in the fuselage. Frame bows at <paramref name="bows"/> (fractions of the length), a seat
        /// and pilot at each of <paramref name="seats"/> (z), a dark cockpit tub under the glass.
        /// </summary>
        public static void Canopy(Node3D jet, float z0, float z1, float baseY, float peakY, float halfWidth, Color tint, float[] bows, float[] seats)
        {
            float h = peakY - baseY, len = z1 - z0;
            float F(float t) => t < 0.33f ? Mathf.Pow(Mathf.Sin(Mathf.Clamp(t / 0.33f, 0f, 1f) * Mathf.Pi / 2f), 0.75f) : 1f - Mathf.Pow((t - 0.33f) / 0.67f, 2.2f);
            (float, float, float, float, Color) Ring(float t, float grow, float drop)
            {
                float f = Mathf.Max(F(t), 0.02f);
                return (z0 + len * t, halfWidth * Mathf.Pow(f, 0.3f) * grow + 0.005f, h * f * grow + 0.005f, baseY - drop, Colors.White);
            }
            var dark = new StandardMaterial3D { AlbedoColor = new Color(0.06f, 0.06f, 0.065f), Roughness = 0.85f };
            var tub = new MeshBuilder();
            // Only as high as the sill plus a little: the instrument coaming and the cockpit walls, not a lid under the glass.
            tub.Loft(24, 20, t => { var (z, rx, _, _, c) = Ring(0.1f + 0.8f * t, 0.88f, 0f); return (z, rx, 0.16f, baseY - 0.02f, c); });
            jet.AddChild(new MeshInstance3D { Mesh = tub.Build(), MaterialOverride = dark });

            foreach (float sz in seats) Pilot(jet, new Vector3(0f, baseY + h * 0.55f, sz + 0.08f), true);

            var glassMesh = new MeshBuilder();
            glassMesh.Loft(40, 32, t => Ring(t, 1f, 0f));
            jet.AddChild(new MeshInstance3D { Mesh = glassMesh.Build(), MaterialOverride = Glass(tint), CastShadow = GeometryInstance3D.ShadowCastingSetting.Off });

            var frame = new StandardMaterial3D { AlbedoColor = new Color(0.1f, 0.1f, 0.11f), Roughness = 0.5f, Metallic = 0.3f };
            foreach (float b in bows)
            {
                var bow = new MeshBuilder();
                bow.Loft(2, 32, t => Ring(b - 0.012f + 0.024f * t, 1.025f, 0f));
                jet.AddChild(new MeshInstance3D { Mesh = bow.Build(), MaterialOverride = frame });
            }
            // The sill: a dark rail along each side where the glass meets the fuselage.
            var sill = new MeshBuilder();
            sill.Loft(24, 16, t => { var (z, rx, _, cy, c) = Ring(0.1f + 0.9f * t, 1.04f, 0f); return (z, rx, 0.045f, cy + 0.02f, c); });
            jet.AddChild(new MeshInstance3D { Mesh = sill.Build(), MaterialOverride = frame });
        }

        public static Material Glass(Color tint)
        {
            var glass = new ShaderMaterial { Shader = new Shader { Code = GlassShader } };
            glass.SetShaderParameter("tint", tint);
            return glass;
        }

        /// <summary>A pilot's helmet and visor at <paramref name="head"/>, on a seat, or in front of one the jet already has.</summary>
        public static void Pilot(Node3D jet, Vector3 head, bool withSeat)
        {
            var suit = new StandardMaterial3D { AlbedoColor = withSeat ? new Color(0.09f, 0.09f, 0.1f) : new Color(0.13f, 0.15f, 0.1f), Roughness = 0.8f };
            var helmet = new StandardMaterial3D { AlbedoColor = new Color(0.55f, 0.57f, 0.5f), Roughness = 0.45f };
            var visor = new StandardMaterial3D { AlbedoColor = new Color(0.25f, 0.16f, 0.03f), Metallic = 0.9f, Roughness = 0.1f };
            if (withSeat) jet.AddChild(new MeshInstance3D { Mesh = new BoxMesh { Size = new Vector3(0.5f, 0.8f, 0.16f) }, MaterialOverride = suit, Position = head + new Vector3(0f, -0.22f, 0.22f), RotationDegrees = new Vector3(-18f, 0f, 0f) });
            else jet.AddChild(new MeshInstance3D { Mesh = new SphereMesh { Radius = 0.22f, Height = 0.7f }, MaterialOverride = suit, Position = head + new Vector3(0f, -0.42f, 0.03f), Scale = new Vector3(1f, 1f, 0.7f) });
            jet.AddChild(new MeshInstance3D { Mesh = new SphereMesh { Radius = 0.15f, Height = 0.32f }, MaterialOverride = helmet, Position = head });
            jet.AddChild(new MeshInstance3D { Mesh = new SphereMesh { Radius = 0.152f, Height = 0.2f }, MaterialOverride = visor, Position = head + new Vector3(0f, -0.02f, -0.05f), Scale = new Vector3(0.95f, 0.8f, 1f) });
        }

        /// <summary>The skin material for every painted part of one jet.</summary>
        public static Material Skin(JetLook look, Color tint)
        {
            Color team = tint.A > 0f ? tint : new Color(0.45f, 0.48f, 0.52f);
            bool hornet = look == JetLook.SuperHornet;
            var s = new ShaderMaterial { Shader = new Shader { Code = DetailShader } };
            s.SetShaderParameter("team", team);
            bool mirage = look == JetLook.Mirage2000;
            s.SetShaderParameter("camo", hornet ? 0f : 1f);
            s.SetShaderParameter("roundel", hornet ? new Vector3(4.3f, 0f, 1.6f) : mirage ? new Vector3(2.3f, 0f, 3.3f) : new Vector3(3.0f, 0f, 1.5f));
            s.SetShaderParameter("roundel_r", hornet ? 0.62f : mirage ? 0.55f : 0.5f);
            s.SetShaderParameter("glare", hornet ? new Vector3(-7.4f, -5.6f, 0.34f) : mirage ? new Vector3(-5.6f, -4.4f, 0.3f) : new Vector3(-7.4f, -6.0f, 0.3f));
            s.SetShaderParameter("tail_z", hornet ? 8.75f : mirage ? 6.95f : 7.35f);
            if (look == JetLook.F16Model || look == JetLook.SuperHornetModel)
            {
                bool f18 = look == JetLook.SuperHornetModel;
                s.SetShaderParameter("camo", f18 ? 0f : 1f);
                s.SetShaderParameter("roundel", f18 ? new Vector3(4.0f, 0f, 2.55f) : new Vector3(3.1f, 0f, 1.75f));
                s.SetShaderParameter("roundel_r", f18 ? 0.55f : 0.5f);
                s.SetShaderParameter("glare", f18 ? new Vector3(-7.2f, -5.75f, 0.24f) : new Vector3(-6.5f, -5.1f, 0.24f));
                s.SetShaderParameter("tail_z", f18 ? 8.2f : 7.1f);
            }
            return s;
        }

        /// <summary>A short-range missile on a wingtip rail (a body, a seeker dome, four fins front and back).</summary>
        public static void Missile(Node3D jet, Vector3 rail, float length)
        {
            var body = new StandardMaterial3D { AlbedoColor = new Color(0.6f, 0.62f, 0.63f), Roughness = 0.4f, Metallic = 0.1f };
            var dome = new StandardMaterial3D { AlbedoColor = new Color(0.12f, 0.11f, 0.1f), Roughness = 0.05f, Metallic = 0.5f };
            var band = new StandardMaterial3D { AlbedoColor = new Color(0.55f, 0.4f, 0.05f), Roughness = 0.5f };
            var m = new Node3D { Position = rail + new Vector3(0f, -0.13f, 0f) };
            jet.AddChild(m);
            m.AddChild(new MeshInstance3D { Mesh = new CylinderMesh { TopRadius = 0.064f, BottomRadius = 0.064f, Height = length, RadialSegments = 14 }, MaterialOverride = body, RotationDegrees = new Vector3(90f, 0f, 0f) });
            m.AddChild(new MeshInstance3D { Mesh = new SphereMesh { Radius = 0.064f, Height = 0.128f }, MaterialOverride = dome, Position = new Vector3(0f, 0f, -length * 0.5f) });
            m.AddChild(new MeshInstance3D { Mesh = new CylinderMesh { TopRadius = 0.066f, BottomRadius = 0.066f, Height = 0.12f, RadialSegments = 14 }, MaterialOverride = band, RotationDegrees = new Vector3(90f, 0f, 0f), Position = new Vector3(0f, 0f, -length * 0.3f) });
            foreach (float z in new[] { -length * 0.36f, length * 0.42f })
                for (int k = 0; k < 4; k++)
                {
                    float big = z > 0f ? 1f : 0.65f;
                    var fin = new MeshInstance3D { Mesh = new BoxMesh { Size = new Vector3(0.3f * big, 0.008f, 0.22f * big) }, MaterialOverride = body, Position = new Vector3(0f, 0f, z) };
                    fin.RotationDegrees = new Vector3(0f, 0f, 45f + 90f * k);
                    m.AddChild(fin);
                }
        }

        /// <summary>Shock diamonds: bright discs inside the burner plume, standing still relative to the nozzle.</summary>
        public static Node3D Diamonds(float radius, out ShaderMaterial mat)
        {
            mat = new ShaderMaterial { Shader = new Shader { Code = DiamondShader } };
            var n = new Node3D();
            for (int i = 0; i < 5; i++)
            {
                float r = radius * (0.62f - i * 0.07f);
                n.AddChild(new MeshInstance3D
                {
                    Mesh = new SphereMesh { Radius = r, Height = r * 1.5f, RadialSegments = 16, Rings = 8 },
                    MaterialOverride = mat, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
                    Position = new Vector3(0f, 0f, 0.55f + i * 0.85f),
                    Scale = new Vector3(1f, 1f, 1.1f),
                });
            }
            return n;
        }

        /// <summary>A shimmer of hot air behind the nozzle: refracts what's behind it.</summary>
        public static MeshInstance3D Haze(float radius, out ShaderMaterial mat)
        {
            mat = new ShaderMaterial { Shader = new Shader { Code = HazeShader } };
            return new MeshInstance3D
            {
                Mesh = new CylinderMesh { TopRadius = radius * 1.1f, BottomRadius = radius * 2.6f, Height = 9f, RadialSegments = 20, CapTop = false, CapBottom = false },
                MaterialOverride = mat, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
                RotationDegrees = new Vector3(90f, 0f, 0f), Position = new Vector3(0f, 0f, 4.6f),
            };
        }

        public static Material Nozzle(Color metal)
        {
            if (!Detail) return new StandardMaterial3D { AlbedoColor = metal, Metallic = 0.8f, Roughness = 0.35f, CullMode = BaseMaterial3D.CullModeEnum.Disabled };
            return new ShaderMaterial { Shader = new Shader { Code = NozzleShader } };
        }

        // ------------------------------------------------------------------ shaders

        private const string Noise = @"
float hash3(vec3 p) { p = fract(p * 0.3183099 + 0.1); p *= 17.0; return fract(p.x * p.y * p.z * (p.x + p.y + p.z)); }
float vnoise(vec3 x) {
    vec3 i = floor(x); vec3 f = fract(x); f = f * f * (3.0 - 2.0 * f);
    return mix(mix(mix(hash3(i), hash3(i + vec3(1,0,0)), f.x), mix(hash3(i + vec3(0,1,0)), hash3(i + vec3(1,1,0)), f.x), f.y),
               mix(mix(hash3(i + vec3(0,0,1)), hash3(i + vec3(1,0,1)), f.x), mix(hash3(i + vec3(0,1,1)), hash3(i + vec3(1,1,1)), f.x), f.y), f.z);
}
float fbm(vec3 p) { float a = 0.5, s = 0.0; for (int i = 0; i < 4; i++) { s += a * vnoise(p); p *= 2.03; a *= 0.5; } return s; }
float aline(float c, float spacing, float w) {
    float f = abs(fract(c / spacing + 0.5) - 0.5) * spacing;
    float fw = max(fwidth(c), 1e-5);
    return (1.0 - smoothstep(w, w + fw * 1.5, f)) * (1.0 - smoothstep(0.015, 0.05, fw));
}
";

        // Jet-space position and normal come in through jet_inv (set every frame), so hinged surfaces line up with the rest.
        private const string DetailShader = @"
shader_type spatial;
uniform vec3 team : source_color;
uniform float camo = 1.0;
uniform vec3 roundel = vec3(3.0, 0.0, 1.5);
uniform float roundel_r = 0.5;
uniform vec3 glare = vec3(-6.2, -4.9, 0.3);
uniform float tail_z = 7.35;
uniform mat4 jet_inv;
varying vec3 jp;
varying vec3 jn;
" + Noise + @"
void vertex() {
    vec4 w = MODEL_MATRIX * vec4(VERTEX, 1.0);
    jp = (jet_inv * w).xyz;
    jn = normalize(mat3(jet_inv) * (mat3(MODEL_MATRIX) * NORMAL));
}
void fragment() {
    vec3 base = COLOR.rgb;
    vec3 n = normalize(jn);
    float sat = max(base.r, max(base.g, base.b)) - min(base.r, min(base.g, base.b));
    float lum = dot(base, vec3(0.333));
    float painted = (1.0 - smoothstep(0.06, 0.12, sat)) * smoothstep(0.22, 0.3, lum);
    float metal = 1.0 - smoothstep(0.18, 0.24, lum);

    // Two-tone grey camouflage over the top and sides, lighter belly.
    float bl = fbm(jp * vec3(0.28, 0.5, 0.22) + vec3(4.0, 1.0, 2.0));
    float top = smoothstep(-0.5, 0.2, n.y);
    base = mix(base, base * vec3(0.7, 0.72, 0.76), smoothstep(0.5, 0.53, bl) * painted * camo * top);
    base *= mix(1.0, 1.12, smoothstep(-0.2, -0.7, n.y) * painted);
    // Anti-glare panel ahead of the windscreen.
    float ag = step(glare.x, jp.z) * step(jp.z, glare.y) * step(abs(jp.x), glare.z) * step(0.45, n.y);
    base = mix(base, vec3(0.08, 0.085, 0.09), ag);
    // Team roundel on the top of each wing (fictional: ring, light field, team dot).
    float d = length(vec2(abs(jp.x) - roundel.x, jp.z - roundel.z)) / roundel_r;
    float onwing = step(0.55, n.y) * step(abs(jp.y), 0.5);
    vec3 rc = d < 0.36 ? team * 0.8 : d < 0.82 ? vec3(0.62, 0.64, 0.66) : team * 0.65;
    base = mix(base, rc, step(d, 1.0) * onwing);

    // Wear and grime: low-frequency patchiness, soot toward the exhaust.
    float g = fbm(jp * 2.2);
    float streak = fbm(vec3(jp.x * 6.0, jp.y * 6.0, jp.z * 0.4));
    base *= 0.9 + 0.16 * g;
    base *= 1.0 - (0.18 * streak + 0.25) * smoothstep(tail_z - 3.0, tail_z, jp.z) * painted;

    // Panel lines: staggered frames along the body, a few spanwise lines on the wings, a rivet row beside each frame.
    float stagger = floor(jp.x * 0.9) * 0.37;
    float frame = aline(jp.z + stagger, 1.45, 0.005);
    float span = aline(jp.x, 1.1, 0.005) * step(0.6, abs(n.y)) * step(1.3, abs(jp.x));
    float keep = step(0.3, hash3(floor(vec3(jp.x * 0.9, jp.y * 1.5, (jp.z + stagger) / 1.45))));
    float pl = max(frame * keep, span);
    float rv = aline(jp.z + stagger + 0.05, 1.45, 0.003) * aline(jp.x + jp.y, 0.07, 0.01) * keep;
    float on = mix(1.0, 0.5, step(0.12, sat));
    base *= 1.0 - (0.32 * pl + 0.18 * rv) * on;

    ALBEDO = base;
    ROUGHNESS = mix(0.38, 0.72, g) + 0.25 * pl - 0.1 * metal;
    METALLIC = mix(0.04, 0.75, metal);
    SPECULAR = 0.5;
    // A touch of sky in the paint at grazing angles (satin finish).
    RIM = 0.15; RIM_TINT = 0.6;
}
";

        private const string NozzleShader = @"
shader_type spatial;
render_mode cull_disabled;
void fragment() {
    float petal = abs(fract(UV.x * 15.0) - 0.5);
    float seam = smoothstep(0.03, 0.06, petal);
    float heat = smoothstep(0.6, 1.0, UV.y);
    vec3 steel = mix(vec3(0.16, 0.15, 0.14), vec3(0.32, 0.24, 0.2), heat);
    ALBEDO = steel * (0.55 + 0.45 * seam);
    METALLIC = 0.85;
    ROUGHNESS = mix(0.55, 0.3, seam);
}
";

        private const string GlassShader = @"
shader_type spatial;
render_mode blend_mix, depth_draw_always, cull_back, specular_schlick_ggx;
uniform vec3 tint : source_color;
void fragment() {
    float f = pow(1.0 - clamp(dot(NORMAL, VIEW), 0.0, 1.0), 3.0);
    ALBEDO = tint * 0.35 + vec3(0.02, 0.025, 0.03);
    METALLIC = 0.0;
    ROUGHNESS = 0.03;
    SPECULAR = 1.0;
    ALPHA = mix(0.4, 0.97, f);
}
";

        private const string DiamondShader = @"
shader_type spatial;
render_mode unshaded, blend_add, depth_draw_never, cull_back, shadows_disabled;
uniform float heat = 0.0;
void fragment() {
    float f = pow(clamp(dot(NORMAL, VIEW), 0.0, 1.0), 2.0);
    ALBEDO = vec3(2.2, 1.6, 1.2) * f * heat;
}
";

        private const string HazeShader = @"
shader_type spatial;
render_mode unshaded, blend_mix, depth_draw_never, cull_disabled, shadows_disabled;
uniform sampler2D screen : hint_screen_texture, filter_linear_mipmap;
uniform float amount = 0.0;
void fragment() {
    float t = UV.y;                    // 1 at the nozzle end
    float face = pow(abs(dot(NORMAL, VIEW)), 1.5);
    vec2 wob = vec2(sin(UV.x * 40.0 + TIME * 25.0 + UV.y * 30.0), cos(UV.x * 33.0 - TIME * 31.0 + UV.y * 21.0));
    float k = amount * face * smoothstep(0.0, 0.7, t) * 0.006;
    ALBEDO = textureLod(screen, SCREEN_UV + wob * k, 0.0).rgb;
    ALPHA = smoothstep(0.0, 0.3, t) * step(0.001, amount);
}
";

        /// <summary>The burner flame for the effects sample: a hotter, longer core with scrolling turbulence.</summary>
        public const string FxFlameShader = @"
shader_type spatial;
render_mode unshaded, blend_add, depth_draw_never, cull_disabled, shadows_disabled;
uniform float heat = 1.0;
uniform float flicker = 0.0;
" + Noise + @"
void fragment() {
    float t = 1.0 - UV.y;
    float rim = pow(abs(dot(NORMAL, VIEW)), 1.1);
    float turb = fbm(vec3(UV.x * 6.0, t * 5.0 - flicker * 0.35, flicker * 0.05));
    vec3 core = mix(vec3(1.0, 1.05, 1.8), vec3(2.8, 1.35, 0.45), smoothstep(0.0, 0.3, t));
    vec3 col = mix(core, vec3(1.4, 0.38, 0.08), smoothstep(0.3, 1.0, t));
    float a = (1.0 - smoothstep(0.45, 1.0, t + (turb - 0.5) * 0.35)) * rim * heat * (0.75 + 0.5 * turb);
    ALBEDO = col * a * 1.8;
}
";
    }
}
