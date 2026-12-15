using System.Collections.Generic;
using Godot;

namespace AllTheCircles.Game
{
    /// <summary>
    /// A fading smoke ribbon left behind this node, facing the camera. Godot has no built-in 3D trail
    /// renderer, so this samples positions and rebuilds a small strip mesh each frame.
    /// The mesh lives in world space (top-level), so the trail stays where it was laid down.
    /// </summary>
    public partial class Trail : Node3D
    {
        public float Life = 3f;
        public float Width = 4f;
        public float MinVertexDistance = 5f;
        public Color StartColor = Colors.White;
        public Color EndColor = new Color(1, 1, 1, 0);
        /// <summary>Stop adding points; the existing ribbon keeps fading.</summary>
        public bool Emitting = true;
        /// <summary>Draw nothing and forget the ribbon (its mesh is top-level, so hiding this node does not hide it).</summary>
        public bool Hidden;

        private struct Point { public Vector3 Pos; public double Time; }

        private readonly List<Point> _points = new List<Point>();
        private ImmediateMesh _mesh;
        private static StandardMaterial3D _material;

        public override void _Ready()
        {
            _material ??= new StandardMaterial3D
            {
                ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
                VertexColorUseAsAlbedo = true,
                Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
                CullMode = BaseMaterial3D.CullModeEnum.Disabled,
            };
            _mesh = new ImmediateMesh();
            var mi = new MeshInstance3D
            {
                Mesh = _mesh,
                MaterialOverride = _material,
                CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
                TopLevel = true,
            };
            AddChild(mi);
            mi.GlobalTransform = Transform3D.Identity;
        }

        public override void _Process(double delta)
        {
            if (Hidden) { _points.Clear(); _mesh.ClearSurfaces(); return; }
            double now = Time.GetTicksMsec() / 1000.0;
            while (_points.Count > 0 && now - _points[0].Time > Life) _points.RemoveAt(0);

            bool emitting = Emitting && IsVisibleInTree();
            Vector3 head = GlobalPosition;
            if (emitting && (_points.Count == 0 || _points[_points.Count - 1].Pos.DistanceTo(head) >= MinVertexDistance))
                _points.Add(new Point { Pos = head, Time = now });

            _mesh.ClearSurfaces();
            var cam = GetViewport().GetCamera3D();
            int count = _points.Count + (emitting ? 1 : 0); // the head follows the node between samples
            if (cam == null || count < 2) return;

            Vector3 camPos = cam.GlobalPosition;
            _mesh.SurfaceBegin(Mesh.PrimitiveType.TriangleStrip);
            for (int i = 0; i < count; i++)
            {
                bool isHead = i == _points.Count;
                Vector3 p = isHead ? head : _points[i].Pos;
                double t0 = isHead ? now : _points[i].Time;
                Vector3 prev = i > 0 ? (i - 1 == _points.Count ? head : _points[i - 1].Pos) : p;
                Vector3 next = i < count - 1 ? (i + 1 == _points.Count ? head : _points[i + 1].Pos) : p;
                Vector3 along = next - prev;
                if (along.LengthSquared() < 1e-6f) along = Vector3.Forward;

                float age = Mathf.Clamp((float)((now - t0) / Life), 0f, 1f);
                Color col = StartColor.Lerp(EndColor, age);
                float w = Mathf.Lerp(Width, Width * 0.2f, age) * 0.5f;
                Vector3 side = along.Cross(camPos - p);
                side = side.LengthSquared() > 1e-6f ? side.Normalized() * w : Vector3.Zero;

                _mesh.SurfaceSetColor(col);
                _mesh.SurfaceAddVertex(p + side);
                _mesh.SurfaceSetColor(col);
                _mesh.SurfaceAddVertex(p - side);
            }
            _mesh.SurfaceEnd();
        }
    }
}
