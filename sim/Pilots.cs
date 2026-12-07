using System;
using System.Numerics;
using AllTheCircles.Sim.Flight;

namespace AllTheCircles.Sim
{
    /// <summary>
    /// Turns "I want to fly that way, at this speed" into the same stick and throttle a player uses. The fly-by-wire
    /// does the rest, so a bot flies the same physics with the same limits as a person.
    /// </summary>
    public static class Autopilot
    {
        private const float RollGain = 4.5f;  // 1/s: roll rate asked per radian of bank error
        private const float TurnGain = 2.2f;  // 1/s: turn rate asked per radian of nose error
        private const float PushWithin = 12f * SimMath.Deg2Rad; // a target this little below the nose is pushed to, not rolled to
        private const float PulloutG = 0.8f;      // share of the available g a pull-out is planned at: room for lag and the roll
        private const float PulloutReaction = 0.5f; // s on the present path before the pull starts
        private const float PulloutProjection = 1.5f; // s at most that the present curve is carried on to find the dive the pull starts from
        private const float PulloutSoftZone = 2f;   // x MinClearance: inside this pull-out margin a dive may not get steeper

        /// <summary>The stick deflection that, after the flight computer's stick curve, asks for <paramref name="x"/> of full.</summary>
        private static float Unshape(float x, float expo) => MathF.Sign(x) * MathF.Pow(Math.Min(Math.Abs(x), 1f), 1f / Math.Max(expo, 0.1f));

        /// <summary>
        /// Roll the wanted direction into the lift plane and pull, no harder than <paramref name="maxG"/>. Close to the nose
        /// the wings come level and small errors are pulled, pushed or yawed out.
        /// </summary>
        public static void Steer(Aircraft a, Vector3 worldDir, ref ControlInput input, float maxG = float.MaxValue)
        {
            var b = a.Body;
            var fbw = b.Fbw;
            worldDir = SimMath.SafeNormalize(worldDir, a.Forward);
            Vector3 local = Vector3.Transform(worldDir, Quaternion.Conjugate(a.Rotation)); // x right, y up, z forward
            float off = SimMath.Angle(SimMath.Forward, local);

            float bank = MathF.Atan2(-a.Right.Y, a.Up.Y);           // right wing down is positive
            bool steep = Math.Abs(a.Forward.Y) > 0.85f;             // near vertical "level" means nothing
            float toTarget = MathF.Atan2(local.X, local.Y);         // roll that puts the target straight up in the canopy
            bool push = local.Y < 0f && local.Z > 0f && off < PushWithin;
            float level = steep ? 0f : -bank;
            float rollErr = push ? level : SimMath.Lerp(level, toTarget, SimMath.InverseLerp(1.5f * SimMath.Deg2Rad, 6f * SimMath.Deg2Rad, off));
            if (rollErr > MathF.PI) rollErr -= 2f * MathF.PI;
            if (rollErr < -MathF.PI) rollErr += 2f * MathF.PI;

            float q = 0.5f * Atmosphere.Density(a.Altitude) * b.Speed * b.Speed;
            float rollScale = fbw.RollRate * (0.45f + 0.55f * SimMath.Clamp01(q / 4000f));
            input.Roll = Unshape(SimMath.Clamp(rollErr * RollGain / Math.Max(rollScale, 0.1f), -1f, 1f), fbw.StickExpo);

            // Pull: the nose error in the lift plane, asked as a turn rate, turned into g. Less while the wings are still rolling.
            float v = Math.Max(b.Speed, 40f);
            float inPlane = MathF.Atan2(local.Y, local.Z);
            float across = MathF.Sqrt(local.X * local.X + local.Y * local.Y);
            float aligned = across > 1e-4f ? Math.Max(0f, local.Y / across) : 1f;
            if (local.Z < 0f) inPlane = MathF.PI * 0.5f; // behind: pull as hard as allowed
            float hold = SimMath.Clamp(a.Up.Y, 0.3f, 1.2f);
            float gTop = Math.Min(maxG, fbw.MaxG);
            float want = TurnGain * inPlane * v / SimMath.G;
            float pitch;
            if (push)
                pitch = -Math.Min(1f, -want / Math.Max(hold - fbw.MinG, 0.5f));
            else
                pitch = SimMath.Clamp(want * (0.25f + 0.75f * aligned) / Math.Max(fbw.MaxG - hold, 0.5f), 0f, (gTop - hold) / Math.Max(fbw.MaxG - hold, 0.5f));
            input.Pitch = Unshape(SimMath.Clamp(pitch, -1f, 1f), fbw.StickExpo);

            // Rudder finishes the last degree with the wings level.
            input.Yaw = off < 3f * SimMath.Deg2Rad ? SimMath.Clamp(local.X * 40f, -1f, 1f) : 0f;
        }

