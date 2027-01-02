using System.Collections.Generic;
using System.IO;
using Godot;
using FileAccess = Godot.FileAccess;

namespace AllTheCircles.Game
{
    /// <summary>
    /// A jet's shape read from a .jet file (game/models/, written by tools/JetModels/build.py from an STL): its parts, each
    /// with the hinge it turns about, and a paint class per vertex in place of a colour. Read straight from the file, not
    /// through Godot's import, so a fresh checkout or an updated play folder needs no import step.
    /// </summary>
    public sealed class JetMesh
    {
        /// <summary>build.py's paint classes, in its order.</summary>
        public enum Paint : byte { Paint, Dark, Radome, Metal, Inlet, Fin, Rudder, Glass, Frame, Seat, DarkMetal }

        /// <summary>Empty for the fixed airframe.</summary>
        public string Name;
        public Vector3 Pivot, Axis;
        private Vector3[] _v, _n;
        private Paint[] _paint;
        private int[] _i;

        private static readonly Dictionary<string, JetMesh[]> Loaded = new Dictionary<string, JetMesh[]>();

        public static JetMesh[] Load(string path)
        {
            if (Loaded.TryGetValue(path, out var done)) return done;
            byte[] bytes = FileAccess.GetFileAsBytes(path);
            if (bytes.Length < 8) throw new FileNotFoundException($"{path}: {FileAccess.GetOpenError()}"); // an export without *.jet in its include filter
            using var r = new BinaryReader(new MemoryStream(bytes));
            if (r.ReadUInt32() != 0x3154454A) throw new InvalidDataException($"{path} is not a JET1 file");
            var parts = new JetMesh[r.ReadInt32()];
            for (int p = 0; p < parts.Length; p++)
            {
                var m = new JetMesh { Name = System.Text.Encoding.UTF8.GetString(r.ReadBytes(r.ReadInt32())) };
                Vector3 V() => new Vector3(r.ReadSingle(), r.ReadSingle(), r.ReadSingle());
                m.Pivot = V();
                m.Axis = V();
                int verts = r.ReadInt32(), tris = r.ReadInt32();
                m._v = new Vector3[verts]; m._n = new Vector3[verts]; m._paint = new Paint[verts]; m._i = new int[tris * 3];
                for (int i = 0; i < verts; i++)
                {
                    m._v[i] = new Vector3(r.ReadInt16(), r.ReadInt16(), r.ReadInt16()) / 2000f;
                    m._n[i] = new Vector3(r.ReadSByte(), r.ReadSByte(), r.ReadSByte()).Normalized();
                    m._paint[i] = (Paint)r.ReadByte();
                }
                // The file's triangles run anticlockwise seen from outside; Godot's front faces run clockwise.
                for (int i = 0; i < m._i.Length; i++) m._i[i % 3 == 0 ? i : i % 3 == 1 ? i + 1 : i - 1] = verts < 65536 ? r.ReadUInt16() : r.ReadInt32();
                parts[p] = m;
            }
            return Loaded[path] = parts;
        }

        /// <summary>
        /// Raises <paramref name="top"/> (|x| from 0 to <paramref name="maxX"/>, z from <paramref name="z0"/> to <paramref name="z1"/>,
        /// NaN where empty) to this part's highest surface, fins left out.
        /// </summary>
        public void TopHeights(float[,] top, float maxX, float z0, float z1)
        {
            int w = top.GetLength(0), h = top.GetLength(1);
            for (int i = 0; i < _i.Length; i += 3)
            {
                if (_paint[_i[i]] is Paint.Fin or Paint.Rudder) continue;
                Vector3 G(int k) { Vector3 v = _v[_i[i + k]] + Pivot; return new Vector3(v.X / maxX * w - 0.5f, v.Y, (v.Z - z0) / (z1 - z0) * h - 0.5f); }
                Vector3 a = G(0), b = G(1), c = G(2);
                float area = (b.Z - c.Z) * (a.X - c.X) + (c.X - b.X) * (a.Z - c.Z);
                if (Mathf.Abs(area) < 1e-9f) continue;
                int x1 = Mathf.Min(w - 1, Mathf.FloorToInt(Mathf.Max(a.X, Mathf.Max(b.X, c.X)))), y1 = Mathf.Min(h - 1, Mathf.FloorToInt(Mathf.Max(a.Z, Mathf.Max(b.Z, c.Z))));
                for (int x = Mathf.Max(0, Mathf.CeilToInt(Mathf.Min(a.X, Mathf.Min(b.X, c.X)))); x <= x1; x++)
                for (int y = Mathf.Max(0, Mathf.CeilToInt(Mathf.Min(a.Z, Mathf.Min(b.Z, c.Z)))); y <= y1; y++)
                {
                    float u = ((b.Z - c.Z) * (x - c.X) + (c.X - b.X) * (y - c.Z)) / area, v = ((c.Z - a.Z) * (x - c.X) + (a.X - c.X) * (y - c.Z)) / area;
                    if (u < 0f || v < 0f || u + v > 1f) continue;
                    float at = u * a.Y + v * b.Y + (1f - u - v) * c.Y;
                    if (float.IsNaN(top[x, y]) || at > top[x, y]) top[x, y] = at;
                }
            }
        }

        public ArrayMesh Build(System.Func<Paint, Color> colour)
        {
            var c = new Color[_v.Length];
            for (int i = 0; i < c.Length; i++) c[i] = colour(_paint[i]);
            var arrays = new Godot.Collections.Array();
            arrays.Resize((int)Mesh.ArrayType.Max);
            arrays[(int)Mesh.ArrayType.Vertex] = _v;
            arrays[(int)Mesh.ArrayType.Normal] = _n;
            arrays[(int)Mesh.ArrayType.Color] = c;
            arrays[(int)Mesh.ArrayType.Index] = _i;
            if (Graphics.Simple)
            {
                // Coarser versions for the engine to draw from farther off: eight jets are otherwise half the triangles on the screen.
                var steps = new ImporterMesh();
                steps.AddSurface(Mesh.PrimitiveType.Triangles, arrays);
                steps.GenerateLods(60f, 60f, new Godot.Collections.Array());
                return steps.GetMesh();
            }
            var mesh = new ArrayMesh();
            mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, arrays);
            return mesh;
        }
    }
}
