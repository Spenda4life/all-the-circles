using System;
using AllTheCircles.Sim.Flight;
using Godot;

namespace AllTheCircles.Game
{
    /// <summary>
    /// Point to fly (cartoon theme). The mouse, the left stick or the pitch and roll keys swing an aim direction round the
    /// aircraft, the camera looks along it, and the autopilot turns the aircraft after it
    /// (<see cref="Sim.PlayerPilot.Aim"/>). The player picks where to go and how hard to turn, never the stick and bank.
    /// The aim stays within <see cref="MaxElevation"/> of the horizon so "up" always means something: to loop, aim up and
    /// then swing the aim round behind.
    /// </summary>
    public sealed class AimCamera
    {
        public const float MaxElevation = 1.4f; // rad, about 80°
        public static float Distance = 34f;     // m behind
        public static float StickRate = 2.0f;   // rad/s at full stick
        public static float MouseRate = 0.0028f; // rad per pixel

        private float _yaw, _pitch;
        private float _fov = 64f;

        /// <summary>The aim in Godot world space.</summary>
        public Vector3 Aim => new Basis(Vector3.Up, _yaw) * (new Basis(Vector3.Right, _pitch) * Vector3.Forward);

        public void Reset(Vector3 forward)
        {
            forward = forward.Normalized();
            _yaw = Mathf.Atan2(-forward.X, -forward.Z);
            _pitch = Mathf.Clamp(Mathf.Asin(Mathf.Clamp(forward.Y, -1f, 1f)), -MaxElevation, MaxElevation);
        }

        /// <summary>Captured mouse movement, screen pixels: right swings right, up swings up.</summary>
        public void AddMouse(Vector2 relative)
        {
            Turn(-relative.X * MouseRate, -relative.Y * MouseRate);
        }

        /// <summary>A rate input, -1 to 1 each way: +X right, +Y up.</summary>
        public void AddRate(Vector2 rate, float dt)
        {
            Turn(-rate.X * StickRate * dt, rate.Y * StickRate * dt);
        }

        private void Turn(float yaw, float pitch)
        {
            _yaw = Mathf.Wrap(_yaw + yaw, -Mathf.Pi, Mathf.Pi);
            _pitch = Mathf.Clamp(_pitch + pitch, -MaxElevation, MaxElevation);
        }

        /// <param name="pos">The aircraft as drawn.</param>
        /// <param name="ground">Height of the ground under a Godot x, z; the camera stays above it.</param>
        public void Update(Camera3D cam, Vector3 pos, FlightBody body, float dt, Func<float, float, float> ground)
        {
            Vector3 aim = Aim;
            Vector3 at = pos - aim * Distance + Vector3.Up * (Distance * 0.3f);
            float floor = ground(at.X, at.Z) + 3f;
            if (at.Y < floor) at.Y = floor;
            cam.Position = at;
            // Look at a point far along the aim: the aim is the middle of the screen, the aircraft a little below it.
            cam.LookAt(pos + aim * 600f, Vector3.Up);
            float fov = 62f + Mathf.Clamp((body.Speed - 120f) * 0.05f, -2f, 18f) + (body.Burner ? 3f : 0f);
            _fov = Mathf.Lerp(_fov, fov, 1f - Mathf.Exp(-2.5f * dt));
            cam.Fov = _fov;
        }
    }
}
