using System;
using System.Numerics;
using AllTheCircles.Sim.Flight;

namespace AllTheCircles.Sim
{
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

        /// <summary>The most its exhaust adds to that at this age (m/s²): <see cref="MissileDef.LaunchG"/> in the launch phase, nothing after.</summary>
        public static float LaunchLateral(MissileDef d, float age) => Launching(d, age) && age >= d.LaunchFrom ? d.LaunchG * SimMath.G : 0f;

        /// <summary>From the launch to the end of the launch phase, if it has one. It needs the motor.</summary>
        public static bool Launching(MissileDef d, float age) => d.LaunchG > 0f && age < Math.Min(d.LaunchTime, d.BurnTime);

        /// <summary>The g this steering needs across the flight path, whether or not the fins can make it.</summary>
        public static float NeededG(Vector3 vel, Vector3 steer)
        {
            Vector3 dir = SimMath.SafeNormalize(vel, SimMath.Forward);
            return (steer - Vector3.Dot(steer, dir) * dir).Length() / SimMath.G;
        }

        /// <summary>
        /// One step. <paramref name="lateralWant"/> is the steering demand across the flight path; it is limited by what the
        /// fins can do, and what they do costs induced drag. Returns the lateral acceleration actually made.
        /// <paramref name="whip"/> multiplies what the fins can do, at no extra drag (<see cref="MissileDef.FlareWhip"/>).
        /// What the fins can't make, the exhaust adds in the launch phase, for some of its push forward.
        /// </summary>
        public static float Step(MissileDef d, ref Vector3 pos, ref Vector3 vel, ref float mass, float age, Vector3 lateralWant, float dt, float whip = 1f)
        {
            float speed = vel.Length();
            Vector3 dir = SimMath.SafeNormalize(vel, SimMath.Forward);
            float rho = Atmosphere.Density(pos.Y);
            float q = 0.5f * rho * speed * speed;
            bool motor = age < d.BurnTime;

            Vector3 lat = lateralWant - Vector3.Dot(lateralWant, dir) * dir;
            float fins = MaxLateral(d, q, mass) * whip;
            float want = lat.Length(), max = fins + LaunchLateral(d, age);
            if (want > max) lat *= max / want;
            float made = Math.Min(want, max);

            float byJet = Math.Max(made - fins, 0f);
            float force = motor ? d.Thrust * (byJet > 0f ? 1f - d.LaunchCost * byJet / (d.LaunchG * SimMath.G) : 1f) : 0f;
            float mach = speed / Atmosphere.SpeedOfSound(pos.Y);
            force -= q * (d.RetardArea > 0f && age >= d.RetardTime ? d.RetardArea : d.DragArea * DragCoefficient(mach, motor));
            float side = (made - byJet) / whip * mass;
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
            Vector3 ahead = SimMath.SafeNormalize(vel, SimMath.Forward);
            Vector3 los = SimMath.SafeNormalize(rel, ahead);
            if (Vector3.Dot(los, ahead) < 0.5f) // more than 60° off: no course to lead yet, so turn to it as hard as it can
            {
                Vector3 round = los - Vector3.Dot(los, ahead) * ahead;
                if (round.LengthSquared() < 1e-4f) round = Vector3.Cross(ahead, MathF.Abs(ahead.Y) < 0.9f ? SimMath.Up : SimMath.Right);
                return SimMath.SafeNormalize(round, SimMath.Up) * (d.MaxG * SimMath.G);
            }
            float closing = Math.Max(50f, -Vector3.Dot(relVel, los));
            float tgo = SimMath.Clamp(rel.Length() / closing, 0.05f, 30f);
            Vector3 zem = rel + relVel * tgo;
            Vector3 across = zem - Vector3.Dot(zem, los) * los;
            return across * (d.NavConstant / (tgo * tgo)) + new Vector3(0, SimMath.G, 0);
        }

        /// <summary>
        /// The steering at this age. In the launch phase it swings round to where it will meet its target at the speed it is
        /// about to have: the plain law waits until it closes, and fired at a crossing jet off the nose it hardly closes at first.
        /// </summary>
        public static Vector3 Guidance(MissileDef d, float age, Vector3 pos, Vector3 vel, Vector3 targetPos, Vector3 targetVel)
        {
            if (LaunchLateral(d, age) <= 0f) return Guidance(d, pos, vel, targetPos, targetVel);
            float speed = vel.Length(), soon = speed + d.LaunchGain;
            Vector3 to = targetPos - pos;
            for (int i = 0; i < 4; i++) to = targetPos + targetVel * Math.Min(to.Length() / soon, 10f) - pos;
            Vector3 dir = SimMath.SafeNormalize(vel, SimMath.Forward), lead = SimMath.SafeNormalize(to, dir);
            Vector3 round = lead - Vector3.Dot(lead, dir) * dir;
            if (round.LengthSquared() < 1e-8f) return new Vector3(0, SimMath.G, 0);
            return SimMath.SafeNormalize(round, SimMath.Up) * (SimMath.Angle(dir, lead) * speed / d.LaunchSettle) + new Vector3(0, SimMath.G, 0);
        }

