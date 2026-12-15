using System;
using System.Numerics;
using AllTheCircles.Sim.Flight;

namespace AllTheCircles.Sim
{
    /// <summary>
    /// The cartoon theme's missile game (<see cref="MissileDef.Grip"/>) as hit points and effects over time. A shot's lock
    /// starts at a pool built from its aspect, its charge and the target's heat; in flight the target's heat as the missile
    /// sees it adds to it (damage over time) and turning, spending energy in the turn and burning flares take from it (healing
    /// over time); empty, the missile is shaken off. The sim and both cues (the shooter's, the target's) use these numbers.
    /// </summary>
    public static class ShotQuality
    {
        private const float Dt = 1f / 20f;
        private const float CrossAt = 1.3f; // s to go: a defending jet stops beaming and swings across the missile's nose
        private const float Beam = 0.5f;    // the aspect a defending jet turns to

        /// <summary>How much of <paramref name="t"/>'s tail <paramref name="from"/> sees: 1 dead astern, 0.5 on the beam, 0 head-on.</summary>
        public static float Aspect(Aircraft t, Vector3 from) =>
            0.5f * (1f - Vector3.Dot(t.Forward, SimMath.SafeNormalize(from - t.Position, t.Forward)));

        /// <summary>How hot <paramref name="t"/> runs for the lock: 0 cool (idle), about 0.2 at full dry, 1 hot off the burner.</summary>
        public static float HeatShare(Aircraft t) => SimMath.Clamp01((t.Temperature - 0.5f) / 2.5f);

        /// <summary>The starting lock of a shot, in its parts.</summary>
        public struct Start
        {
            public float Base, Aspect, Charge, Heat;
            public float Total => Base + Aspect + Charge + Heat;
        }

        /// <summary>The lock a missile fired now from <paramref name="shooter"/> at <paramref name="target"/> would start with.</summary>
        public static Start StartLock(Aircraft shooter, Aircraft target)
        {
            var d = shooter.MissileKind;
            return new Start
            {
                Base = d.GripBase,
                Aspect = d.GripAspect * Aspect(target, shooter.Position),
                Charge = d.GripCharge * (shooter.LockTargetId == target.Id ? shooter.LockCharge : 0f),
                Heat = d.GripHeat * HeatShare(target),
            };
        }

        /// <summary>Damage over time: lock a second that <paramref name="t"/>'s heat feeds a missile at <paramref name="from"/>.</summary>
        public static float Dot(MissileDef d, Aircraft t, Vector3 from) => DotAt(d, t, Aspect(t, from));

        private static float DotAt(MissileDef d, Aircraft t, float aspect) => d.GripDot * t.Temperature * aspect;

        /// <summary>
        /// Healing over time from the turn: lock a second turning at <paramref name="rate"/> rad/s while bleeding
        /// <paramref name="bleed"/> m/s of energy height. Bleeding only counts in a turn: throttling back on a straight line
        /// is no defence.
        /// </summary>
        public static float TurnHeal(MissileDef d, float rate, float bleed)
        {
            float turn = rate * SimMath.Rad2Deg / d.GripTurnRate;
            return d.GripTurn * turn + d.GripSpend * Math.Max(bleed, 0f) / d.GripSpendRate * SimMath.Clamp01(turn * 4f);
        }

        /// <summary>What <paramref name="t"/>'s turn heals now: its path's turn rate and the energy it is bleeding.</summary>
        public static float TurnHeal(MissileDef d, Aircraft t)
        {
            float v = Math.Max(t.Speed, 1f);
            Vector3 along = t.Velocity / v;
            Vector3 across = t.Acceleration - along * Vector3.Dot(along, t.Acceleration);
            float energyRate = t.Velocity.Y + Vector3.Dot(t.Velocity, t.Acceleration) / SimMath.G;
            return TurnHeal(d, across.Length() / v, -energyRate);
        }

        /// <summary>
        /// How well flares work against a missile seeing <paramref name="t"/> at <paramref name="aspect"/>: in full when a fresh
        /// flare is twice as hot as the jet looks (on the beam at dry power), less from behind, little against a hot jet.
        /// </summary>
        private static float FlareEffect(Aircraft t, float aspect) =>
            SimMath.Clamp01(WeaponDefs.Flare.Heat / Math.Max(t.Temperature * (0.25f + 0.75f * aspect), 1e-3f) / 2f);

        /// <summary>The lock a flare pair dropped now takes over its burn from a missile at <paramref name="from"/>.</summary>
        public static float FlarePair(MissileDef d, Aircraft t, Vector3 from) => d.GripFlare * FlareEffect(t, Aspect(t, from));

        /// <summary>
        /// Every effect on <paramref name="m"/>'s lock on <paramref name="t"/> now, a second: the heat it sees (damage) and
        /// the turn plus every flare of <paramref name="t"/>'s still burning (healing; each flare's share fades as it burns).
        /// </summary>
        public static void Rates(World w, Missile m, Aircraft t, out float dot, out float heal)
        {
            var d = m.Def;
            var fl = WeaponDefs.Flare;
            float aspect = Aspect(t, m.Position);
            dot = DotAt(d, t, aspect);
            heal = TurnHeal(d, t);
            float perFlare = 0.5f * d.GripFlare * FlareEffect(t, aspect) / fl.BurnTime * 2f; // a pair's share, linear fade
            foreach (var f in w.Flares)
                if (f.OwnerId == t.Id && f.Age < fl.BurnTime) heal += perFlare * (1f - f.Age / fl.BurnTime);
        }

