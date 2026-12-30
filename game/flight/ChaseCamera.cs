using System;
using AllTheCircles.Sim.Flight;
using Godot;

namespace AllTheCircles.Game
{
    /// <summary>
    /// Chase camera. Eases after the jet, leads a little along the flight path so you see where you are going, and swings
    /// round it with the look stick (or mouse), easing back when released. Shared by the flight test and the match.
    /// </summary>
    public sealed class ChaseCamera
    {
        private Quaternion _rot = Quaternion.Identity;
        private Vector2 _look, _mouseLook;
        private float _fov = 62f, _shakeTime, _distance = CameraTuning.Distance;
        private double _mouseIdle;
        private readonly FastNoiseLite _noise = new FastNoiseLite { Frequency = 1f };

        /// <summary>Snap behind the jet, looking forward.</summary>
        public void Reset(Quaternion jet)
        {
            _rot = jet;
            _look = _mouseLook = Vector2.Zero;
            Dark = 0f;
        }

        /// <summary>Captured mouse movement, in screen pixels.</summary>
        public void AddMouse(Vector2 relative)
        {
            _mouseLook += Invert(relative) * 0.2f;
            _mouseIdle = 0;
        }

        /// <summary>Where the view is turned off the jet's own, degrees: right and down are positive.</summary>
        public Vector2 View => _look;

        /// <summary>The view straight ahead, as it would be with the look let go.</summary>
        public Quaternion Ahead => _rot;

        /// <summary>0..1: how far over-g has blacked out the view of whoever flies this jet (<see cref="Blackout"/>).</summary>
        public float Dark { get; private set; }

        public void CentreLook() => _mouseLook = Vector2.Zero;

        /// <summary>Manual look (mouse and look stick) the other way round on each axis: inverted by default (owner's ask, 2026-12-14).</summary>
        public static bool InvertLookX = true, InvertLookY = true;

        private static Vector2 Invert(Vector2 v) => new Vector2(InvertLookX ? -v.X : v.X, InvertLookY ? -v.Y : v.Y);

