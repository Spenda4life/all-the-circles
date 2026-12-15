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
        private const float RingLookAhead = 10f; // s: bots keep inside the SAM ring as it will be this far ahead...
        private const float RingLead = 3f;       // ...from where they will be this far ahead on their present path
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
        /// the wings come nearly level and small errors are pulled or pushed out, or banked out sideways.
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
            // Close to the nose there is no rudder to slide it the last degree sideways (#115): bank a little toward the error
            // instead, so the lift curves the path across, as much as turns it out in about FineAimTime.
            float sideways = MathF.Atan2(local.X, Math.Max(local.Z, 1e-3f));
            float fineBank = MathF.Atan(sideways * Math.Max(b.Speed, 40f) / (SimMath.G * FineAimTime));
            float level = steep ? 0f : -bank + SimMath.Clamp(fineBank, -FineAimBank, FineAimBank);
            float rollErr = push ? level : SimMath.Lerp(level, toTarget, SimMath.InverseLerp(1.5f * SimMath.Deg2Rad, 6f * SimMath.Deg2Rad, off));
            if (rollErr > MathF.PI) rollErr -= 2f * MathF.PI;
            if (rollErr < -MathF.PI) rollErr += 2f * MathF.PI;
            // On its back with the target above the horizon (rolling upright to climb, or out of a dive), half a turn either
            // way is the same roll: keep rolling the way the wings already go. Picked afresh each tick, the way flipped with
            // the smallest wobble, the wings stopped on their back, and the pull went on into the ground (#71).
            if (a.Up.Y < 0f && worldDir.Y >= 0f && Math.Abs(rollErr) > 0.8f * MathF.PI && b.RollRate * rollErr < 0f && Math.Abs(b.RollRate) > 0.2f)
                rollErr -= MathF.Sign(rollErr) * 2f * MathF.PI;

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
            float slow = me.Speed / Math.Max(me.BestTurnSpeed, 1f);
            // Slow among hills: a pull-up at the alpha limit only bleeds the speed, and on dry power a jet that zoomed up a
            // slope like that, time and again, ran out of speed and mushed into it (#71). With the ground close ahead, or the
            // way it wants to go leading into ground its speed can't zoom over, it flies level toward lower ground instead
            // and lets the speed come back; it climbs only if no way is lower. Not in a dive: that is the pull-out's.
            Vector3 away = default;
            bool escaping = slow < SimConfig.SlowEscapeShare && me.Velocity.Y > -EscapeDive * me.Speed
                && EscapeHeading(w, me, desired, floor, worst < floor, out away);
            if (escaping)
            {
                // A level turn: the autopilot rolls the target into the lift plane, and a target on the horizon off to the
                // side asks for a bank so steep that slow, with little lift, the jet sinks through the turn. Raised above the
                // horizon by the bank the lift can hold level (0.9 of it), the turn keeps its height.
                float n = Math.Min(fullG, LiftG(me, me.Body.Fbw.MaxAlpha));
                float bank = Math.Clamp(0.9f * MathF.Acos(1f / Math.Max(n, 1.02f)), 10f * SimMath.Deg2Rad, 75f * SimMath.Deg2Rad);
                Vector3 flatVel = SimMath.SafeNormalize(SimMath.Flat(me.Velocity), SimMath.Flat(me.Forward));
                float off = SimMath.Angle(flatVel, away);
                desired = SimMath.SafeNormalize(away + new Vector3(0, MathF.Sin(Math.Min(off, MathF.PI * 0.5f)) / MathF.Tan(bank), 0), away);
                maxG = Math.Max(maxG, fullG);
            }
            else if (worst < floor)
            {
                float urgency = SimMath.Clamp01((floor - worst) / floor + (9f - when) / 18f);
                Vector3 up = (me.Forward.Y < -0.5f ? PulloutHeading(me, desired) : SimMath.SafeNormalize(SimMath.Flat(desired), SimMath.Flat(me.Forward))) * 0.6f + new Vector3(0, 0.8f, 0);
                if (desired.Y < up.Y || urgency > 0.5f)
                    desired = SimMath.SafeNormalize(Vector3.Lerp(desired, Vector3.Normalize(up), urgency), up);
                if (urgency > 0.3f) maxG = Math.Max(maxG, SimMath.Lerp(maxG, fullG, SimMath.InverseLerp(0.3f, 0.7f, urgency)));
            }
            // Stay inside the SAM ring (#113).
            float push = RingPush(w, me);
            if (push > 0f)
            {
                Vector3 home = SimMath.SafeNormalize(-SimMath.Flat(me.Position), SimMath.Forward);
                desired = SimMath.SafeNormalize(Vector3.Lerp(desired, home + new Vector3(0, desired.Y, 0), push), home);
                maxG = Math.Max(maxG, SimMath.Lerp(maxG, fullG * 0.7f, push));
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
            if (slow < SimConfig.SlowUnloadShare && me.Altitude - w.Surface(me.Position) < SimConfig.SlowUnloadHeight
                && pullout >= SimConfig.MinClearance && worst >= floor)
            {
                float share = SimMath.Lerp(SimConfig.SlowUnloadAlpha, 1f, SimMath.InverseLerp(SimConfig.SlowUnloadShare * 0.75f, SimConfig.SlowUnloadShare, slow));
                maxG = Math.Min(maxG, Math.Max(1f, LiftG(me, me.Body.Fbw.MaxAlpha * share)));
            }
            return SimMath.SafeNormalize(desired, me.Forward);
        }

        /// <summary>
        /// How hard to turn for home from the SAM ring (#113): 0 well inside, 1 at the edge, the 85% to 97% blend of the ring
        /// as it will be in RingLookAhead s (it closes toward the jet). The jet is measured where it would end up if it turned
        /// for home now: its outward speed carried for RingLead s, plus the turn it needs at 0.7 of its g limit. A run outward
        /// at 390 m/s has a turn of over 2 km, as wide as half the closed ring, and has to start back long before the edge.
        /// </summary>
        public static float RingPush(World w, Aircraft me)
        {
            float ring = SimConfig.ArenaRadiusAt(w.Time + RingLookAhead);
            Vector3 flat = SimMath.Flat(me.Position);
            float r = flat.Length();
            if (r < 1f) return 0f;
            Vector3 vel = SimMath.Flat(me.Velocity);
            float outward = Math.Max(0f, Vector3.Dot(vel, flat / r));
            float turn = me.Speed * me.Speed / (SimMath.G * Math.Max(me.Body.Fbw.MaxG * 0.7f, 1f));
            float reach = r + outward * RingLead + turn * outward / Math.Max(me.Speed, 1f);
            return SimMath.InverseLerp(ring * 0.85f, ring * 0.97f, reach);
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

        private static float HighestGround(World w, Vector3 from, Vector3 dir)
        {
            float ground = w.Surface(from);
            for (float d = Terrain.Cell; d <= SimConfig.SlowEscapeRange; d += Terrain.Cell)
                ground = Math.Max(ground, w.Surface(from + dir * d));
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

        /// <summary>
        /// Auto-fly (the cartoon theme): the autopilot flies the stick, keeping clear of the ground, toward
        /// <see cref="ChaseId"/> (see <see cref="ChaseLine"/>) or, with no target, on along the present heading, bent by the
        /// player's <see cref="NudgeYaw"/> and <see cref="NudgePitch"/>. The throttle and the limiter still come from <see cref="Stick"/>.
        /// </summary>
        public bool Auto;
        /// <summary>The jet to fly at; -1 for none.</summary>
        public int ChaseId = -1;
        /// <summary>Radians right of, and above, the auto line: the player's only steering.</summary>
        public float NudgeYaw, NudgePitch;
        /// <summary>
        /// Cash in energy (held). With a missile homing on us: the autopilot breaks to its beam at the hardest turn, in any
        /// mode. Otherwise, in auto-fly, the instantaneous turn at the target, pulled to the limit: the tightest, quickest turn
        /// there is, paid for in speed. Not held, auto-fly turns no harder than the buffet onset (the best sustained turn).
        /// </summary>
        public bool SpendTurn;
        /// <summary>Flares, held: a pair every dispenser interval (the cartoon theme turns the automatic dispenser off).</summary>
        public bool FlaresHeld;
        /// <summary>True on the last tick the hold was breaking from a missile, for the HUD.</summary>
        public bool Defending { get; private set; }
        private int _breakFrom = -1;
        private float _breakSide;
        /// <summary>The direction auto-fly asked for on the last tick (before the ground's say), for the HUD.</summary>
        public Vector3 Commanded { get; private set; }

        public void Think(World world, Aircraft self, float dt, ref ControlInput input)
        {
            input = new ControlInput();
            Defending = false;
            if (FollowOrder)
            {
                float maxG = 4f;
                Vector3 dir = Autopilot.ApplySafety(world, self, OrderPilot.Fly(world, self, out float speed), ref maxG);
                Autopilot.Steer(self, dir, ref input, maxG);
                Autopilot.HoldSpeed(self, speed, ref input, burner: false);
            }
            else if (SpendTurn && ShotQuality.MostUrgent(world, self, out float toGo) is Missile threat)
            {
                // Cash in energy to live: the break the threat cue rates (ShotQuality.DefendLine) at the hardest turn, to the
                // beam that was nearer the nose when this missile was first broken from (turning, it must not swap sides).
                if (threat.Id != _breakFrom) { _breakFrom = threat.Id; _breakSide = ShotQuality.BreakSide(self.Position, self.Forward, threat.Position); }
                Commanded = ShotQuality.DefendLine(self.Position, threat.Position, toGo, _breakSide, self.Forward);
                float maxG = float.MaxValue;
                Vector3 dir = Autopilot.ApplySafety(world, self, Commanded, ref maxG);
                Autopilot.Steer(self, dir, ref input, maxG);
                input.Throttle = Stick.Throttle;
                input.FireGun = GunHeld;
                Defending = true;
            }
            else if (Auto)
            {
                var target = ChaseId >= 0 ? world.Get(ChaseId) : null;
                Vector3 line = target != null && target.Alive && target != self ? ChaseLine(self, target)
                    : SimMath.SafeNormalize(SimMath.Flat(self.Velocity), SimMath.Flat(self.Forward));
                Commanded = Nudge(line, NudgeYaw, NudgePitch);
                // The sustained turn keeps the energy (owner: "always fly at sustained, hold to cash in"); at least a gentle
                // turn when even that is beyond it (slow, power back).
                float maxG = SpendTurn ? float.MaxValue : Math.Max(Flight.EmDiagram.SustainedG(self.Body, self.Speed), 1.5f);
                Vector3 dir = Autopilot.ApplySafety(world, self, Commanded, ref maxG);
                Autopilot.Steer(self, dir, ref input, maxG);
                input.Throttle = Stick.Throttle;
                input.OverPull = Stick.OverPull;
                input.FireGun = GunHeld;
            }
            else
            {
                input.Pitch = Stick.Pitch;
                input.Roll = Stick.Roll;
                input.Throttle = Stick.Throttle;
                input.OverPull = Stick.OverPull;
                input.FireGun = GunHeld;
            }
            input.Flares = FlaresHeld;
            input.FireMissile = FireMissilePressed;
            FireMissilePressed = false;
        }

        private const float LeadFrom = 2500f, LeadBy = 1000f; // m: pure pursuit beyond, gun lead inside

        /// <summary>
        /// Where auto-fly points at a target: straight at it far out, blending to the gun's lead close in, so the nose
        /// cuts the corner for a shot as the range closes.
        /// </summary>
        public static Vector3 ChaseLine(Aircraft me, Aircraft t)
        {
            Vector3 to = t.Position - me.Position;
            float d = to.Length();
            Vector3 pure = SimMath.SafeNormalize(to, me.Forward);
            if (d > LeadFrom) return pure;
            Vector3 lead = Gunnery.Aim(me, t, out _);
            return SimMath.SafeNormalize(Vector3.Lerp(pure, lead, SimMath.Clamp01((LeadFrom - d) / (LeadFrom - LeadBy))), pure);
        }

        /// <summary>The line turned <paramref name="yaw"/> right and <paramref name="pitch"/> up, never past 80° from level.</summary>
        public static Vector3 Nudge(Vector3 line, float yaw, float pitch)
        {
            float heading = MathF.Atan2(line.X, line.Z) + yaw;
            float el = SimMath.Clamp(MathF.Asin(SimMath.Clamp(line.Y, -1f, 1f)) + pitch, -1.4f, 1.4f);
            return new Vector3(MathF.Cos(el) * MathF.Sin(heading), MathF.Sin(el), MathF.Cos(el) * MathF.Cos(heading));
        }
    }
}
