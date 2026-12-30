using System.Collections.Generic;
using AllTheCircles.Sim.Flight;
using Godot;
using NVec2 = System.Numerics.Vector2;

namespace AllTheCircles.Game
{
    /// <summary>
    /// What the height grid can't draw of the map's gorges: the inside of each cavern, and the waterfalls down the cliffs with
    /// the mist at their feet. Looks only: what you hit is in sim/flight/Gorges.cs. Everything is placed on the map's own
    /// metres, and <see cref="Show"/> moves it to where the match's map lies.
    /// </summary>
    public partial class GorgeView : Node3D
    {
        private static readonly StringName HeightsName = "heights", OriginName = "origin";
        private readonly List<(Node3D Node, NVec2 At)> _placed = new List<(Node3D, NVec2)>();
        private IReadOnlyList<Gorge> _built;
        private ShaderMaterial _rock, _water, _mist;

        public void Show(Terrain terrain, Texture2D heights, Texture2D detail)
        {
            Visible = terrain.Gorges.Count > 0;
            if (!Visible) return;
            if (_built != terrain.Gorges) Build(terrain.Gorges, detail);
            _rock.SetShaderParameter(HeightsName, heights);
            _rock.SetShaderParameter(OriginName, Origin(terrain));
            foreach (var (node, at) in _placed) node.Position = Place(terrain, at);
        }

        /// <summary>Half a cell on: a texture's samples sit in the middle of its texels, the height grid's on whole cells.</summary>
        public static Vector2 Origin(Terrain t) => new Vector2(t.OriginI + 0.5f, t.OriginJ + 0.5f) * Terrain.Cell;

        /// <summary>Where a point of the map lies in the match (Godot axes, at sea level): of its repeats, the one nearest the arena's middle.</summary>
        private static Vector3 Place(Terrain t, NVec2 at) =>
            new Vector3(Terrain.OnMap(at.X - t.OriginI * Terrain.Cell), 0f, -Terrain.OnMap(at.Y - t.OriginJ * Terrain.Cell));

        private const float MouthIn = 105f; // m from where the open gorge ends to its rock face

        /// <summary>The caverns' mouths, for the ground's shader to leave open: x, z (sim) and the way in (sine, cosine), then the size of the opening.</summary>
        public static (Vector4[] At, Vector2[] Size) Mouths(Terrain t)
        {
            var at = new Vector4[t.Gorges.Count * 2];
            var size = new Vector2[at.Length];
            for (int i = 0; i < at.Length; i++)
            {
                var g = t.Gorges[i / 2];
                float s = i % 2 == 0 ? g.CavernFrom + MouthIn : g.CavernTo - MouthIn;
                var p = Place(t, g.At(s));
                var way = g.Heading(s);
                at[i] = new Vector4(p.X, -p.Z, way.X, way.Y);
                size[i] = new Vector2(Gorge.CavernWidthAt(s), Gorge.CavernHeightAt(s));
            }
            return (at, size);
        }

        private void Build(IReadOnlyList<Gorge> gorges, Texture2D detail)
        {
            _built = gorges;
            _rock = new ShaderMaterial { Shader = new Shader { Code = RockShader } };
            _rock.SetShaderParameter("detail", detail);
            _rock.SetShaderParameter("tile", Terrain.Tile);
            _water = new ShaderMaterial { Shader = new Shader { Code = WaterShader } };
            _water.SetShaderParameter("detail", detail);
            _mist = new ShaderMaterial { Shader = new Shader { Code = MistShader } };
            _mist.SetShaderParameter("detail", detail);
            var map = Terrain.Shared;
            foreach (var g in gorges)
            {
                Cavern(g);
                Curtain(map, g);
                int side = 1;
                for (float s = 900f; s < g.Length - 900f; s += FallEvery)
                {
                    if (s > g.CavernFrom - 250f && s < g.CavernTo + 250f) continue;
                    if (Fall(map, g, s, side)) side = -side;
                }
            }
        }

