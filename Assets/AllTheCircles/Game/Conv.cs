using UnityEngine;
using SVec3 = System.Numerics.Vector3;
using SQuat = System.Numerics.Quaternion;

namespace AllTheCircles.Game
{
    /// <summary>The sim uses Unity's axis conventions, so conversion is a straight component copy.</summary>
    public static class Conv
    {
        public static Vector3 U(this SVec3 v) => new Vector3(v.X, v.Y, v.Z);
        public static Quaternion U(this SQuat q) => new Quaternion(q.X, q.Y, q.Z, q.W);
        public static SVec3 S(this Vector3 v) => new SVec3(v.x, v.y, v.z);
    }
}