        /// <param name="pos">The jet as drawn (interpolated).</param>
        /// <param name="lookStick">The look stick, from <see cref="FlightControls.Look"/>.</param>
        /// <param name="view">The view's turn off the jet's own given outright (the debrief, from the recording), instead of the look inputs.</param>
        /// <param name="distance">How far back, m, instead of this player's own setting (the debrief again).</param>
        /// <param name="ground">Height of the ground under a Godot x, z; the camera never goes below it.</param>
        public void Update(Camera3D cam, Vector3 pos, Quaternion jet, FlightBody body, Vector2 lookStick, float dt, bool frozen,
            Func<float, float, float> ground, Vector2 extraLook = default, Vector3? lookAt = null, Vector2? view = null, float? distance = null)
        {
            if (!frozen) Dark = Blackout.Step(Dark, body.G, body.Fbw, dt);

            // Aim between the nose and the flight path, with the jet's own roll.
            Vector3 vel = body.Velocity.G();
            Vector3 nose = jet * Vector3.Forward;
            Vector3 path = vel.LengthSquared() > 25f ? vel.Normalized() : nose;
            Vector3 ahead = nose.Dot(path) > 0f ? (nose + path).Normalized() : nose;
            Vector3 axis = nose.Cross(ahead);
            Quaternion want = axis.LengthSquared() > 1e-10f ? new Quaternion(axis.Normalized(), nose.AngleTo(ahead)) * jet : jet;
            _rot = _rot.Slerp(want.Normalized(), 1f - Mathf.Exp(-CameraTuning.Follow * dt)).Normalized();

            // Look: the stick's position is the view direction. The mouse accumulates, then drifts home.
            lookStick = Invert(lookStick);
            Vector2 lookWant = new Vector2(lookStick.X * 160f, lookStick.Y * 75f) + extraLook;
            if (!frozen)
            {
                _mouseIdle += dt;
                _mouseLook = new Vector2(Mathf.Clamp(_mouseLook.X, -170f, 170f), Mathf.Clamp(_mouseLook.Y, -75f, 75f));
                if (_mouseIdle > 0.8) _mouseLook *= Mathf.Exp(-3f * dt);
                lookWant += _mouseLook;
            }
            if (lookAt.HasValue && !frozen)
            {
                // Padlock: the view swings round to keep the point ahead, the jet in front of it; any angle, behind included.
                Vector3 d = (_rot.Inverse() * (lookAt.Value - pos)).Normalized();
                float yaw = Mathf.RadToDeg(Mathf.Atan2(d.X, -d.Z));
                yaw += 360f * Mathf.Round((_look.X - yaw) / 360f); // take the short way round from where the view is
                lookWant = new Vector2(yaw, -Mathf.RadToDeg(Mathf.Asin(Mathf.Clamp(d.Y, -0.99f, 0.99f))));
                _mouseLook = Vector2.Zero;
            }
            else _look.X = Mathf.Wrap(_look.X, -180f, 180f); // same view, so letting go eases back the short way
            _look = _look.Lerp(lookWant, 1f - Mathf.Exp(-CameraTuning.Look * dt));
            if (view.HasValue) _look = view.Value;
            var look = new Quaternion(Vector3.Up, Mathf.DegToRad(-_look.X)) * new Quaternion(Vector3.Right, Mathf.DegToRad(-_look.Y));

            Quaternion rot = (_rot * look).Normalized();
            float speed = body.Speed;
            _distance = Mathf.Lerp(_distance, distance ?? CameraTuning.Distance, 1f - Mathf.Exp(-10f * dt)); // a wheel notch glides
            float back = _distance + Mathf.Clamp((speed - 150f) * 0.008f, -1f, 3f);
            Vector3 offset = rot * new Vector3(0f, _distance * 0.2f, back);

            // Buffet: a light, smooth shake as the wing nears its limit, plus a rumble on the burner.
            _shakeTime += dt * 22f;
            // Past the limit, into the stall: a heavier shudder, as long as there is air to shake the jet.
            float stall = body.PastLimit * Mathf.Clamp(0.5f * 1.225f * body.Speed * body.Speed / 6000f, 0.3f, 1f);
            float shake = frozen ? 0f : body.Buffet * 0.15f + stall * 0.25f + (body.Burner ? 0.02f : 0f);
            Vector2 kick = default;
            if (StallFeel.New)
            {
                // Moving the camera a little shakes the jet on the screen but hardly the far target or the gunsight, so a light
                // buffet never spoils an aim. Turning it shakes everything: only past the limit, where nobody is aiming.
                float light = frozen ? 0f : StallFeel.Light(body) * StallFeel.Shake, deep = frozen ? 0f : StallFeel.Deep(body) * StallFeel.Shake;
                shake = 0.35f * light + 0.9f * deep + (body.Burner && !frozen ? 0.02f : 0f);
                kick = new Vector2(_noise.GetNoise2D(_shakeTime * 0.7f, 50f), _noise.GetNoise2D(50f, _shakeTime * 0.55f)) * deep * 0.02f;
            }
            offset += rot * new Vector3(_noise.GetNoise2D(_shakeTime, 0f), _noise.GetNoise2D(0f, _shakeTime), 0f) * shake;

            Vector3 at = pos + offset;
            float floor = ground(at.X, at.Z) + 3f;
            if (at.Y < floor) at.Y = floor;
            cam.Position = at;
            cam.Quaternion = kick == default ? rot : (rot * new Quaternion(Vector3.Right, kick.X) * new Quaternion(Vector3.Back, kick.Y)).Normalized();
            float fov = 60f + Mathf.Clamp((speed - 120f) * 0.045f, -2f, 16f) + (body.Burner ? 3f : 0f);
            _fov = Mathf.Lerp(_fov, fov, 1f - Mathf.Exp(-2.5f * dt));
            cam.Fov = _fov;
        }
    }

    /// <summary>Camera feel, adjustable in the dev menu; the distance is the player's (Settings, or the wheel in flight).</summary>
    public static class CameraTuning
    {
        public static float Follow = 7f;     // 1/s: how tightly the view follows the jet's turns
        public static float Look = 9f;       // 1/s
        public const float MinDistance = 16f, MaxDistance = 90f, DefaultDistance = 36f; // m
        public static float Distance { get; private set; } = DefaultDistance; // m behind the jet
        public static float LostHold = 6f;   // s: a designation (and the view locked on it) outlasts losing sight of the jet this long

        public static void SetDistance(float metres) => Distance = Mathf.Clamp(metres, MinDistance, MaxDistance);

        /// <summary>Wheel notches, + closer: a tenth each.</summary>
        public static void Zoom(float notches) { if (notches != 0f) SetDistance(Distance * Mathf.Pow(0.9f, notches)); }
    }
}
