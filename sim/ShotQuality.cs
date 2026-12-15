using System;
using System.Numerics;
using AllTheCircles.Sim.Flight;

namespace AllTheCircles.Sim
{
    /// <summary>
    /// The cartoon theme's missile game (<see cref="MissileDef.Grip"/>): a missile homing on you has a grip that you drain by
    /// pulling g and by flares, and it is shaken off when the grip runs out before it arrives. This is how hard each effort
    /// drains it, how long there is (the missile's own equations and seeker, <see cref="Fly"/>), and so how much defending a
    /// shot takes: the attacker's shot cue and the defender's lock bar read the same numbers.
    /// </summary>
    public static class ShotQuality
    {
        private const float Dt = 1f / 20f;
        private const float CrossAt = 1.3f; // s to go: a defending jet stops beaming and swings across the missile's nose

        /// <summary>
        /// Grip drained per second turning at <paramref name="rate"/> rad/s while bleeding <paramref name="bleed"/> m/s of energy
        /// height. Bleeding only counts in a turn: throttling back on a straight line is no defence.
        /// </summary>
        public static float Drain(MissileDef d, float rate, float bleed)
        {
            float turn = rate * SimMath.Rad2Deg / d.GripTurnRate;
            return d.GripTurn * turn + d.GripSpend * Math.Max(bleed, 0f) / d.GripSpendRate * SimMath.Clamp01(turn * 4f);
        }

        /// <summary>What <paramref name="t"/> is draining now: its path's turn rate and the energy it is bleeding.</summary>
        public static float Drain(MissileDef d, Aircraft t)
        {
            float v = Math.Max(t.Speed, 1f);
            Vector3 along = t.Velocity / v;
            Vector3 across = t.Acceleration - along * Vector3.Dot(along, t.Acceleration);
            float energyRate = t.Velocity.Y + Vector3.Dot(t.Velocity, t.Acceleration) / SimMath.G;
            return Drain(d, across.Length() / v, -energyRate);
        }

        /// <summary>
        /// Grip a flare pair takes from a missile at <paramref name="from"/>: in full when a flare looks twice as bright as the
        /// jet (on the beam at dry power), less from behind, little against a burner.
        /// </summary>
        public static float FlareDrain(MissileDef d, Aircraft me, Vector3 from) =>
            d.GripFlare * SimMath.Clamp01(WeaponDefs.Flare.Heat / Math.Max(Heat.Of(me, from), 1e-3f) / 2f);

        private const float RollIn = 0.6f, PlanStep = 0.25f; // s to roll and load into a turn; the prediction's step

        /// <summary>
        /// What a level turn at the sustained turn (<paramref name="hard"/> false: auto-fly's turn) or the hardest turn would
        /// drain in <paramref name="seconds"/>, its speed rising or falling with the excess power at that g as it goes.
        /// </summary>
        public static float TurnDrain(MissileDef d, Aircraft me, bool hard, float seconds)
        {
            var b = me.Body;
            float v = Math.Max(me.Speed, 1f), height = b.Position.Y, weight = b.Mass * SimMath.G, drained = 0f;
            for (float t = RollIn; t < seconds; t += PlanStep)
            {
                float g = hard ? b.LimitG(v) : Math.Max(EmDiagram.SustainedG(b, v), 1.5f);
                float ps = EmDiagram.ExcessPower(b, height, v, g, weight);
                drained += Drain(d, EmDiagram.TurnRate(g, v), -ps) * Math.Min(PlanStep, seconds - t);
                v = Math.Max(v + ps * SimMath.G / v * PlanStep, 40f);
            }
            return drained;
        }

        /// <summary>What each effort can drain before the missile arrives, against the grip it has.</summary>
        public struct Plan
        {
            public float Grip, ToGo;
            public float BestTurn, MaxTurn, Flares; // grip each drains by the time it arrives
            public bool Beats(float drain) => drain >= Grip;
        }

        /// <summary>
        /// <paramref name="me"/>'s defence against <paramref name="m"/>: the grip left, the time left, and what the best turn,
        /// the hardest turn and every flare pair it can drop in that time would each drain.
        /// </summary>
        public static Plan Defence(Missile m, Aircraft me)
        {
            // When it arrives: its own fly-out (the motor may still be speeding it up), else the closing speed now.
            var o = Fly(m.Def, m.Position, m.Velocity, m.Mass, m.Age, me);
            float toGo = o.Reaches ? o.Time : ToGo(m.Position, m.Velocity, me.Position, me.Velocity);
            float t = Math.Min(toGo, m.Def.MaxAge);
            return new Plan
            {
                Grip = m.Grip, ToGo = toGo,
                BestTurn = TurnDrain(m.Def, me, false, t),
                MaxTurn = TurnDrain(m.Def, me, true, t),
                Flares = Pairs(me, t) * FlareDrain(m.Def, me, m.Position),
            };
        }