        private void Add(NVec2 at, Mesh mesh, Material material)
        {
            var node = new MeshInstance3D { Mesh = mesh, MaterialOverride = material, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off };
            AddChild(node);
            _placed.Add((node, at));
        }

        private static ArrayMesh Mesh(List<Vector3> verts, List<Vector2> uvs, List<int> idx)
        {
            var arrays = new Godot.Collections.Array();
            arrays.Resize((int)Godot.Mesh.ArrayType.Max);
            arrays[(int)Godot.Mesh.ArrayType.Vertex] = verts.ToArray();
            arrays[(int)Godot.Mesh.ArrayType.TexUV] = uvs.ToArray();
            arrays[(int)Godot.Mesh.ArrayType.Index] = idx.ToArray();
            var mesh = new ArrayMesh();
            mesh.AddSurfaceFromArrays(Godot.Mesh.PrimitiveType.Triangles, arrays);
            return mesh;
        }

        private static void Quads(List<int> idx, int rows, int columns)
        {
            for (int r = 0; r + 1 < rows; r++)
                for (int c = 0; c + 1 < columns; c++)
                {
                    int a = r * columns + c, b = a + 1, d = a + columns, e = d + 1;
                    idx.AddRange(new[] { a, b, d, b, e, d });
                }
        }

        private static Vector3 G(NVec2 flat, float up) => new Vector3(flat.X, up, -flat.Y);
        private static NVec2 RightOf(NVec2 way) => new NVec2(way.Y, -way.X);

        // ------------------------------------------------------------------ cavern

        /// <summary>The rock round the hollow of <see cref="Gorge.Inside"/>, seen from inside. The shader cuts off what stands clear of the mountain.</summary>
        private void Cavern(Gorge g)
        {
            const float along = 10f;
            const int around = 25;
            var verts = new List<Vector3>();
            var uvs = new List<Vector2>();
            var idx = new List<int>();
            NVec2 middle = g.At((g.CavernFrom + g.CavernTo) / 2f);
            int rows = (int)(Gorge.CavernLength / along) + 1;
            for (int r = 0; r < rows; r++)
            {
                float s = g.CavernFrom + r * along;
                NVec2 at = g.At(s) - middle, right = RightOf(g.Heading(s));
                float w = Gorge.CavernWidthAt(s), h = Gorge.CavernHeightAt(s);
                float light = Mathf.Min(s - g.CavernFrom, g.CavernTo - s) - MouthIn; // m in from the nearer mouth
                for (int k = 0; k < around; k++)
                {
                    float turn = Mathf.Pi * k / (around - 1);
                    verts.Add(G(at + right * (w * Mathf.Cos(turn)), k == 0 || k == around - 1 ? -Gorge.Water : h * Mathf.Sin(turn)));
                    uvs.Add(new Vector2(s, light));
                }
            }
            Quads(idx, rows, around);
            Add(middle, Mesh(verts, uvs, idx), _rock);
        }

        private const string RockShader = @"
shader_type spatial;
render_mode cull_disabled, unshaded, fog_disabled;
uniform sampler2D heights : filter_linear, repeat_enable;
uniform sampler2D detail : filter_linear_mipmap_anisotropic, repeat_enable;
uniform float tile;
uniform vec2 origin;
varying vec3 wpos;
void vertex() { wpos = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz; }
void fragment() {
    if (wpos.y > texture(heights, (vec2(wpos.x, -wpos.z) + origin) / tile).r + 1.0) discard;
    float a = texture(detail, vec2(UV.x, wpos.y) / 210.0).r, b = texture(detail, vec2(UV.x, wpos.y) / 47.0).r, c = texture(detail, wpos.xz / 60.0).r;
    float layers = texture(detail, vec2(UV.x / 2600.0, (wpos.y + 14.0 * a) / 95.0)).r;
    vec3 rock = mix(vec3(0.20, 0.18, 0.17), vec3(0.48, 0.44, 0.39), clamp(0.45 * a + 0.35 * b + 0.2 * c + 0.9 * (layers - 0.5), 0.0, 1.0));
    rock *= mix(0.45, 1.0, smoothstep(0.0, 9.0, wpos.y)); // wet at the waterline
    float day = 0.38 + 0.5 * exp(-max(UV.y, 0.0) / 120.0);
    ALBEDO = rock * vec3(0.92, 0.97, 1.05) * day;
}
";

