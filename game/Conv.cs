using Godot;
using SVec3 = System.Numerics.Vector3;
using SQuat = System.Numerics.Quaternion;

namespace AllTheCircles.Game
{
    /// <summary>
    /// Sim space is +X right, +Y up, +Z forward. Godot is +X right, +Y up, -Z forward.
    /// Converting is a mirror through the XY plane: negate Z on vectors, and X and Y on quaternions.
    /// A sim rotation that points local +Z at a target becomes a Godot rotation that points local -Z at it,
    /// so models are built nose-toward -Z like any other Godot node.
    /// </summary>
    public static class Conv
    {
        public static Vector3 G(this SVec3 v) => new Vector3(v.X, v.Y, -v.Z);
        public static Quaternion G(this SQuat q) => new Quaternion(-q.X, -q.Y, q.Z, q.W).Normalized();
        public static SVec3 S(this Vector3 v) => new SVec3(v.X, v.Y, -v.Z);

        /// <summary>Rotation whose -Z faces <paramref name="dir"/>, keeping +Y as close to up as possible.</summary>
        public static Quaternion Look(Vector3 dir)
        {
            if (dir.LengthSquared() < 1e-8f) return Quaternion.Identity;
            dir = dir.Normalized();
            var up = Mathf.Abs(dir.Y) > 0.999f ? Vector3.Back : Vector3.Up;
            return new Quaternion(Basis.LookingAt(dir, up)).Normalized();
        }
    }
}
