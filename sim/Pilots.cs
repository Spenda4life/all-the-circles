using System;
using System.Numerics;

namespace AllTheCircles.Sim
{
    /// <summary>
    /// Turns "I want to fly that way" into stick inputs. Bots use it to steer, and the player's mouse aim uses it too,
    /// so both fly by the same rules: roll the target into the lift plane, then pull.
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
            Autopilot.SteerToward(self, dir, ref input);
            if (BurnerHeld) input.Engine = EngineState.Burner;
            else if (BrakeHeld) input.Engine = EngineState.Brake;
            input.FireGun = GunHeld && !FollowOrder;
            input.FireMissile = FireMissilePressed;
            input.Countermeasure = CountermeasurePressed;
            FireMissilePressed = CountermeasurePressed = false;
        }
    }
}
