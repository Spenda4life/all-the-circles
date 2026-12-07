using System;
using System.Numerics;

namespace AllTheCircles.Sim
{
    /// <summary>
    /// Math helpers. Coordinate convention (the Godot layer flips Z when drawing, see game/Conv.cs):
    /// +X right, +Y up, +Z forward. Positive rotation about +X pitches the nose DOWN,
    /// about +Y yaws RIGHT, about +Z rolls LEFT.
    /// </summary>
    public static class SimMath
    {
        public const float G = 9.81f;
        public const float Deg2Rad = (float)(Math.PI / 180.0);
        public const float Rad2Deg = (float)(180.0 / Math.PI);

        public static readonly Vector3 Up = new Vector3(0, 1, 0);
        public static readonly Vector3 Forward = new Vector3(0, 0, 1);
        public static readonly Vector3 Right = new Vector3(1, 0, 0);

        public static float Clamp(float v, float min, float max) => v < min ? min : (v > max ? max : v);
        public static float Clamp01(float v) => Clamp(v, 0f, 1f);
        public static float Lerp(float a, float b, float t) => a + (b - a) * Clamp01(t);

        public static float InverseLerp(float a, float b, float v)
        {
            if (Math.Abs(b - a) < 1e-6f) return 0f;
            return Clamp01((v - a) / (b - a));
        }

        public static Vector3 SafeNormalize(Vector3 v, Vector3 fallback)
        {
            float len = v.Length();
            return len > 1e-6f ? v / len : fallback;
        }

        public static Vector3 Flat(Vector3 v) => new Vector3(v.X, 0, v.Z);

        /// <summary>Angle between two vectors in radians.</summary>
        public static float Angle(Vector3 a, Vector3 b)
        {
            float la = a.Length(), lb = b.Length();
            if (la < 1e-6f || lb < 1e-6f) return 0f;
            return MathF.Acos(Clamp(Vector3.Dot(a, b) / (la * lb), -1f, 1f));
        }

        /// <summary>Rotate unit vector <paramref name="from"/> toward <paramref name="to"/> by at most maxRadians.</summary>
        public static Vector3 RotateTowards(Vector3 from, Vector3 to, float maxRadians)
        {
            from = SafeNormalize(from, Forward);
            to = SafeNormalize(to, from);
            float angle = Angle(from, to);
            if (angle <= maxRadians || angle < 1e-5f) return to;
            Vector3 axis = Vector3.Cross(from, to);
            if (axis.LengthSquared() < 1e-10f)
            {
                // Opposite directions: pick any perpendicular axis.
                axis = Vector3.Cross(from, Up);
                if (axis.LengthSquared() < 1e-10f) axis = Vector3.Cross(from, Right);
            }
            axis = Vector3.Normalize(axis);
            return Vector3.Normalize(Vector3.Transform(from, Quaternion.CreateFromAxisAngle(axis, maxRadians)));
        }

        /// <summary>Rotate a vector about the world up axis (positive = to the right, seen from above).</summary>
        public static Vector3 Yaw(Vector3 v, float radians) =>
            Vector3.Transform(v, Quaternion.CreateFromAxisAngle(Up, radians));

        /// <summary>LookRotation: local +Z maps to forward, local +Y as close to up as possible.</summary>
        public static Quaternion LookRotation(Vector3 forward, Vector3 up)
        {
            Vector3 f = SafeNormalize(forward, Forward);
            Vector3 r = Vector3.Cross(up, f);
            if (r.LengthSquared() < 1e-8f) r = Vector3.Cross(Right, f);
            r = Vector3.Normalize(r);
            Vector3 u = Vector3.Cross(f, r);
            // System.Numerics uses row vectors: each row is the image of a basis vector.
            var m = new Matrix4x4(
                r.X, r.Y, r.Z, 0,
                u.X, u.Y, u.Z, 0,
                f.X, f.Y, f.Z, 0,
                0, 0, 0, 1);
            return Quaternion.Normalize(Quaternion.CreateFromRotationMatrix(m));
        }

