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
        /// <summary>
        /// Straight on, at this height or the lowest it may hold, for a player who isn't at the stick. A little under cruise
        /// when wingmen follow, so the formation can catch up.
        /// </summary>
        public static Vector3 HoldCourse(World w, Aircraft a, out float speed)
        {
            speed = SimConfig.CruiseSpeed * (Formation.HasFollowers(w, a) ? 0.93f : 1f);
            Vector3 ahead = SimMath.SafeNormalize(SimMath.Flat(a.Forward), SimMath.Forward);
            return HoldAltitude(w, a, ahead, Math.Max(a.Altitude, SimConfig.HoldCourseFloor));
        }

        /// <summary>Climb or descend toward an altitude, never lower than the ground ahead allows.</summary>
        public static Vector3 HoldAltitude(World w, Aircraft a, Vector3 heading, float altitude)
        {
            Vector3 flat = SimMath.SafeNormalize(SimMath.Flat(heading), SimMath.Forward);
            return HoldOver(a, flat, altitude, GroundTo(w, a.Position, flat, HoldLookAhead));
        }

        private static Vector3 HoldOver(Aircraft a, Vector3 flat, float altitude, float ground)
        {
            altitude = Math.Max(altitude, ground + BotNumbers.Now.MinClearance + 150f);
            float climb = SimMath.Clamp((altitude - a.Altitude) / 2500f, -0.3f, 0.3f);
            return Vector3.Normalize(new Vector3(flat.X, climb, flat.Z));
        }

        /// <summary>
        /// Climb or descend toward a height over the ground: the highest ground on the way, so a jet crossing a range is over
        /// the peaks by that much, not only over the valley it is in (owner, 2026-12-22: bots go by height above ground).
        /// </summary>
        public static Vector3 HoldHeight(World w, Aircraft a, Vector3 heading, float height)
        {
            Vector3 flat = SimMath.SafeNormalize(SimMath.Flat(heading), SimMath.Forward);
            float ground = GroundTo(w, a.Position, flat, HoldLookAhead);
            return HoldOver(a, flat, Math.Min(ground + height, SimConfig.ServiceCeiling), ground);
        }

        /// <summary>
        /// The height a jet has to work with: over the highest ground under it and along its path for the next
        /// <see cref="SimConfig.RoomTime"/> seconds, so a slope it is flying toward counts before it is underneath.
        /// </summary>
        public static float Room(World w, Aircraft me)
        {
            // Asked several times a tick with nothing moved in between: the answer is kept, with all it follows from.
            ref var kept = ref me.RoomKept;
            if (kept.Ground == w.Terrain && kept.At == me.Position && kept.Velocity == me.Velocity && kept.Rotation == me.Rotation) return kept.Room;
            float room = me.Altitude - GroundTo(w, me.Position, SimMath.SafeNormalize(SimMath.Flat(me.Velocity), SimMath.Flat(me.Forward)), SimMath.Flat(me.Velocity).Length() * BotNumbers.Now.RoomTime);
            kept = new RoomAnswer { Ground = w.Terrain, At = me.Position, Velocity = me.Velocity, Rotation = me.Rotation, Room = room };
            return room;
        }

        /// <summary>What <see cref="Room"/> last answered for a jet, and what for.</summary>
        internal struct RoomAnswer { public Terrain Ground; public Vector3 At, Velocity; public Quaternion Rotation; public float Room; }

        /// <summary>The highest ground from here to <paramref name="reach"/> m along a level direction.</summary>
        private static float GroundTo(World w, Vector3 from, Vector3 dir, float reach)
        {
            float ground = Eyes.Ground(w, from);
            for (float d = GroundStep; d <= reach; d += GroundStep) ground = Math.Max(ground, Eyes.Ground(w, from + dir * d));
            return ground;
        }

        private const float HoldLookAhead = 6000f; // m ahead that holding a height looks for ground
        private const float GroundStep = 100f;     // m between looks: two cells of the height grid, no ridge is narrower
        private const float PushWithin = 12f * SimMath.Deg2Rad; // a target this little below the nose is pushed to, not rolled to
        private const float SamLookAhead = SimConfig.SamWarn;  // s: bots keep out of the SAM sites' reach as it will be this far ahead...
        private const float SamLead = 3f;       // ...from where they will be this far ahead on their present path
        private const float FineAimTime = 0.5f;  // s: close to the nose, a sideways error is turned out in about this long...
        private const float FineAimBank = 30f * SimMath.Deg2Rad; // ...by a bank toward it of no more than this (no rudder, #115)
        private const float PulloutG = 0.8f;      // share of the available g a pull-out is planned at: room for lag and the roll
        private const float PulloutReaction = 0.5f; // s on the present path before the pull starts
        private const float PulloutProjection = 1.5f; // s at most that the present curve is carried on to find the dive the pull starts from
        private const float PulloutSoftZone = 2f;   // x MinClearance: inside this pull-out margin a dive may not get steeper

        /// <summary>The stick deflection that, after the flight computer's stick curve, asks for <paramref name="x"/> of full.</summary>
        private static float Unshape(float x, float expo) => MathF.Sign(x) * MathF.Pow(Math.Min(Math.Abs(x), 1f), 1f / Math.Max(expo, 0.1f));

        /// <summary>
        /// Roll the wanted direction into the lift plane and pull, no harder than <paramref name="maxG"/>. Close to the nose
        /// the wings come nearly level and small errors are pulled or pushed out, or banked out sideways. The pull stops at
        /// <see cref="FlyByWire.WorkAlpha"/> unless it is <paramref name="deep"/>.
        /// </summary>
        public static void Steer(Aircraft a, Vector3 worldDir, ref ControlInput input, float maxG = float.MaxValue, bool deep = false, bool fine = false)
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
            // Close to the nose there is no rudder to slide it the last degree sideways (#115): bank a little toward the error
            // instead, so the lift curves the path across, as much as turns it out in about FineAimTime.
            float sideways = MathF.Atan2(local.X, Math.Max(local.Z, 1e-3f));
            float fineBank = MathF.Atan(sideways * Math.Max(b.Speed, 40f) / (SimMath.G * (fine ? BotNumbers.Now.ShotBankTime : FineAimTime)));
            float level = steep ? 0f : -bank + SimMath.Clamp(fineBank, -(fine ? BotNumbers.Now.ShotBank : FineAimBank), fine ? BotNumbers.Now.ShotBank : FineAimBank);
            float rollErr = push ? level : SimMath.Lerp(level, toTarget, SimMath.InverseLerp((fine ? BotNumbers.Now.ShotRollFrom : 1.5f) * SimMath.Deg2Rad, (fine ? BotNumbers.Now.ShotRollFull : 6f) * SimMath.Deg2Rad, off));
            if (rollErr > MathF.PI) rollErr -= 2f * MathF.PI;
            if (rollErr < -MathF.PI) rollErr += 2f * MathF.PI;
            // On its back with the target above the horizon (rolling upright to climb, or out of a dive), half a turn either
            // way is the same roll: keep rolling the way the wings already go. Picked afresh each tick, the way flipped with
            // the smallest wobble, the wings stopped on their back, and the pull went on into the ground (#71).
            if (a.Up.Y < 0f && worldDir.Y >= 0f && Math.Abs(rollErr) > 0.8f * MathF.PI && b.RollRate * rollErr < 0f && Math.Abs(b.RollRate) > 0.2f)
                rollErr -= MathF.Sign(rollErr) * 2f * MathF.PI;

            float q = 0.5f * Atmosphere.Density(a.Altitude) * b.Speed * b.Speed;
            float rollScale = fbw.RollRate * (0.45f + 0.55f * SimMath.Clamp01(q / 4000f));
            input.Roll = Unshape(SimMath.Clamp(rollErr * (fine ? BotNumbers.Now.ShotRoll : BotNumbers.Now.RollGain) / Math.Max(rollScale, 0.1f), -1f, 1f), fbw.StickExpo);

            // Pull: the nose error in the lift plane, asked as a turn rate, turned into g. Less while the wings are still rolling.
            float v = Math.Max(b.Speed, 40f);
            float inPlane = MathF.Atan2(local.Y, local.Z);
            float across = MathF.Sqrt(local.X * local.X + local.Y * local.Y);
            float aligned = across > 1e-4f ? Math.Max(0f, local.Y / across) : 1f;
            if (local.Z < 0f) inPlane = MathF.PI * 0.5f; // behind: pull as hard as allowed
            float hold = SimMath.Clamp(a.Up.Y, 0.3f, 1.2f);
            float gTop = Math.Min(maxG, fbw.MaxG);
            float want = (fine ? BotNumbers.Now.ShotGain : BotNumbers.Now.TurnGain) * inPlane * v / SimMath.G;
            float pitch;
            if (push)
                pitch = -Math.Min(1f, -want / Math.Max(hold - fbw.MinG, 0.5f));
            else
                pitch = SimMath.Clamp(want * (BotNumbers.Now.PullRolling + (1f - BotNumbers.Now.PullRolling) * aligned) / Math.Max(fbw.MaxG - hold, 0.5f), 0f, (gTop - hold) / Math.Max(fbw.MaxG - hold, 0.5f));
            // A jet with a deeper alpha limit than is worth holding: the stick for the lift at WorkAlpha and no more, forward of
            // centre when slow, where even level flight asks for a deeper alpha. Held there on full burner the jet got no speed
            // back and sank into the ground.
            if (!deep && b.WorkAlpha < b.PullLimit)
            {
                float centred = b.HoldG(), more = LiftG(a, b.WorkAlpha) - centred;
                pitch = Math.Min(pitch, more / Math.Max(more < 0f ? centred - fbw.MinG : fbw.MaxG - centred, 0.5f));
            }
            input.Pitch = Unshape(SimMath.Clamp(pitch, -1f, 1f), fbw.StickExpo);
            // Stalled: hands off, and let the nose fall and the speed come back. Pulling would only hold it in the stall.
            if (b.InStall) { input.Pitch = 0f; input.Roll = 0f; }
        }

        /// <summary>Throttle for a speed. Without <paramref name="burner"/> it stops at full dry power.</summary>
        public static void HoldSpeed(Aircraft a, float speed, ref ControlInput input, bool burner)
        {
            float err = speed - a.Speed;
            input.Throttle = SimMath.Clamp(0.25f + err * 0.025f, -1f, burner ? 1f : 0.6f); // too fast: idle, which BotHands gives as cruise power
        }

        /// <summary>
        /// Keeps a wanted direction out of the ground, the arena edge and the stall. Looks along the flight path for the next
        /// few seconds and pulls up early when it would pass too close to the ground; in a dive it also works out how much
        /// height a full pull-out costs at this speed and starts it in time. Near the ground <paramref name="maxG"/> is raised
        /// to the airframe's limit: a cruise or extend cap on the pull must never fly a jet into a hill. Close to needing a
        /// pull-out a dive may get no steeper, and a slow jet low down unloads to get its speed back. Under
        /// <paramref name="slowest"/> (share of the best turn speed) a jet stops climbing, however high it is.
        /// </summary>
        public static Vector3 ApplySafety(World w, Aircraft me, Vector3 desired, ref float maxG, float slowest = SimConfig.SlowLevelShare)
        {
            desired = SimMath.SafeNormalize(desired, me.Forward);
            float fullG = me.Body.Fbw.MaxG;
            // A dive is safe only while there is room to pull out of it at the g this speed allows.
            float pullout = PulloutMargin(w, me);
            bool watch = BotNumbers.Now.GroundLead > 0f;
            if (watch) { }
            else if (pullout < BotNumbers.Now.MinClearance)
            {
                Vector3 level = PulloutHeading(me, desired);
                Vector3 climb = Vector3.Normalize(level * 0.6f + new Vector3(0, 0.8f, 0));
                float urgency = SimMath.Clamp01((BotNumbers.Now.MinClearance - pullout) / (BotNumbers.Now.MinClearance * 0.5f));
                if (desired.Y < climb.Y) desired = SimMath.SafeNormalize(Vector3.Lerp(desired, climb, Math.Max(urgency, 0.6f)), climb);
                maxG = Math.Max(maxG, fullG);
            }
            else if (pullout < BotNumbers.Now.MinClearance * PulloutSoftZone)
            {
                // Getting close: no steeper than the present path, more firmly the closer. A jet that rolled over and pushed
                // into a vertical dive here used up the margin faster than the pull-out could be started (#60).
                float pathY = me.Velocity.Y / Math.Max(me.Speed, 1f);
                if (desired.Y < pathY)
                {
                    float y = SimMath.Lerp(desired.Y, pathY, SimMath.InverseLerp(BotNumbers.Now.MinClearance * PulloutSoftZone, BotNumbers.Now.MinClearance, pullout));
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
                float c = Math.Min(straight.Y - Eyes.Ground(w, straight), curved.Y - Eyes.Ground(w, curved));
                if (c < worst) { worst = c; when = t; }
            }
            float floor = watch ? BotNumbers.Now.GroundMiss : BotNumbers.Now.MinClearance;
            float slow = me.Speed / Math.Max(me.BestTurnSpeed, 1f);
            // Slow among hills: a pull-up at the alpha limit only bleeds the speed, and on dry power a jet that zoomed up a
            // slope like that, time and again, ran out of speed and mushed into it (#71). With the ground close ahead, or the
            // way it wants to go leading into ground its speed can't zoom over, it flies level toward lower ground instead
            // and lets the speed come back; it climbs only if no way is lower. Not in a dive: that is the pull-out's.
            Vector3 away = default;
            bool escaping = !watch && (slow < BotNumbers.Now.SlowEscapeShare || me.Speed < BotNumbers.Now.SlowEscapeSpeed) && me.Velocity.Y > -EscapeDive * me.Speed
                && EscapeHeading(w, me, desired, floor, worst < floor, out away);
            if (escaping)
            {
                // A level turn: the autopilot rolls the target into the lift plane, and a target on the horizon off to the
                // side asks for a bank so steep that slow, with little lift, the jet sinks through the turn. Raised above the
                // horizon by the bank the lift can hold level (0.9 of it), the turn keeps its height.
                float n = Math.Min(fullG, LiftG(me, me.Body.WorkAlpha));
                float bank = Math.Clamp(0.9f * MathF.Acos(1f / Math.Max(n, 1.02f)), 10f * SimMath.Deg2Rad, 75f * SimMath.Deg2Rad);
                Vector3 flatVel = SimMath.SafeNormalize(SimMath.Flat(me.Velocity), SimMath.Flat(me.Forward));
                float off = SimMath.Angle(flatVel, away);
                desired = SimMath.SafeNormalize(away + new Vector3(0, MathF.Sin(Math.Min(off, MathF.PI * 0.5f)) / MathF.Tan(bank), 0), away);
                maxG = Math.Max(maxG, fullG);
            }
            else if (worst < floor && !watch)
            {
                float urgency = SimMath.Clamp01((floor - worst) / floor + (9f - when) / 18f);
                Vector3 up = (me.Forward.Y < -0.5f ? PulloutHeading(me, desired) : SimMath.SafeNormalize(SimMath.Flat(desired), SimMath.Flat(me.Forward))) * 0.6f + new Vector3(0, 0.8f, 0);
                if (desired.Y < up.Y || urgency > 0.5f)
                    desired = SimMath.SafeNormalize(Vector3.Lerp(desired, Vector3.Normalize(up), urgency), up);
                if (urgency > 0.3f) maxG = Math.Max(maxG, SimMath.Lerp(maxG, fullG, SimMath.InverseLerp(0.3f, 0.7f, urgency)));
            }
            // Slow with the ground near, no climb is steeper than the speed can pay for: asked for more, the jet stood on its
            // tail at the alpha limit, bled to half its flying speed and sank into the mountain it was climbing away from.
            // Slower still it trades some of its height for speed, while there is height to trade.
            float height = Room(w, me);
            if (slow < BotNumbers.Now.SlowClimbShare && height < BotNumbers.Now.SlowUnloadHeight && pullout >= floor * 0.5f)
            {
                float paid = SimMath.Lerp(-BotNumbers.Now.SlowSink, BotNumbers.Now.SlowClimb, SimMath.InverseLerp(BotNumbers.Now.SlowClimbShare * 0.5f, BotNumbers.Now.SlowClimbShare, slow));
                if (paid < 0f) paid *= SimMath.InverseLerp(50f, 200f, Math.Min(height, worst));
                if (desired.Y > paid)
                    desired = SimMath.SafeNormalize(SimMath.Flat(desired), SimMath.SafeNormalize(SimMath.Flat(me.Velocity), SimMath.Forward)) * MathF.Sqrt(1f - paid * paid) + new Vector3(0, paid, 0);
            }
            // Stay out of the SAM sites' reach. With a missile about to hit, dodging it comes first.
            float push = SamPush(w, me, out Vector3 home);
            if (me.Incoming != null && me.IncomingTime < BotNumbers.Now.BotDefendTime) push *= 0.3f;
            push *= push >= 1f ? BotNumbers.Now.SamLast : BotNumbers.Now.SamShy;
            if (push > 0f)
            {
                desired = SimMath.SafeNormalize(Vector3.Lerp(desired, home + new Vector3(0, desired.Y, 0), push), home);
                maxG = Math.Max(maxG, SimMath.Lerp(maxG, fullG * 0.7f, push));
            }
            if (me.Altitude > SimConfig.ServiceCeiling && desired.Y > 0) desired = Vector3.Normalize(SimMath.Flat(desired) + new Vector3(0, -0.1f, 0));
            // Too slow to climb: level off and let the speed come back.
            if (me.Speed < me.BestTurnSpeed * slowest && desired.Y > -0.1f && worst > floor)
                desired = SimMath.SafeNormalize(SimMath.Flat(desired), me.Forward) + new Vector3(0, -0.2f, 0);
            // Slow and low: unload. At the alpha limit far under the best turn speed the drag is more than dry thrust, the
            // speed only bleeds, and a jet that hung there in a slow fight ended up mushing into a slope it couldn't out-climb
            // (#60). The cap is the lift of an alpha that shrinks with the speed, from the limit at SlowUnloadShare of the best
            // turn speed to SlowUnloadAlpha of it at three quarters of that, never under 1 g; not while a pull-out is due or the
            // ground is close ahead, where only the most lift will do.
            if (slow < BotNumbers.Now.SlowUnloadShare && Room(w, me) < BotNumbers.Now.SlowUnloadHeight
                && pullout >= floor && worst >= floor)
            {
                float share = SimMath.Lerp(BotNumbers.Now.SlowUnloadAlpha, 1f, SimMath.InverseLerp(BotNumbers.Now.SlowUnloadShare * 0.75f, BotNumbers.Now.SlowUnloadShare, slow));
                maxG = Math.Min(maxG, Math.Max(1f, LiftG(me, me.Body.WorkAlpha * share)));
            }
            return SimMath.SafeNormalize(desired, me.Forward);
        }

        /// <summary>
        /// How hard to turn for home from the SAM sites: 0 well clear, 1 at the edge of a site's reach or
        /// of the arena, as it will be in SamLookAhead s. The jet is measured where it would end up if it turned
        /// for home now: its outward speed carried for SamLead s, plus the turn it needs at 0.7 of its g limit. A run outward
        /// at 390 m/s has a turn of over 2 km, as wide as half the space left at the end, and has to start back long before the edge.
        /// <paramref name="home"/> is the way to the middle, or once a site is near that, to the most room left;
        /// from inside a site's reach it is the shortest way out.
        /// Once the middle has its own there is nowhere to go, and it is 0: the fight goes on under fire.
        /// </summary>
        public static float SamPush(World w, Aircraft me, out Vector3 home)
        {
            // Asked twice or more a tick with nothing moved in between: the answer is kept.
            ref var kept = ref me.SamPushKept;
            if (kept.Tick == w.Ticks && kept.World == w && kept.At == me.Position && kept.Velocity == me.Velocity) { home = kept.Home; return kept.Push; }
            float push = FindSamPush(w, me, out home);
            kept = new SamPushAnswer { World = w, Tick = w.Ticks, At = me.Position, Velocity = me.Velocity, Push = push, Home = home };
            return push;
        }

        /// <summary>What <see cref="SamPush"/> last answered for a jet, and where that jet was.</summary>
        internal struct SamPushAnswer { public World World; public int Tick; public Vector3 At, Velocity, Home; public float Push; }

        private static float FindSamPush(World w, Aircraft me, out Vector3 home)
        {
            Vector3 flat = SimMath.Flat(me.Position);
            float r = flat.Length(), time = w.Time + SamLookAhead;
            home = SimMath.Forward;
            if (r < 1f || !SamSites.Out(w, time) || !SamSites.Haven(w, time, out Vector3 haven)) return 0f;
            home = SimMath.SafeNormalize(haven - flat, SimMath.Forward);
            Vector3 vel = SimMath.Flat(me.Velocity);
            float turn = me.Speed * me.Speed / (SimMath.G * Math.Max(me.Body.Fbw.MaxG * 0.7f, 1f));
            float carry = SamLead + turn / Math.Max(me.Speed, 1f); // s of the present speed toward them it takes to turn away
            float push = SimMath.InverseLerp(SamSites.Arena * 0.85f, SamSites.Arena * 0.97f, r + Math.Max(0f, Vector3.Dot(vel, flat / r)) * carry);
            float far = SimConfig.SamReach * 1.1f + vel.Length() * carry * 1.001f + 1f; // past this a site adds nothing whichever way we fly
            var plan = w.SamPlan;
            for (int i = SamSites.Up(w, time) - 1; i >= 0; i--)
            {
                Vector3 to = plan[i].At - flat;
                if (to.LengthSquared() > far * far) continue;
                float d = to.Length(), closest = d - Math.Max(0f, Vector3.Dot(vel, to / Math.Max(d, 1f))) * carry;
                push = Math.Max(push, SimMath.InverseLerp(SimConfig.SamReach * 1.1f, SimConfig.SamReach * 1.02f, closest));
            }
            if (push >= 1f && SamSites.WayOut(w, flat, vel, time) is Vector3 way) home = way;
            return push;
        }

        /// <summary>
        /// Which level heading a slow jet takes among hills, or false to leave the wanted direction alone. With the ground
        /// along the wanted heading within what the speed can zoom over (<paramref name="floor"/> above it), that heading,
        /// level, if <paramref name="groundAhead"/> (the look-ahead would otherwise pull up), else false. Otherwise the
        /// heading whose highest ground within <see cref="SimConfig.SlowEscapeRange"/> is lowest, in 30 degree steps all
        /// round, a wider turn costing a little so it doesn't swing far for nothing: the present heading if nothing is lower
        /// and the speed can zoom over the ground along it, false if nothing is lower and it can't (the climb is the way out).
        /// </summary>
        public static bool EscapeHeading(World w, Aircraft me, Vector3 desired, float floor, bool groundAhead, out Vector3 heading)
        {
            Vector3 flat = SimMath.SafeNormalize(SimMath.Flat(me.Velocity), SimMath.Flat(me.Forward));
            Vector3 wish = SimMath.SafeNormalize(SimMath.Flat(desired), flat);
            heading = wish;
            float top = me.Position.Y + me.Speed * me.Speed / (2f * SimMath.G) - floor; // the highest ground the speed zooms over
            if (HighestGround(w, me.Position, wish) <= top) return groundAhead;
            heading = flat;
            float ahead = HighestGround(w, me.Position, flat), bestScore = ahead;
            // The side the wings are already rolled toward: a turn that way needs no roll across, and a jet that swapped
            // sides as two ways scored alike rolled from stop to stop, through inverted, and pulled itself into a dive.
            float banked = -me.Right.Y;
            for (int k = 1; k <= 6; k++)
                for (int side = -1; side <= 1; side += 2)
                {
                    if (k == 6 && side > 0) continue; // straight back once
                    Vector3 dir = SimMath.Yaw(flat, side * k * 30f * SimMath.Deg2Rad);
                    float score = HighestGround(w, me.Position, dir) + k * EscapeTurnCost;
                    if (k < 6 && side * banked < -0.1f) score += EscapeSideCost;
                    if (score < bestScore) { bestScore = score; heading = dir; }
                }
            return bestScore < ahead || ahead <= top;
        }

        private const float EscapeTurnCost = 20f; // m of ground height a 30 degree wider turn is worth
        private const float EscapeSideCost = 100f; // m of ground height a turn against the present bank is worth
        private const float EscapeDive = 0.25f;   // descending steeper than this (sine of the path angle), the pull-out decides, not the escape

        /// <summary>Slow with the ground near: a bot wants all the engine has, whatever it was about to do.</summary>
        public static bool NeedsPower(World w, Aircraft me) =>
            me.Speed < me.BestTurnSpeed * BotNumbers.Now.SlowClimbShare && Room(w, me) < BotNumbers.Now.SlowPowerHeight;

        private static float HighestGround(World w, Vector3 from, Vector3 dir)
        {
            float ground = Eyes.Ground(w, from);
            for (float d = Flight.Terrain.Cell; d <= BotNumbers.Now.SlowEscapeRange; d += Flight.Terrain.Cell)
                ground = Math.Max(ground, Eyes.Ground(w, from + dir * d));
            return ground;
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
            float ground = Eyes.Ground(w, me.Position);
            for (float d = Flight.Terrain.Cell; d <= reach; d += Flight.Terrain.Cell)
                ground = Math.Max(ground, Math.Max(Eyes.Ground(w, me.Position + flat * d), Eyes.Ground(w, me.Position + pull * d)));
            return me.Position.Y - lost - ground;
        }
    }

    /// <summary>
    /// The local player's pilot. The Godot layer writes the stick and buttons here and the sim reads them on the next tick.
    /// While <see cref="HoldCourse"/> is set (nobody at the stick) the autopilot flies straight on instead, never on the burner.
    /// </summary>
    public sealed class PlayerPilot : IPilot
    {
        public ControlInput Stick;
        public int DesignatedId = -1; // missiles lock this enemy only; -1: nobody
        public bool HoldCourse;
        /// <summary>
        /// Set by <see cref="LetGo"/>: the last stick is flown on, until the ground is in the way; from there the autopilot has it (<see cref="HoldCourse"/>).
        /// </summary>
        public bool FlyOn;
        public bool GunHeld;
        public bool FlaresHeld; // held: a pair every FlareDef.Interval, at the stick or not
        public bool FireMissilePressed; // latched until the next tick reads it

        /// <summary>
        /// The player opened a menu and the match goes on (owner, 2026-12-30: "jet just keeps flying as it was"): the bank, the
        /// pull and the power stay. A roll stops at the bank it had, or it would go on for good, and what is only ever held for a
        /// moment ends: limiter off, the speed brake, gun, flares.
        /// </summary>
        public void LetGo()
        {
            Stick.Roll = 0f;
            Stick.OverPull = false;
            Stick.Throttle = Math.Max(Stick.Throttle, 0f);
            GunHeld = FlaresHeld = FireMissilePressed = false;
            FlyOn = true;
            _bank = null;
            _bankHeld = true;
        }

        /// <summary>A fresh jet flies straight on until there is a hand on the stick.</summary>
        public void Respawned(Aircraft self, Aircraft who)
        {
            if (who != self) return;
            Stick = default;
            DesignatedId = -1;
            GunHeld = FlaresHeld = FireMissilePressed = FlyOn = false;
            HoldCourse = true;
        }

        private float? _bank;    // rad, right wing down: what the jet had when the stick was let go
        private bool _bankHeld;
        private const float FlyOnSteep = 0.85f;  // sine of the climb or dive past which there is no bank to speak of: a loop just goes round
        private const float FlyOnRollGain = 1.5f; // stick per radian off the bank

        /// <summary>A hard turn left alone rolls on into a dive, which the player's own hand would stop.</summary>
        private float KeepBank(Aircraft self)
        {
            if (Math.Abs(self.Forward.Y) > FlyOnSteep) _bankHeld = false;
            if (!_bankHeld) return 0f;
            float bank = MathF.Atan2(-self.Right.Y, self.Up.Y);
            _bank ??= bank;
            return Math.Clamp(FlyOnRollGain * MathF.IEEERemainder(_bank.Value - bank, 2f * MathF.PI), -1f, 1f);
        }

        private const float FlyOnBend = 2f; // degrees the ground safety may bend the path before the autopilot takes over

        public void Think(World world, Aircraft self, float dt, ref ControlInput input)
        {
            input = new ControlInput();
            float maxG = 4f;
            if (FlyOn && !HoldCourse)
            {
                Vector3 path = SimMath.SafeNormalize(self.Velocity, self.Forward);
                HoldCourse = SimMath.Angle(path, Autopilot.ApplySafety(world, self, path, ref maxG)) > FlyOnBend * SimMath.Deg2Rad;
                maxG = 4f;
            }
            if (HoldCourse)
            {
                Vector3 dir = Autopilot.ApplySafety(world, self, Autopilot.HoldCourse(world, self, out float speed), ref maxG);
                Autopilot.Steer(self, dir, ref input, maxG);
                Autopilot.HoldSpeed(self, speed, ref input, burner: false);
            }
            else
            {
                input.Pitch = Stick.Pitch;
                input.Roll = FlyOn ? KeepBank(self) : Stick.Roll;
                input.Throttle = Stick.Throttle;
                input.OverPull = Stick.OverPull;
                input.HoldTurn = Stick.HoldTurn;
                input.FireGun = GunHeld;
            }
            input.FireMissile = FireMissilePressed;
            input.Flares = FlaresHeld;
            input.Designated = DesignatedId + 1;
            FireMissilePressed = false;
        }
    }
}
