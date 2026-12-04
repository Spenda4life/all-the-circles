using System;
using System.Numerics;

namespace AllTheCircles.Sim
{
    /// <summary>
    /// Turns "I want to fly that way" into stick inputs. Bots roll the target into the lift plane and pull.
    /// The player's mouse aim does the same in a hard turn, but otherwise keeps the wings level.
    /// </summary>
    public static class Autopilot
    {
        public static void SteerToward(Aircraft a, Vector3 worldDir, ref ControlInput input, float aggression = 1f)
        {
            worldDir = SimMath.SafeNormalize(worldDir, a.Forward);
            Quaternion inv = Quaternion.Inverse(a.Rotation);
            Vector3 local = Vector3.Transform(worldDir, inv); // x right, y up, z forward

            float angleOff = SimMath.Angle(SimMath.Forward, local);
            const float sens = 10f; // high gain: the flight model has no rotational inertia, so this stays stable

            // Pull toward the target when it's above the nose. Push only gently (negative g is weak).
            float pitch = SimMath.Clamp(local.Y * sens, -0.35f, 1f);
            if (local.Z < 0 && local.Y >= 0) pitch = 1f;

            // Aggressive roll puts the target straight "up" in the canopy. Near the nose, level the wings instead.
            float rollToTarget = SimMath.Clamp(MathF.Atan2(local.X, Math.Max(local.Y, -1f)) * 1.5f, -1f, 1f);
            float wingsLevel = SimMath.Clamp(a.Right.Y * 2f, -1f, 1f); // right wing high → roll right
            float influence = SimMath.InverseLerp(0f, 2.5f * SimMath.Deg2Rad, angleOff);
            float roll = SimMath.Lerp(wingsLevel, rollToTarget, influence);

            float yaw = SimMath.Clamp(local.X * sens, -1f, 1f);

            input.Pitch = pitch * aggression;
            input.Roll = roll;
            input.Yaw = yaw;
        }

        // Mouse-aim feel. Radians.
        private const float PushLimit = 0.45f; // aim this far below the nose is pushed to; past it, roll inverted and pull

        /// <summary>
        /// The player's version: the wings always want to be level. Bank grows with how far the aim is off the nose, so
        /// small corrections barely tip the wings, a hard turn banks fully, and a still mouse rolls upright from any attitude.
        /// </summary>
        public static void SteerSelfLevelling(Aircraft a, Vector3 worldDir, ref ControlInput input)
        {
            worldDir = SimMath.SafeNormalize(worldDir, a.Forward);
            Vector3 local = Vector3.Transform(worldDir, Quaternion.Inverse(a.Rotation));
            float angleOff = SimMath.Angle(SimMath.Forward, local);
            const float sens = 10f;

            // Where the lift should point: up, plus the direction the aim is off the nose.
            Vector3 fwd = a.Forward;
            Vector3 up = SimMath.Up - fwd * fwd.Y; // shrinks to nothing in a vertical climb, where "level" means nothing
            Vector3 error = SimMath.SafeNormalize(worldDir - fwd * Vector3.Dot(worldDir, fwd), a.Up) * angleOff;
            float upLength = up.Length();
            if (upLength > 1e-3f)
            {
                Vector3 u = up / upLength;
                float below = -Vector3.Dot(error, u);
                if (below > 0f)
                {
                    // A shallow dive is a push, not a roll. Pushing while banked drifts the wrong way, so bank less too.
                    float pushed = Math.Min(below, PushLimit), rest = angleOff - pushed * pushed / Math.Max(angleOff, 1e-4f);
                    error = (error + u * pushed) * (rest / Math.Max(angleOff, 1e-4f));
                }
            }
            float errorSize = error.Length();
            Vector3 lift = up + error * (errorSize / (SimConfig.LevelAngle * SimConfig.LevelAngle));
            float x = Vector3.Dot(lift, a.Right), y = Vector3.Dot(lift, a.Up);
            input.Roll = x * x + y * y > 1e-8f ? SimMath.Clamp(MathF.Atan2(x, y) * 1.5f, -1f, 1f) : 0f;

            float push = angleOff < PushLimit * 1.5f ? -1f : -0.35f;
            input.Pitch = local.Z < 0 && local.Y >= 0 ? 1f : SimMath.Clamp(local.Y * sens, push, 1f);
            input.Yaw = SimMath.Clamp(local.X * sens * 4f, -1f, 1f); // rudder finishes the last degree with the wings level
        }
    }

    /// <summary>
    /// The local player's pilot. The Godot layer writes the aim direction and button presses here, and the sim
    /// consumes them on the next tick. While the map is open it flies the standing order instead.
    /// </summary>
    public sealed class MouseAimPilot : IPilot
    {
        public Vector3 AimDirection = SimMath.Forward;
        public bool FollowOrder;
        public bool BurnerHeld, BrakeHeld, GunHeld;

        // Presses latched until the next tick consumes them.
        public bool FireMissilePressed, CountermeasurePressed;

        public void Think(World world, Aircraft self, float dt, ref ControlInput input)
        {
            input = new ControlInput();
            Vector3 dir = AimDirection;
            if (FollowOrder)
            {
                dir = BotBrain.ApplySafety(self, OrderPilot.Fly(world, self, out var engine));
                // On the map only the formation brake is automatic: burning is always the player's call.
                input.Engine = engine == EngineState.Burner ? EngineState.Cruise : engine;
            }
            Autopilot.SteerSelfLevelling(self, dir, ref input);
            if (BurnerHeld) input.Engine = EngineState.Burner;
            else if (BrakeHeld) input.Engine = EngineState.Brake;
            input.FireGun = GunHeld && !FollowOrder;
            input.FireMissile = FireMissilePressed;
            input.Countermeasure = CountermeasurePressed;
            FireMissilePressed = CountermeasurePressed = false;
        }
    }
}
