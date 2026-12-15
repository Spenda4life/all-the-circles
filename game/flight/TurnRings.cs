using System.Collections.Generic;
using AllTheCircles.Sim;
using Godot;

namespace AllTheCircles.Game
{
    /// <summary>
    /// Rate against radius, drawn: each aircraft's present turn circle in the sky. Its size is the turn's radius, and its
    /// dashes run round it at the aircraft's own turn rate, so a small circle is a tight turn and fast dashes are a quick
    /// one. Two jets on one circle, or on two, is plain to see. The circle comes from the flight path's own curvature
    /// (velocity and acceleration), so it is the turn being flown, whoever flies it.
    /// </summary>
    public partial class TurnRings : Node3D
    {
        private const int Dashes = 40, Steps = 4;
        private const float DashFill = 0.55f;
        private const float MinRate = 3f * Mathf.Pi / 180f, FullRate = 7f * Mathf.Pi / 180f; // rad/s: fade in a turn
        private const float MaxRadius = 5000f;

        private struct Ring { public Vector3 Curve; public float Phase; }

        private readonly Dictionary<int, Ring> _rings = new Dictionary<int, Ring>();
        private ImmediateMesh _mesh;

        public override void _Ready()
        {
            _mesh = new ImmediateMesh();
            var mi = new MeshInstance3D
            {
                Mesh = _mesh,
                CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
                TopLevel = true,
                MaterialOverride = new StandardMaterial3D
                {
                    ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
                    VertexColorUseAsAlbedo = true,
                    Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
                    CullMode = BaseMaterial3D.CullModeEnum.Disabled,
                },
            };
            AddChild(mi);
            mi.GlobalTransform = Transform3D.Identity;
        }

        public void Clear()
        {
            _rings.Clear();
            _mesh?.ClearSurfaces();
        }

        /// <summary>Redraw every live aircraft's ring. <paramref name="pos"/> gives the drawn (interpolated) position.</summary>
        public void Draw(World w, System.Func<Aircraft, Vector3> pos, Camera3D cam, int playerId, float dt, bool frozen)
        {
            _mesh.ClearSurfaces();
            if (cam == null) return;
            bool open = false;
            Vector3 camPos = cam.GlobalPosition;
            foreach (var a in w.Aircraft)
            {
                if (!a.Alive) { _rings.Remove(a.Id); continue; }
                Vector3 v = a.Velocity.G(), acc = a.Acceleration.G();
                float speed = v.Length();
                if (speed < 20f) continue;
                Vector3 along = v / speed;
                Vector3 across = acc - along * along.Dot(acc); // the part of the acceleration that bends the path
                _rings.TryGetValue(a.Id, out var ring);
                // Smoothed: the acceleration is a difference of two ticks and shivers.
                ring.Curve = frozen ? ring.Curve : ring.Curve.Lerp(across, 1f - Mathf.Exp(-8f * dt));
                float pull = ring.Curve.Length();
                float rate = pull / speed;
                float radius = speed * speed / Mathf.Max(pull, 1e-3f);
                if (!frozen) ring.Phase = Mathf.PosMod(ring.Phase + rate * dt, Mathf.Tau);
                _rings[a.Id] = ring;
                float show = Mathf.Clamp((rate - MinRate) / (FullRate - MinRate), 0f, 1f);
                if (show <= 0f || radius > MaxRadius) continue;

                Vector3 inward = ring.Curve / pull;
                Vector3 p0 = pos(a);
                Vector3 centre = p0 + inward * radius;
                bool mine = a.Id == playerId;
                Color col = Visuals.TeamColor(a.Team);
                col.A = (mine ? 0.85f : 0.55f) * show;
                if (!open) { _mesh.SurfaceBegin(Mesh.PrimitiveType.Triangles); open = true; }
                DrawRing(centre, radius, inward, along, ring.Phase, col, camPos, mine ? 1.4f : 1f);
            }
            if (open) _mesh.SurfaceEnd();
        }

        /// <summary>Dashed band round the circle, each dash a few pixels wide whatever the distance.</summary>
        private void DrawRing(Vector3 centre, float radius, Vector3 inward, Vector3 along, float phase, Color col, Vector3 camPos, float weight)
        {
            float step = Mathf.Tau / Dashes;
            Vector3 At(float th) => centre + radius * (-inward * Mathf.Cos(th) + along * Mathf.Sin(th)); // th = 0 is the aircraft
            for (int d = 0; d < Dashes; d++)
            {
                float th0 = (d + phase / step) * step;
                Vector3 prev = At(th0);
                for (int s = 1; s <= Steps; s++)
                {
                    Vector3 next = At(th0 + step * DashFill * s / Steps);
                    Vector3 mid = (prev + next) * 0.5f;
                    float width = Mathf.Clamp(mid.DistanceTo(camPos) * 0.0035f, 0.6f, 60f) * weight;
                    Vector3 side = (next - prev).Cross(camPos - mid);
                    if (side.LengthSquared() < 1e-8f) { prev = next; continue; }
                    side = side.Normalized() * width;
                    _mesh.SurfaceSetColor(col); _mesh.SurfaceAddVertex(prev + side);
                    _mesh.SurfaceSetColor(col); _mesh.SurfaceAddVertex(prev - side);
                    _mesh.SurfaceSetColor(col); _mesh.SurfaceAddVertex(next + side);
                    _mesh.SurfaceSetColor(col); _mesh.SurfaceAddVertex(next + side);
                    _mesh.SurfaceSetColor(col); _mesh.SurfaceAddVertex(prev - side);
                    _mesh.SurfaceSetColor(col); _mesh.SurfaceAddVertex(next - side);
                    prev = next;
                }
            }
        }
    }
}
