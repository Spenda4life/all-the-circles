using System;
using AllTheCircles.Sim.Flight;
using Godot;

namespace AllTheCircles.Game
{
    /// <summary>
    /// Auto-fly's camera and steering (cartoon theme). The camera sits behind the aircraft on the line to its target, so
    /// both are always in view (with no target, behind it along its path). The player's only steering is a nudge off the
    /// autopilot's line (<see cref="Sim.PlayerPilot.NudgeYaw"/>): the mouse, left stick or pitch and roll keys bend it,
    /// and it eases back to zero once let go, so flying the fight is automatic unless you choose otherwise.
    /// </summary>
    public sealed class AimCamera
    {
        public const float MaxYaw = 1.75f, MaxPitch = 1.2f; // rad: about 100° and 70° off the line
        public static float Distance = 60f;     // m behind: far enough that the triangle never hides the fight
        public static float StickRate = 1.6f;   // rad/s at full stick
        public static float MouseRate = 0.003f; // rad per pixel
        public static float Return = 1.5f;      // 1/s: the nudge eases back once let go...
        public static float ReturnAfter = 0.4f; // s: ...this long after the last input

        /// <summary>Radians right of and above the autopilot's line.</summary>
        public Vector2 Nudge;
        private float _idle;
        private Vector3 _dir = Vector3.Forward;
        private float _fov = 64f;

        public void Reset(Vector3 forward)
        {
            _dir = forward.LengthSquared() > 1e-6f ? forward.Normalized() : Vector3.Forward;
            Nudge = Vector2.Zero;
        }

        /// <summary>Captured mouse movement, screen pixels: right bends right, up bends up.</summary>
        public void AddMouse(Vector2 relative)
        {
            if (relative == Vector2.Zero) return;
            Bend(relative.X * MouseRate, -relative.Y * MouseRate);
        }

        /// <summary>A rate input, -1 to 1 each way: +X right, +Y up. Call every frame; lets the nudge ease back when idle.</summary>
        public void AddRate(Vector2 rate, float dt)
        {
            if (rate != Vector2.Zero) Bend(rate.X * StickRate * dt, rate.Y * StickRate * dt);
            _idle += dt;
            if (_idle > ReturnAfter) Nudge *= Mathf.Exp(-Return * dt);
        }

        private void Bend(float yaw, float pitch)
        {
            _idle = 0f;
            Nudge = new Vector2(Mathf.Clamp(Nudge.X + yaw, -MaxYaw, MaxYaw), Mathf.Clamp(Nudge.Y + pitch, -MaxPitch, MaxPitch));
        }

        /// <param name="pos">The aircraft as drawn.</param>
        /// <param name="target">Its target as drawn, or null: then the camera looks along <paramref name="body"/>'s path.</param>
        /// <param name="ground">Height of the ground under a Godot x, z; the camera stays above it.</param>
        public void Update(Camera3D cam, Vector3 pos, Vector3? target, FlightBody body, float dt, Func<float, float, float> ground)
        {
            Vector3 want = target.HasValue && (target.Value - pos).LengthSquared() > 25f ? (target.Value - pos).Normalized()
                : body.Velocity.LengthSquared() > 25f ? body.Velocity.G().Normalized() : _dir;
            if (_dir.Dot(want) < -0.95f) _dir = (_dir + Vector3.Up * 0.3f).Normalized(); // no slerp between opposites
            _dir = _dir.Slerp(want, 1f - Mathf.Exp(-4f * dt)).Normalized();
            Vector3 at = pos - _dir * Distance + Vector3.Up * (Distance * 0.25f);
            float floor = ground(at.X, at.Z) + 3f;
            if (at.Y < floor) at.Y = floor;
            cam.Position = at;
            Vector3 look = pos + _dir * 400f - at;
            cam.LookAt(at + look, Mathf.Abs(look.Normalized().Y) > 0.98f ? Vector3.Back : Vector3.Up);
            float fov = 64f + Mathf.Clamp((body.Speed - 120f) * 0.04f, -2f, 14f) + (body.Burner ? 3f : 0f);
            _fov = Mathf.Lerp(_fov, fov, 1f - Mathf.Exp(-2.5f * dt));
            cam.Fov = _fov;
        }
    }
}