        // ------------------------------------------------------------------ waterfalls

        private const float FallEvery = 1300f; // m along the gorge
        private const float LeastFall = 200f;  // m: a lower cliff has none

        /// <summary>One down the cliff on this side (1 right, -1 left), if the cliff is high enough.</summary>
        private bool Fall(Terrain map, Gorge g, float s, int side)
        {
            NVec2 at = g.At(s), way = g.Heading(s), side2 = RightOf(way) * side;
            float H(float off, float across) { var p = at + side2 * off + way * across; return map.Height(p.X, p.Y); }
            float foot = 0f;
            while (foot < 260f && H(foot, 0f) < 1f) foot += 5f;
            float top = foot;
            while (top < foot + 170f && H(top + 10f, 0f) > H(top, 0f) + 22f) top += 10f; // the cliff ends where it eases off
            if (H(top, 0f) < LeastFall) return false;
            // From a stream on the slope above, over the edge and down.
            var rows = new List<(float Off, float Wide)>();
            for (float off = top + 160f; off > top; off -= 16f) rows.Add((off, 13f - 6f * (off - top) / 160f));
            for (float off = top; off > foot - 6f; off -= 4f) rows.Add((off, Mathf.Lerp(13f, 30f, (top - off) / (top - foot))));
            const int columns = 5;
            var verts = new List<Vector3>();
            var uvs = new List<Vector2>();
            var idx = new List<int>();
            float down = 0f;
            Vector3 last = default;
            for (int r = 0; r < rows.Count; r++)
            {
                var (off, wide) = rows[r];
                float drift = 4f * Mathf.Sin(off / 31f + s);
                for (int c = 0; c < columns; c++)
                {
                    float across = drift + wide * (c * 2f / (columns - 1) - 1f);
                    var v = G(side2 * (off - 5f) + way * across, Mathf.Max(H(off, across), 0f) + 2f);
                    if (c == columns / 2) { if (r > 0) down += v.DistanceTo(last); last = v; }
                    verts.Add(v);
                }
                for (int c = 0; c < columns; c++) uvs.Add(new Vector2((float)c / (columns - 1), down));
            }
            Quads(idx, rows.Count, columns);
            Add(at, Mesh(verts, uvs, idx), _water);
            Mist(at + side2 * (foot - 14f), 34f, 48f);
            return true;
        }

        /// <summary>The one over the first mouth of the cavern: down the rock face, then falling free across part of the opening, to be flown through.</summary>
        private void Curtain(Terrain map, Gorge g)
        {
            float mouth = g.CavernFrom, lip = Gorge.CavernHeightAt(mouth + MouthIn);
            NVec2 at = g.At(mouth), way = g.Heading(mouth + MouthIn), right = RightOf(way);
            float H(float off, float across) { var p = at + way * off + right * across; return map.Height(p.X, p.Y); }
            float start = 0f;
            while (start < 260f && H(start, 0f) < lip + 6f) start += 2f;
            const float middle = 24f, half = 20f;
            const int columns = 7;
            var verts = new List<Vector3>();
            var uvs = new List<Vector2>();
            var idx = new List<int>();
            int rows = 0;
            void Row(float off, float free)
            {
                for (int c = 0; c < columns; c++)
                {
                    float across = middle + half * (c * 2f / (columns - 1) - 1f), up = free < 0f ? H(off, across) + 3f : free;
                    verts.Add(G(way * (off - 6f) + right * across, up));
                    uvs.Add(new Vector2((float)c / (columns - 1), (start + 90f - off) * (free < 0f ? 4f : 0f) + (free < 0f ? 0f : 360f + lip - free)));
                }
                rows++;
            }
            for (float off = start + 90f; off >= start; off -= 5f) Row(off, -1f);
            for (float up = lip; up > -6f; up -= 8f) Row(start, up);
            Quads(idx, rows, columns);
            Add(at, Mesh(verts, uvs, idx), _water);
            Mist(at + way * (start - 6f) + right * middle, 32f, 40f);
        }