        /// <summary>Throttle for a speed. Without <paramref name="burner"/> it stops at full dry power.</summary>
        public static void HoldSpeed(Aircraft a, float speed, ref ControlInput input, bool burner)
        {
            float err = speed - a.Speed;
            input.Throttle = SimMath.Clamp(0.25f + err * 0.025f, -1f, burner ? 1f : 0.6f); // too fast: idle, there's no brake
        }

        /// <summary>
        /// Keeps a wanted direction out of the ground, the arena edge and the stall. Looks along the flight path for the next
        /// few seconds and pulls up early when it would pass too close to the ground; in a dive it also works out how much
        /// height a full pull-out costs at this speed and starts it in time. Near the ground <paramref name="maxG"/> is raised
        /// to the airframe's limit: a cruise or extend cap on the pull must never fly a jet into a hill. Close to needing a
        /// pull-out a dive may get no steeper, and a slow jet low down unloads to get its speed back.
        /// </summary>
        public static Vector3 ApplySafety(World w, Aircraft me, Vector3 desired, ref float maxG)
        {
            desired = SimMath.SafeNormalize(desired, me.Forward);
            float fullG = me.Body.Fbw.MaxG;
            // A dive is safe only while there is room to pull out of it at the g this speed allows.
            float pullout = PulloutMargin(w, me);
            if (pullout < SimConfig.MinClearance)
            {
                Vector3 level = PulloutHeading(me, desired);
                Vector3 climb = Vector3.Normalize(level * 0.6f + new Vector3(0, 0.8f, 0));
                float urgency = SimMath.Clamp01((SimConfig.MinClearance - pullout) / (SimConfig.MinClearance * 0.5f));
                if (desired.Y < climb.Y) desired = SimMath.SafeNormalize(Vector3.Lerp(desired, climb, Math.Max(urgency, 0.6f)), climb);
                maxG = Math.Max(maxG, fullG);
            }
            else if (pullout < SimConfig.MinClearance * PulloutSoftZone)
            {
                // Getting close: no steeper than the present path, more firmly the closer. A jet that rolled over and pushed
                // into a vertical dive here used up the margin faster than the pull-out could be started (#60).
                float pathY = me.Velocity.Y / Math.Max(me.Speed, 1f);
                if (desired.Y < pathY)
                {
                    float y = SimMath.Lerp(desired.Y, pathY, SimMath.InverseLerp(SimConfig.MinClearance * PulloutSoftZone, SimConfig.MinClearance, pullout));
                    desired = SimMath.SafeNormalize(SimMath.Flat(desired), SimMath.Flat(me.Forward)) * MathF.Sqrt(Math.Max(0f, 1f - y * y)) + new Vector3(0, y, 0);
                }
            }
            // Two guesses at where we will be: straight on, and still turning as now (for a few seconds).
            Vector3 v = me.Velocity, acc = me.Acceleration;
            float worst = float.MaxValue, when = 0f;
            for (float t = 0f; t <= 9f; t += 1f)
            {
                float bend = Math.Min(t, 4f);
                Vector3 straight = me.Position + v * t;
                Vector3 curved = straight + acc * (0.5f * bend * bend);
                float c = Math.Min(straight.Y - w.Surface(straight), curved.Y - w.Surface(curved));
                if (c < worst) { worst = c; when = t; }
            }
            float floor = SimConfig.MinClearance;
            if (worst < floor)
            {
                float urgency = SimMath.Clamp01((floor - worst) / floor + (9f - when) / 18f);
                Vector3 up = (me.Forward.Y < -0.5f ? PulloutHeading(me, desired) : SimMath.SafeNormalize(SimMath.Flat(desired), SimMath.Flat(me.Forward))) * 0.6f + new Vector3(0, 0.8f, 0);
                if (desired.Y < up.Y || urgency > 0.5f)
                    desired = SimMath.SafeNormalize(Vector3.Lerp(desired, Vector3.Normalize(up), urgency), up);
                if (urgency > 0.3f) maxG = Math.Max(maxG, SimMath.Lerp(maxG, fullG, SimMath.InverseLerp(0.3f, 0.7f, urgency)));
            }
            // Stay inside the arena.
            float r = SimMath.Flat(me.Position).Length();
            if (r > SimConfig.ArenaRadius * 0.85f)
            {
                Vector3 home = SimMath.SafeNormalize(-SimMath.Flat(me.Position), SimMath.Forward);
                float t = SimMath.InverseLerp(SimConfig.ArenaRadius * 0.85f, SimConfig.ArenaRadius * 0.97f, r);
                desired = SimMath.SafeNormalize(Vector3.Lerp(desired, home + new Vector3(0, desired.Y, 0), t), home);
            }
            if (me.Altitude > SimConfig.ServiceCeiling && desired.Y > 0) desired = Vector3.Normalize(SimMath.Flat(desired) + new Vector3(0, -0.1f, 0));
            // Too slow to climb: level off and let the speed come back.
            if (me.Speed < me.BestTurnSpeed * 0.55f && desired.Y > -0.1f && worst > floor)
                desired = SimMath.SafeNormalize(SimMath.Flat(desired), me.Forward) + new Vector3(0, -0.2f, 0);
            // Slow and low: unload. At the alpha limit far under the best turn speed the drag is more than dry thrust, the
            // speed only bleeds, and a jet that hung there in a slow fight ended up mushing into a slope it couldn't out-climb
            // (#60). The cap is the lift of an alpha that shrinks with the speed, from the limit at SlowUnloadShare of the best
            // turn speed to SlowUnloadAlpha of it at three quarters of that, never under 1 g; not while a pull-out is due or the
            // ground is close ahead, where only the most lift will do.
            float slow = me.Speed / Math.Max(me.BestTurnSpeed, 1f);
            if (slow < SimConfig.SlowUnloadShare && me.Altitude - w.Surface(me.Position) < SimConfig.SlowUnloadHeight
                && pullout >= SimConfig.MinClearance && worst >= floor)
            {
                float share = SimMath.Lerp(SimConfig.SlowUnloadAlpha, 1f, SimMath.InverseLerp(SimConfig.SlowUnloadShare * 0.75f, SimConfig.SlowUnloadShare, slow));
                maxG = Math.Min(maxG, Math.Max(1f, LiftG(me, me.Body.Fbw.MaxAlpha * share)));
            }
            return SimMath.SafeNormalize(desired, me.Forward);
        }