        private static int Pairs(Aircraft me, float seconds) => Math.Min((me.Flares + 1) / 2, (int)(seconds / WeaponDefs.Flare.Interval) + 1);

        /// <summary>
        /// How much of <paramref name="target"/>'s best defence (the hardest turn and every flare in the time there is) a
        /// missile fired now from <paramref name="shooter"/> takes to shake off. 1 or more: no escape. 0: it cannot reach
        /// them even flying straight on.
        /// </summary>
        public static float Work(Aircraft shooter, Aircraft target)
        {
            var d = shooter.MissileKind;
            var o = Fly(d, shooter.Position + shooter.Forward * 4f, shooter.Velocity + shooter.Forward * 15f, d.LaunchMass, 0f, target);
            if (!o.Reaches) return 0f;
            float best = TurnDrain(d, target, true, o.Time) + Pairs(target, o.Time) * FlareDrain(d, target, shooter.Position);
            return 1f / Math.Max(best, 1e-3f);
        }

        /// <summary>A fly-out: whether it arrives, and when.</summary>
        public struct Outcome { public bool Reaches; public float Time; }

        /// <summary>
        /// Fly a missile in this state at <paramref name="t"/> flying straight on: does it arrive before its seeker loses the
        /// jet (heat against detection range, the gimbal, its memory), the motor-less missile slows or it overshoots?
        /// </summary>
        public static Outcome Fly(MissileDef d, Vector3 pos, Vector3 vel, float mass, float age, Aircraft t)
        {
            Vector3 tp = t.Position, tv = t.Velocity, dir = SimMath.SafeNormalize(tv, t.Forward);
            float blind = 0f, start = age;
            for (; age < d.MaxAge; age += Dt)
            {
                bool sees = Vector3.Distance(tp, pos) <= Heat.DetectRange(d, Heat.Of(t, pos, tp, dir))
                         && SimMath.Angle(vel, tp - pos) <= d.GimbalHalfAngle * SimMath.Deg2Rad;
                if (sees) blind = 0f;
                else if ((blind += Dt) > d.Memory) break; // lost it
                Vector3 before = pos, tBefore = tp;
                MissileFlight.Step(d, ref pos, ref vel, ref mass, age, sees ? MissileFlight.Guidance(d, pos, vel, tp, tv) : new Vector3(0, SimMath.G, 0), Dt);
                tp += tv * Dt;
                if (age >= d.ArmTime && SimMath.ClosestApproach(before, pos, tBefore, tp) <= d.FuseRadius)
                    return new Outcome { Reaches = true, Time = age - start };
                if (age > d.BurnTime && vel.Length() < d.MinSpeed) break;
                if (Vector3.Dot(tp - pos, vel) < 0f && age > 1f) break; // gone past
            }
            return new Outcome();
        }

        /// <summary>
        /// The break: to the beam (the missile 90° off the nose, level), where the jet looks coolest and flares do most; in
        /// the last moment, across its nose. <paramref name="side"/> +1 puts the missile on the left.
        /// </summary>
        public static Vector3 DefendLine(Vector3 jet, Vector3 missile, float toGo, float side, Vector3 fallback)
        {
            Vector3 from = SimMath.SafeNormalize(SimMath.Flat(missile - jet), fallback);
            Vector3 beam = SimMath.Yaw(from, side * MathF.PI / 2f);
            return toGo < CrossAt ? SimMath.SafeNormalize(from * 0.7f + beam, beam) : beam;
        }

        /// <summary>The beam nearer the nose: +1 or -1 for <see cref="DefendLine"/>.</summary>
        public static float BreakSide(Vector3 jet, Vector3 forward, Vector3 missile)
        {
            Vector3 from = SimMath.SafeNormalize(SimMath.Flat(missile - jet), forward);
            return Vector3.Dot(SimMath.Yaw(from, MathF.PI / 2f), forward) >= 0f ? 1f : -1f;
        }

        private static float ToGo(Vector3 mp, Vector3 mv, Vector3 tp, Vector3 tv)
        {
            Vector3 rel = tp - mp;
            float closing = Vector3.Dot(mv - tv, SimMath.SafeNormalize(rel, mv));
            return closing > 1f ? rel.Length() / closing : float.MaxValue;
        }

        /// <summary>The most urgent missile homing on <paramref name="me"/>, by time to arrive; null if none.</summary>
        public static Missile MostUrgent(World w, Aircraft me, out float seconds)
        {
            Missile best = null;
            seconds = float.MaxValue;
            foreach (var m in w.Missiles)
            {
                if (!m.Alive || !m.Homing(me.Id)) continue;
                float t = ToGo(m.Position, m.Velocity, me.Position, me.Velocity);
                if (best == null || t < seconds) { seconds = t; best = m; }
            }
            return best;
        }
    }
}
