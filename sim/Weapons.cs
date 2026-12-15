using System;
using System.Numerics;
using AllTheCircles.Sim.Flight;

namespace AllTheCircles.Sim
{
    /// <summary>
    /// What a heat seeker sees. A jet's heat comes from its engine (the burner is several times hotter than dry power) and
    /// depends on the angle: the hot nozzle faces backwards, so from behind it is bright and from ahead it is dim.
    /// A flare is hotter than a jet at dry power but cooler than one on the burner.
    /// </summary>
    public static class Heat
    {
        /// <summary>A jet's heat seen from <paramref name="from"/>. 1 = full dry power seen from dead astern.</summary>
        public static float Of(Aircraft t, Vector3 from) => Of(t, from, t.Position, t.Forward);

        /// <summary>The same, as if the jet were at <paramref name="position"/> pointing along <paramref name="forward"/> (a prediction).</summary>
        public static float Of(Aircraft t, Vector3 from, Vector3 position, Vector3 forward)
        {
            var b = t.Body;
            float engine = Engine(b);
            // +1 seen from straight ahead, -1 from straight behind.
            float r = Vector3.Dot(forward, SimMath.SafeNormalize(from - position, forward));
            var m = WeaponDefs.Missile;
            float aspect = r < 0f ? SimMath.Lerp(0.5f, 1f, -r) : SimMath.Lerp(0.5f, m.NoseHeat, r);
            float heat = engine * aspect + m.SkinHeat * b.Mach * b.Mach; // the skin warms with speed
            return t.JammerPairs > 0 ? heat * MathF.Pow(WeaponDefs.Pods.JammerHeatMask, t.JammerPairs) : heat;
        }

        /// <summary>The engine's heat at its power now: idle 0.45, full dry 1, more on the burner; a dead engine is cold.</summary>
        public static float Engine(Flight.FlightBody b) =>
            b.Fuel > 0f ? 0.45f + 0.55f * Math.Min(b.Power, 1f) + b.Frame.BurnerHeat * SimMath.Clamp01(b.Power - 1f) : 0.08f;

        /// <summary>How far away a source this hot can be picked up.</summary>
        public static float DetectRange(MissileDef d, float heat) => d.RangeAtUnitHeat * MathF.Sqrt(Math.Max(heat, 0f));

        /// <summary>How bright it looks: heat over distance squared.</summary>
        public static float Brightness(float heat, float distance) => heat / Math.Max(distance * distance, 100f);
    }

    /// <summary>The missile's equations of motion, shared by the real thing and the range estimate.</summary>
    public static class MissileFlight
    {
        /// <summary>Drag coefficient: low subsonic, a peak through the sound barrier, easing off beyond; more with the motor out.</summary>
        public static float DragCoefficient(float mach, bool motor)
        {
            float cd = mach < 0.8f ? 0.3f
                     : mach < 1.1f ? SimMath.Lerp(0.3f, 0.75f, (mach - 0.8f) / 0.3f)
                     : Math.Max(0.45f, 0.75f - 0.2f * (mach - 1.1f));
            return motor ? cd : cd + 0.15f;
        }

        /// <summary>The most sideways acceleration the fins can make here (m/s²).</summary>
        public static float MaxLateral(MissileDef d, float q, float mass) => Math.Min(d.MaxG * SimMath.G, q * d.LiftArea / Math.Max(mass, 1f));

        /// <summary>
        /// One step. <paramref name="lateralWant"/> is the steering demand across the flight path; it is limited by what the
        /// fins can do, and what they do costs induced drag. Returns the lateral acceleration actually made.
        /// </summary>
        public static float Step(MissileDef d, ref Vector3 pos, ref Vector3 vel, ref float mass, float age, Vector3 lateralWant, float dt)
        {
            float speed = vel.Length();
            Vector3 dir = SimMath.SafeNormalize(vel, SimMath.Forward);
            float rho = Atmosphere.Density(pos.Y);
            float q = 0.5f * rho * speed * speed;
            bool motor = age < d.BurnTime;

            Vector3 lat = lateralWant - Vector3.Dot(lateralWant, dir) * dir;
            float want = lat.Length(), max = MaxLateral(d, q, mass);
            if (want > max) lat *= max / want;
            float made = Math.Min(want, max);

            float force = motor ? d.Thrust : 0f;
            float mach = speed / Atmosphere.SpeedOfSound(pos.Y);
            force -= q * d.DragArea * DragCoefficient(mach, motor);
            float side = made * mass;
            force -= side * side / Math.Max(q * d.InducedArea, 1f);

            Vector3 accel = dir * (force / mass) + lat + new Vector3(0, -SimMath.G, 0);
            Vector3 old = vel;
            vel += accel * dt;
            if (Vector3.Dot(vel, dir) < 1f) vel = dir; // never flies backwards
            pos += (old + vel) * (0.5f * dt);
            if (motor) mass = Math.Max(d.LaunchMass - d.Propellant, mass - d.Propellant / d.BurnTime * dt);
            return made;
        }