        private const string WaterShader = @"
shader_type spatial;
render_mode cull_disabled, unshaded, depth_draw_never;
uniform sampler2D detail : filter_linear_mipmap_anisotropic, repeat_enable;
void fragment() {
    float fall = UV.y - TIME * 38.0;
    float a = texture(detail, vec2(UV.x * 0.16, fall / 260.0)).r;
    float b = texture(detail, vec2(UV.x * 0.42 + 0.3, fall * 1.25 / 120.0)).r;
    float c = texture(detail, vec2(UV.x * 1.7 + 0.1, fall * 1.1 / 45.0)).r;
    float body = clamp((a * 0.4 + b * 0.35 + c * 0.25 - 0.5) * 1.8 + 0.5, 0.0, 1.0);
    float edge = smoothstep(0.0, 0.22, UV.x) * smoothstep(1.0, 0.78, UV.x);
    ALBEDO = mix(vec3(0.55, 0.66, 0.74), vec3(0.95, 0.97, 1.0), smoothstep(0.35, 0.65, body));
    ALPHA = edge * mix(0.45, 0.95, smoothstep(0.3, 0.55, body));
}
";

        // ------------------------------------------------------------------ mist

        private void Mist(NVec2 at, float spread, float size)
        {
            const int puffs = 9;
            var verts = new List<Vector3>();
            var uvs = new List<Vector2>();
            var idx = new List<int>();
            for (int i = 0; i < puffs; i++)
            {
                float turn = i * 2.4f, out_ = spread * Mathf.Sqrt((i + 0.5f) / puffs);
                var p = new Vector3(Mathf.Cos(turn) * out_, i, Mathf.Sin(turn) * out_); // y: which puff it is
                for (int c = 0; c < 4; c++) { verts.Add(p); uvs.Add(new Vector2(c % 2, c / 2)); }
                int v = i * 4;
                idx.AddRange(new[] { v, v + 1, v + 2, v + 1, v + 3, v + 2 });
            }
            var mesh = Mesh(verts, uvs, idx);
            mesh.CustomAabb = new Aabb(new Vector3(-100f, -10f, -100f), new Vector3(200f, 150f, 200f));
            var node = new MeshInstance3D { Mesh = mesh, MaterialOverride = _mist, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off };
            node.SetInstanceShaderParameter("size", size);
            AddChild(node);
            _placed.Add((node, at));
        }

        private const string MistShader = @"
shader_type spatial;
render_mode cull_disabled, unshaded, depth_draw_never;
uniform sampler2D detail : filter_linear_mipmap, repeat_enable;
instance uniform float size = 30.0;
varying float age;
varying float which;
void vertex() {
    which = VERTEX.y;
    age = fract(TIME * 0.13 + which * 0.37);
    vec3 at = (MODEL_MATRIX * vec4(VERTEX.x, 4.0 + age * size * 0.9, VERTEX.z, 1.0)).xyz;
    vec2 q = (UV * 2.0 - 1.0) * size * (0.5 + 0.7 * age);
    VERTEX = (VIEW_MATRIX * vec4(at, 1.0)).xyz + vec3(q.x, -q.y, 0.0);
    POSITION = PROJECTION_MATRIX * vec4(VERTEX, 1.0);
}
void fragment() {
    vec2 p = UV * 2.0 - 1.0;
    float n = texture(detail, UV * 0.23 + which * 0.31 + TIME * 0.01).r;
    ALBEDO = vec3(0.88, 0.92, 0.96);
    ALPHA = 0.8 * smoothstep(1.0, 0.1, length(p) + (n - 0.5) * 0.9) * smoothstep(0.0, 0.15, age) * (1.0 - age);
}
";
    }
}