        /// <summary>Apply a rotation expressed in the body frame (e.g. pitch/roll/yaw rates).</summary>
        public static Quaternion RotateLocal(Quaternion rotation, Quaternion localDelta) =>
            Quaternion.Normalize(Quaternion.Concatenate(localDelta, rotation));

        /// <summary>Apply a rotation expressed in the world frame.</summary>
        public static Quaternion RotateWorld(Quaternion rotation, Quaternion worldDelta) =>
            Quaternion.Normalize(Quaternion.Concatenate(rotation, worldDelta));

        /// <summary>
        /// Closest distance between two points moving linearly over one step
        /// (a0→a1 and b0→b1). Used for fuses and bullet hits so fast objects don't tunnel.
        /// </summary>
        public static float ClosestApproach(Vector3 a0, Vector3 a1, Vector3 b0, Vector3 b1)
        {
            Vector3 r0 = a0 - b0;
            Vector3 dr = (a1 - b1) - r0;
            float dd = dr.LengthSquared();
            float t = dd < 1e-9f ? 0f : Clamp01(-Vector3.Dot(r0, dr) / dd);
            return (r0 + dr * t).Length();
        }

        /// <summary>
        /// Whether a point moving a0→a1 over one step passes through an ellipsoid moving c0→c1, turned by
        /// <paramref name="rotation"/> (body to world), with half-axes <paramref name="semiAxes"/> along the body's
        /// right, up and forward. The relative path is taken into the body frame and squashed to a unit sphere, so the
        /// test is exact for straight relative motion and the step's one orientation.
        /// </summary>
        public static bool PassesThroughEllipsoid(Vector3 a0, Vector3 a1, Vector3 c0, Vector3 c1, Quaternion rotation, Vector3 semiAxes)
        {
            var toBody = Quaternion.Conjugate(rotation);
            Vector3 r0 = Vector3.Transform(a0 - c0, toBody) / semiAxes;
            Vector3 r1 = Vector3.Transform(a1 - c1, toBody) / semiAxes;
            return ClosestApproach(r0, r1, Vector3.Zero, Vector3.Zero) <= 1f;
        }

        /// <summary>
        /// Lead point for a target that is also turning. The target's lift vector gives its acceleration
        /// (Up × turn rate × speed), which is added as ½·a·t² on top of the straight-line lead.
        /// </summary>
        public static Vector3 LeadPoint(Vector3 shooterPos, Vector3 shooterVel, Aircraft target, float projectileSpeed)
        {
            Vector3 straight = LeadPoint(shooterPos, shooterVel, target.Position, target.Velocity, projectileSpeed);
            float t = (straight - shooterPos).Length() / Math.Max(projectileSpeed, 1f);
            Vector3 accel = target.Up * (target.TurnRate * target.Speed);
            return straight + accel * (0.5f * t * t);
        }

        /// <summary>
        /// Point to aim at so a projectile of the given speed meets a constant-velocity target.
        /// Velocities are relative to the shooter (pass shooter velocity for inherited-speed projectiles).
        /// </summary>
        public static Vector3 LeadPoint(Vector3 shooterPos, Vector3 shooterVel, Vector3 targetPos, Vector3 targetVel, float projectileSpeed)
        {
            Vector3 relPos = targetPos - shooterPos;
            Vector3 relVel = targetVel - shooterVel;
            float a = relVel.LengthSquared() - projectileSpeed * projectileSpeed;
            float b = 2f * Vector3.Dot(relPos, relVel);
            float c = relPos.LengthSquared();
            float t;
            if (Math.Abs(a) < 1e-4f)
            {
                t = Math.Abs(b) < 1e-4f ? 0f : -c / b;
            }
            else
            {
                float disc = b * b - 4 * a * c;
                if (disc < 0) return targetPos;
                float sq = MathF.Sqrt(disc);
                float t1 = (-b - sq) / (2 * a);
                float t2 = (-b + sq) / (2 * a);
                t = t1 > 0 && t2 > 0 ? Math.Min(t1, t2) : Math.Max(t1, t2);
            }
            if (t <= 0) return targetPos;
            return targetPos + relVel * t;
        }
    }
}