        /// <summary>
        /// Proportional navigation in its zero-effort-miss form: steer so the line of sight stops turning, plus a lift
        /// of one g so it doesn't sag below the line.
        /// </summary>
        public static Vector3 Guidance(MissileDef d, Vector3 pos, Vector3 vel, Vector3 targetPos, Vector3 targetVel)
        {
            Vector3 rel = targetPos - pos;
            Vector3 relVel = targetVel - vel;
            Vector3 los = SimMath.SafeNormalize(rel, SimMath.SafeNormalize(vel, SimMath.Forward));
            float closing = Math.Max(50f, -Vector3.Dot(relVel, los));
            float tgo = SimMath.Clamp(rel.Length() / closing, 0.05f, 30f);
            Vector3 zem = rel + relVel * tgo;
            Vector3 across = zem - Vector3.Dot(zem, los) * los;
            return across * (d.NavConstant / (tgo * tgo)) + new Vector3(0, SimMath.G, 0);
        }

        /// <summary>
        /// Would a missile fired now from <paramref name="shooter"/> reach <paramref name="target"/> if the target flew on
        /// in a straight line? A quick fly-out at a coarse step; used for the "in range" cue and by bots.
        /// </summary>
        public static bool InRange(MissileDef d, Aircraft shooter, Aircraft target)
        {
            const float dt = 1f / 20f;
            Vector3 pos = shooter.Position + shooter.Forward * 15f, vel = shooter.Velocity;
            Vector3 tp = target.Position, tv = target.Velocity;
            float mass = d.LaunchMass;
            for (float age = 0f; age < d.MaxAge; age += dt)
            {
                Vector3 before = pos, tBefore = tp;
                Step(d, ref pos, ref vel, ref mass, age, Guidance(d, pos, vel, tp, tv), dt);
                tp += tv * dt;
                if (SimMath.ClosestApproach(before, pos, tBefore, tp) <= d.FuseRadius) return true;
                if (age > d.BurnTime && vel.Length() < d.MinSpeed) return false;
                if (Vector3.Dot(tp - pos, vel) < 0f && age > 1f) return false; // gone past
            }
            return false;
        }
    }

    /// <summary>Where to point the gun. Rounds keep the jet's velocity, slow down in the air and drop.</summary>
    public static class Gunnery
    {
        /// <summary>
        /// The direction to point the nose so rounds fired now meet the target, assuming it keeps accelerating as it is.
        /// <paramref name="time"/> is the time of flight.
        /// </summary>
        public static Vector3 Aim(Vector3 shooterPos, Vector3 shooterVel, Vector3 targetPos, Vector3 targetVel, Vector3 targetAccel, out float time)
        {
            var g = WeaponDefs.Gun;
            float k = g.Drag * Atmosphere.Density(shooterPos.Y) / Atmosphere.SeaLevelDensity;
            float u0 = g.MuzzleSpeed + Math.Max(0f, shooterVel.Length());
            time = Vector3.Distance(targetPos, shooterPos) / u0;
            Vector3 w = SimMath.SafeNormalize(targetPos - shooterPos, SimMath.Forward);
            for (int i = 0; i < 5; i++)
            {
                Vector3 meet = targetPos + targetVel * time + targetAccel * (0.5f * time * time);
                Vector3 path = meet - shooterPos + new Vector3(0, 0.5f * SimMath.G * time * time, 0);
                float dist = path.Length();
                w = SimMath.SafeNormalize(path, w);
                // Speed along w that the muzzle velocity plus our own velocity can make.
                float along = Vector3.Dot(w, shooterVel);
                u0 = along + MathF.Sqrt(Math.Max(along * along - shooterVel.LengthSquared() + g.MuzzleSpeed * g.MuzzleSpeed, 1f));
                // Distance flown against drag: s = ln(1 + k u0 t) / k.
                time = k > 1e-7f ? (MathF.Exp(Math.Min(k * dist, 10f)) - 1f) / (k * u0) : dist / u0;
                time = Math.Min(time, g.Lifetime * 2f);
            }
            return SimMath.SafeNormalize(w * u0 - shooterVel, w);
        }

        public static Vector3 Aim(Aircraft me, Aircraft t, out float time) =>
            Aim(me.Position + me.Forward * 8f, me.Velocity, t.Position, t.Velocity, t.Acceleration, out time);
    }
}