        /// <summary>The load factor the wing gives at <paramref name="alpha"/> at the present speed and height.</summary>
        public static float LiftG(Aircraft me, float alpha)
        {
            var b = me.Body;
            float q = 0.5f * Atmosphere.Density(me.Altitude) * b.Speed * b.Speed;
            return q * b.Frame.WingArea * b.LiftCoefficient(alpha) / (b.Mass * SimMath.G);
        }

        /// <summary>
        /// Which way to come out of a dive. Steep down, neither the nose's heading nor the wanted one means much (both
        /// swing about as the jet rolls or the target moves, and a pull-out chasing them corkscrews into the ground), so
        /// the pull goes through the canopy, the way the jet already lifts.
        /// </summary>
        private static Vector3 PulloutHeading(Aircraft me, Vector3 desired) =>
            SimMath.SafeNormalize(SimMath.Flat(me.Forward) + SimMath.Flat(me.Up) * Math.Max(0f, -me.Forward.Y), SimMath.Flat(desired));

        /// <summary>
        /// Height left over the ground if the jet started pulling out of its dive now: reaction and roll-out time on the
        /// present path (or the steeper one it is curving into), then a circular pull at 80% of the g this speed allows (full
        /// g at or above corner speed, less below it), over the highest ground under that arc, both along the path and the
        /// way the pull goes. Large when level or climbing.
        /// </summary>
        public static float PulloutMargin(World w, Aircraft me)
        {
            float v = me.Speed;
            if (v < 1f) return float.MaxValue;
            var fbw = me.Body.Fbw;
            // Wings to roll the right way up first: up to half a turn at the roll rate, plus a moment to react.
            float rollOut = MathF.Acos(SimMath.Clamp(me.Up.Y, -1f, 1f)) / Math.Max(fbw.RollRate, 0.5f);
            float lag = PulloutReaction + rollOut;
            // The dive the pull will start from: a jet pulling over the top or through a split-S keeps steepening while it
            // reacts and rolls, so the worse of the present path and the one it is curving into (#60).
            float sinDive = -me.Velocity.Y / v;
            Vector3 coming = me.Velocity + me.Acceleration * Math.Min(lag, PulloutProjection);
            float comingSpeed = coming.Length();
            if (comingSpeed > 1f) sinDive = Math.Max(sinDive, -coming.Y / comingSpeed);
            if (sinDive < 0.05f) return float.MaxValue;
            float cosDive = MathF.Sqrt(Math.Max(0f, 1f - sinDive * sinDive));
            float corner = Math.Max(me.BestTurnSpeed, 1f);
            float n = PulloutG * fbw.MaxG * Math.Min(1f, v * v / (corner * corner));
            float radius = v * v / (SimMath.G * Math.Max(n - 1f, 0.5f)); // at the bottom gravity works against the pull
            float lost = v * sinDive * lag + radius * (1f - cosDive);
            float reach = v * cosDive * lag + radius * sinDive + v * 1.5f; // and a little level flight past the bottom
            // The ground under the way the path is heading and under the way the pull will go: steep down the two differ (the
            // pull goes through the canopy, PulloutHeading), and a slope on the canopy side is the one the jet climbs into (#60).
            Vector3 flat = SimMath.SafeNormalize(SimMath.Flat(me.Velocity), SimMath.Flat(me.Forward));
            Vector3 pull = PulloutHeading(me, flat);
            float ground = w.Surface(me.Position);
            for (float d = Terrain.Cell; d <= reach; d += Terrain.Cell)
                ground = Math.Max(ground, Math.Max(w.Surface(me.Position + flat * d), w.Surface(me.Position + pull * d)));
            return me.Position.Y - lost - ground;
        }
    }

    /// <summary>
    /// The local player's pilot. The Godot layer writes the stick and buttons here and the sim reads them on the next tick.
    /// While the map is open it flies the standing order instead, never on the burner.
    /// </summary>
    public sealed class PlayerPilot : IPilot
    {
        public ControlInput Stick;
        public bool FollowOrder;
        public bool GunHeld;
        public bool FireMissilePressed; // latched until the next tick reads it

        public void Think(World world, Aircraft self, float dt, ref ControlInput input)
        {
            input = new ControlInput();
            if (FollowOrder)
            {
                float maxG = 4f;
                Vector3 dir = Autopilot.ApplySafety(world, self, OrderPilot.Fly(world, self, out float speed), ref maxG);
                Autopilot.Steer(self, dir, ref input, maxG);
                Autopilot.HoldSpeed(self, speed, ref input, burner: false);
            }
            else
            {
                input.Pitch = Stick.Pitch;
                input.Roll = Stick.Roll;
                input.Yaw = Stick.Yaw;
                input.Throttle = Stick.Throttle;
                input.FireGun = GunHeld;
            }
            input.FireMissile = FireMissilePressed;
            FireMissilePressed = false;
        }
    }
}