        private const float RollIn = 0.6f, PlanStep = 0.25f; // s to roll and load into a turn; the prediction's step

        /// <summary>
        /// What a level turn at the sustained turn (<paramref name="hard"/> false: auto-fly's turn) or the hardest turn would
        /// heal in <paramref name="seconds"/>, its speed rising or falling with the excess power at that g as it goes.
        /// </summary>
        public static float TurnHealOver(MissileDef d, Aircraft me, bool hard, float seconds)
        {
            var b = me.Body;
            float v = Math.Max(me.Speed, 1f), height = b.Position.Y, weight = b.Mass * SimMath.G, healed = 0f;
            for (float t = RollIn; t < seconds; t += PlanStep)
            {
                float g = hard ? b.LimitG(v) : Math.Max(EmDiagram.SustainedG(b, v), 1.5f);
                float ps = EmDiagram.ExcessPower(b, height, v, g, weight);
                healed += TurnHeal(d, EmDiagram.TurnRate(g, v), -ps) * Math.Min(PlanStep, seconds - t);
                v = Math.Max(v + ps * SimMath.G / v * PlanStep, 40f);
            }
            return healed;
        }

        /// <summary>What each effort does to the lock by the time the missile arrives: healing less the heat it keeps feeding.</summary>
        public struct Plan
        {
            public float Grip, ToGo;
            public float FlyOn, Sustained, MaxTurn, MaxTurnAndFlares; // net lock taken off by the time it arrives
            public bool Beats(float net) => net >= Grip;
        }

        /// <summary>
        /// <paramref name="me"/>'s defence against <paramref name="m"/>: the lock left, the time left and the net each effort
        /// takes off by then. Turning, the jet ends on the beam, where the missile sees less of its heat and flares work best.
        /// </summary>
        public static Plan Defence(Missile m, Aircraft me)
        {
            var d = m.Def;
            var o = Fly(d, m.Position, m.Velocity, m.Mass, m.Age, me);
            float toGo = o.Reaches ? o.Time : ToGo(m.Position, m.Velocity, me.Position, me.Velocity);
            float t = Math.Min(toGo, d.MaxAge);
            float dotNow = Dot(d, me, m.Position), dotTurning = Math.Min(t, RollIn) * dotNow + Math.Max(0f, t - RollIn) * DotAt(d, me, Math.Min(Beam, Aspect(me, m.Position)));
            float max = TurnHealOver(d, me, true, t) - dotTurning;
            return new Plan
            {
                Grip = m.Grip, ToGo = toGo,
                FlyOn = -dotNow * t,
                Sustained = TurnHealOver(d, me, false, t) - dotTurning,
                MaxTurn = max,
                MaxTurnAndFlares = max + Pairs(me, t) * d.GripFlare * FlareEffect(me, Beam),
            };
        }

        private static int Pairs(Aircraft me, float seconds) => Math.Min((me.Flares + 1) / 2, (int)(seconds / WeaponDefs.Flare.Interval) + 1);

        /// <summary>A shot read before it is fired: its starting lock and what the target's best defence takes off by impact.</summary>
        public struct Read
        {
            public bool Reaches;
            public float Time, Best;
            public Start Lock;
            /// <summary>How much of the best defence the shot takes. 1 or more: no escape. 0: it cannot reach them.</summary>
            public float Work => !Reaches ? 0f : Best <= 0f ? 99f : Lock.Total / Best;
        }

        /// <summary>
        /// A missile fired now from <paramref name="shooter"/> at <paramref name="target"/>: whether it reaches them flying
        /// straight on, its starting lock, and the net the target's best defence (the hardest turn to the beam and every flare
        /// in the time there is, less the heat it keeps feeding) takes off by impact.
        /// </summary>
        public static Read Shot(Aircraft shooter, Aircraft target)
        {
            var d = shooter.MissileKind;
            var o = Fly(d, shooter.Position + shooter.Forward * 4f, shooter.Velocity + shooter.Forward * 15f, d.LaunchMass, 0f, target);
            var r = new Read { Reaches = o.Reaches, Time = o.Time, Lock = StartLock(shooter, target) };
            if (!o.Reaches) return r;
            float t = o.Time;
            r.Best = TurnHealOver(d, target, true, t) + Pairs(target, t) * d.GripFlare * FlareEffect(target, Beam)
                   - Math.Min(t, RollIn) * Dot(d, target, shooter.Position) - Math.Max(0f, t - RollIn) * DotAt(d, target, Beam);
            return r;
        }

        /// <summary>How much of the target's best defence a shot fired now takes (<see cref="Read.Work"/>).</summary>
        public static float Work(Aircraft shooter, Aircraft target) => Shot(shooter, target).Work;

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