        /// <summary>
        /// Would a missile fired now from <paramref name="shooter"/> reach <paramref name="target"/> if the target flew on
        /// in a straight line? A quick fly-out at a coarse step; used for the "in range" cue and by bots.
        /// </summary>
        public static bool InRange(MissileDef d, Aircraft shooter, Aircraft target) => InRange(d, shooter, target.Position, target.Velocity);

        public static bool InRange(MissileDef d, Aircraft shooter, Vector3 tp, Vector3 tv)
        {
            const float dt = 1f / 20f;
            Vector3 pos = shooter.Position + shooter.Forward * 15f, vel = shooter.Velocity;
            float mass = d.LaunchMass;
            for (float age = 0f; age < d.MaxAge; age += dt)
            {
                Vector3 before = pos, tBefore = tp;
                Step(d, ref pos, ref vel, ref mass, age, Guidance(d, age, pos, vel, tp, tv), dt);
                tp += tv * dt;
                if (SimMath.ClosestApproach(before, pos, tBefore, tp) <= d.FuseRadius) return true;
                if (age > d.BurnTime && vel.Length() < d.MinSpeed) return false;
                if (Vector3.Dot(tp - pos, vel) < 0f && age > 1f) return false; // gone past
            }
            return false;
        }
    }

    /// <summary>Where a bomb would land.</summary>
    public static class Bombing
    {
        /// <summary>Where it leaves the jet: under the belly.</summary>
        public static Vector3 From(Aircraft a) => a.Position - a.Up * 2.5f;

        /// <summary>Where one dropped now would come down, and in how many seconds. False: not within its life (thrown up from very high).</summary>
        public static bool Impact(World w, Aircraft a, out Vector3 at, out float time)
        {
            const float dt = SimConfig.Dt; // the bomb's own step: a coarser one opens its tail late, 13 m of error
            var d = WeaponDefs.Bomb;
            Vector3 vel = a.Velocity;
            at = From(a);
            float mass = d.LaunchMass;
            for (time = 0f; time < d.MaxAge; time += dt)
            {
                Vector3 before = at;
                MissileFlight.Step(d, ref at, ref vel, ref mass, time, Vector3.Zero, dt);
                float over = at.Y - w.Surface(at);
                if (over > 0f) continue;
                float above = Math.Max(before.Y - w.Surface(before), 0f), part = above / Math.Max(above - over, 1e-3f);
                at = Vector3.Lerp(before, at, part);
                time += part * dt;
                return true;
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

        public static Vector3 Aim(Aircraft me, Aircraft t, out float time)
        {
            // A jet and the one it fights ask for the same two aims several times a tick: the answer is kept, with all it follows from.
            var g = WeaponDefs.Gun;
            Vector3 from = me.Position + me.Forward * 8f;
            ref var kept = ref me.AimKept;
            if (kept.From == from && kept.Velocity == me.Velocity && kept.At == t.Position && kept.AtVelocity == t.Velocity && kept.AtAccel == t.Acceleration
                && kept.Muzzle == g.MuzzleSpeed && kept.Drag == g.Drag && kept.Lifetime == g.Lifetime) { time = kept.Time; return kept.Aim; }
            Vector3 aim = Aim(from, me.Velocity, t.Position, t.Velocity, t.Acceleration, out time);
            kept = new AimAnswer
            {
                From = from, Velocity = me.Velocity, At = t.Position, AtVelocity = t.Velocity, AtAccel = t.Acceleration,
                Muzzle = g.MuzzleSpeed, Drag = g.Drag, Lifetime = g.Lifetime, Time = time, Aim = aim,
            };
            return aim;
        }

        /// <summary>What <see cref="Aim(Aircraft, Aircraft, out float)"/> last answered for a shooter, and what for.</summary>
        internal struct AimAnswer { public Vector3 From, Velocity, At, AtVelocity, AtAccel, Aim; public float Muzzle, Drag, Lifetime, Time; }
    }
}
