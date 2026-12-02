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
            float influence = SimMath.InverseLerp(0f, 10f * SimMath.Deg2Rad, angleOff);
            float roll = SimMath.Lerp(wingsLevel, rollToTarget, influence);

            float yaw = SimMath.Clamp(local.X * sens, -1f, 1f);

            input.Pitch = pitch * aggression;
            input.Roll = roll;
            input.Yaw = yaw;
        }
    }

    /// <summary>
    /// The local player's pilot. The Unity layer writes the aim direction and button presses here, and the sim
    /// consumes them on the next tick. Lives in the sim so the same logic can run on a server.
    /// </summary>
    public sealed class MouseAimPilot : IPilot
    {
        public Vector3 AimDirection = SimMath.Forward;
        public float Throttle = 0.85f;
        public float RollOverride; // A/D keys, -1..1
        public bool GunHeld;

        // Presses latched until the next tick consumes them.
        public bool FireMissilePressed, CycleMissilePressed, CycleTargetPressed, FlarePressed, ChaffPressed, AbilityPressed;

        public void Think(World world, Aircraft self, float dt, ref ControlInput input)
        {
            Autopilot.SteerToward(self, AimDirection, ref input);
            if (Math.Abs(RollOverride) > 0.01f) input.Roll = SimMath.Clamp(RollOverride, -1f, 1f);
            input.Throttle = SimMath.Clamp01(Throttle);
            input.FireGun = GunHeld;
            input.FireMissile = FireMissilePressed;
            input.CycleMissile = CycleMissilePressed;
            input.CycleTarget = CycleTargetPressed;
            input.Flare = FlarePressed;
            input.Chaff = ChaffPressed;
            input.Ability = AbilityPressed;
            FireMissilePressed = CycleMissilePressed = CycleTargetPressed = FlarePressed = ChaffPressed = AbilityPressed = false;
        }
    }
}
