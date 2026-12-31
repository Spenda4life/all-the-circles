using System.Collections.Generic;
using AllTheCircles.Sim.Flight;
using Godot;
using NVec2 = System.Numerics.Vector2;

namespace AllTheCircles.Game
{
    /// <summary>
    /// The map's one waterfall, down the cliff at the head of the bay (<see cref="Landmark.Falls"/>), and the mist at its foot.
    /// Looks only: a jet flies through it. Built round the end of the bay's path, and moved to where the match's map lies.
    /// </summary>
    public partial class WaterfallView : Node3D
    {
        private ShaderMaterial _water, _mist;

        public void Show(Terrain terrain, Texture2D detail)
        {
            Visible = terrain.HasLandmarks;
            if (!Visible) return;
            var head = Landmark.Falls.At(Landmark.Falls.Length);
            if (_water == null) Build(Terrain.Shared, head, detail);
            Position = new Vector3(Near(head.X - terrain.OriginI * Terrain.Cell), 0f, -Near(head.Y - terrain.OriginJ * Terrain.Cell));
        }

        /// <summary>The map repeats: of a coordinate's repeats, the one nearest the arena's middle.</summary>
        private static float Near(float m) => m - Terrain.Tile * Mathf.Round(m / Terrain.Tile);

        private void Build(Terrain map, NVec2 head, Texture2D detail)
        {
            _water = new ShaderMaterial { Shader = new Shader { Code = WaterShader } };
            _water.SetShaderParameter("detail", detail);
            _mist = new ShaderMaterial { Shader = new Shader { Code = MistShader } };
            _mist.SetShaderParameter("detail", detail);

            NVec2 way = Landmark.Falls.Heading(Landmark.Falls.Length - 50f), right = new NVec2(way.Y, -way.X);
            float H(float off, float across) { var p = head + way * off + right * across; return map.Height(p.X, p.Y); }
            float foot = 0f;
            while (H(foot, 0f) < 1f) foot += 5f;
            float top = foot;
            while (H(top, 0f) < Landmark.Falls.CliffHeight - 25f) top += 2f;
            // A river along the shelf, over the edge and down, wider as it falls.
            var rows = new List<(float Off, float Half)>();
            for (float off = top + 230f; off > top; off -= 10f) rows.Add((off, 48f));
            for (float off = top; off > foot - 8f; off -= 3f) rows.Add((off, Mathf.Lerp(50f, 78f, (top - off) / (top - foot))));
            const int columns = 13;
            var verts = new List<Vector3>();
            var uvs = new List<Vector2>();
            var idx = new List<int>();
            float down = 0f;
            Vector3 last = default;
            for (int r = 0; r < rows.Count; r++)
            {
                var (off, half) = rows[r];
                for (int c = 0; c < columns; c++)
                {
                    float across = half * (c * 2f / (columns - 1) - 1f);
                    var v = G(way * (off - 6f) + right * across, Mathf.Max(H(off, across), 0f) + 3f);
                    if (c == columns / 2) { if (r > 0) down += v.DistanceTo(last); last = v; }
                    verts.Add(v);
                }
                for (int c = 0; c < columns; c++) uvs.Add(new Vector2((float)c / (columns - 1), down));
            }
            Quads(idx, rows.Count, columns);
            AddChild(new MeshInstance3D { Mesh = Mesh(verts, uvs, idx), MaterialOverride = _water, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off });
            Mist(way * (foot - 25f), 105f, 105f);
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
        private const string WaterShader = @"
shader_type spatial;
render_mode cull_disabled, unshaded, depth_draw_never;
uniform sampler2D detail : filter_linear_mipmap_anisotropic, repeat_enable;
void vertex() {
    // Drawn a little nearer than it is: far off, the ground's coarser mesh would come through it.
    vec4 there = MODELVIEW_MATRIX * vec4(VERTEX, 1.0), near = PROJECTION_MATRIX * vec4(there.xyz * 0.95, 1.0);
    POSITION = PROJECTION_MATRIX * there;
    POSITION.z = near.z / near.w * POSITION.w;
}
void fragment() {
    float fall = UV.y - TIME * 45.0;
    float a = texture(detail, vec2(UV.x * 1.3, fall / 900.0)).r;
    float b = texture(detail, vec2(UV.x * 3.1 + 0.3, fall * 1.2 / 420.0)).r;
    float c = texture(detail, vec2(UV.x * 7.0 + 0.1, fall * 1.1 / 150.0)).r;
    float body = clamp((a * 0.35 + b * 0.35 + c * 0.3 - 0.5) * 2.2 + 0.6, 0.0, 1.0);
    float x = UV.x + 0.14 * (b - 0.5);
    float edge = smoothstep(0.02, 0.16, x) * smoothstep(0.98, 0.84, x);
    ALBEDO = mix(vec3(0.60, 0.70, 0.78), vec3(0.96, 0.98, 1.0), body);
    ALPHA = edge * mix(0.72, 1.0, body);
}
";

        private void Mist(NVec2 at, float spread, float size)
        {
            const int puffs = 16;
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
            mesh.CustomAabb = new Aabb(new Vector3(-300f, -10f, -300f), new Vector3(600f, 400f, 600f));
            var node = new MeshInstance3D { Mesh = mesh, MaterialOverride = _mist, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off };
            node.SetInstanceShaderParameter("size", size);
            node.Position = G(at, 0f);
            AddChild(node);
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
