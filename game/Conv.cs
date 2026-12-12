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

        /// <summary>Display units: the sim is SI; the HUD shows knots, heights in feet and distances in nautical miles (owner's asks, 2026-12-12).</summary>
        public const float Knots = 1.94384f, Feet = 3.28084f, NauticalMile = 1852f;

        /// <summary>A height in metres as feet to the nearest 100: "13,100 ft".</summary>
        public static string Ft(float metres) => $"{Mathf.Round(metres * Feet / 100f) * 100f:#,0} ft";

        /// <summary>A distance in metres as nautical miles: two decimals under 1 NM ("0.35 NM"), one above ("2.4 NM").</summary>
        public static string Nm(float metres)
        {
            float nm = metres / NauticalMile;
            return nm < 1f ? $"{nm:0.00} NM" : $"{nm:0.0} NM";
        }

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
