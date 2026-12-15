using System;
using System.Numerics;
using AllTheCircles.Sim.Flight;

namespace AllTheCircles.Sim
{
    /// <summary>
    /// The cartoon theme's missile game (<see cref="MissileDef.Grip"/>) as a threat meter. A jet builds threat on each enemy
    /// in its boresight (<see cref="World"/>); a shot leaves with that plus the target's heat. In flight the target's heat as
    /// the missile sees it adds threat and turning and spending energy in the turn take it off; a flare whose threat beats
    /// the jet's by the pull margin takes the missile; none left, it is shaken off. The sim and both cues use these numbers.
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

        /// <summary>The threat <paramref name="t"/>'s heat adds for any seeker: everyone's the same.</summary>
        public static float HeatThreat(MissileDef d, Aircraft t) => d.GripHeat * HeatShare(t);

        /// <summary>A shooter's threat on a target, in its parts: built in the boresight (theirs alone) and the target's heat.</summary>
        public struct Start
        {
            public float Built, Heat;
            public float Total => Built + Heat;
        }

        /// <summary>The threat a missile fired now from <paramref name="shooter"/> at <paramref name="target"/> would leave with.</summary>
        public static Start StartLock(Aircraft shooter, Aircraft target)
        {
            var d = shooter.MissileKind;
            shooter.Built.TryGetValue(target.Id, out float built);
            return new Start { Built = built, Heat = HeatThreat(d, target) };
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

        /// <summary>The threat flare <paramref name="f"/> of <paramref name="t"/>'s holds for a missile at <paramref name="from"/>: it fades as it burns.</summary>
        public static float FlareThreatOf(MissileDef d, Aircraft t, Vector3 from, Flare f) =>
            d.FlareThreat * FlareEffect(t, Aspect(t, from)) * SimMath.Clamp01(1f - f.Age / WeaponDefs.Flare.BurnTime);

        /// <summary>The pull line: at or under this much threat, a fresh flare from <paramref name="t"/> takes a missile at <paramref name="from"/>.</summary>
        public static float PullLine(MissileDef d, Aircraft t, Vector3 from) => PullAt(d, t, Aspect(t, from));

        private static float PullAt(MissileDef d, Aircraft t, float aspect) => d.FlareThreat * FlareEffect(t, aspect) / d.PullMargin;

        /// <summary>The effects on <paramref name="m"/>'s threat on <paramref name="t"/> now, a second: the heat it sees adds, the turn takes off.</summary>
        public static void Rates(Missile m, Aircraft t, out float dot, out float heal)
        {
            dot = Dot(m.Def, t, m.Position);
            heal = TurnHeal(m.Def, t);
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

        /// <summary>
        /// What each effort does to the threat by the time the missile arrives: the turn's take less the heat it keeps adding,
        /// and with flares the pull line too (the threat only has to fall that far for a flare to take it).
        /// </summary>
        public struct Plan
        {
            public float Grip, ToGo, Pull;
            public float FlyOn, Sustained, MaxTurn, MaxTurnAndFlares; // threat taken off by the time it arrives (with flares: and the line)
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
                MaxTurnAndFlares = max + (me.Flares > 0 ? PullAt(d, me, Beam) : 0f),
                Pull = me.Flares > 0 ? PullAt(d, me, Beam) : 0f,
            };
        }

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
        /// straight on, the threat it leaves with, and what the target's best defence (the hardest turn to the beam, less the heat
        /// it keeps adding, down to their flares' pull line) takes off by impact.
        /// </summary>
        public static Read Shot(Aircraft shooter, Aircraft target)
        {
            var d = shooter.MissileKind;
            var o = Fly(d, shooter.Position + shooter.Forward * 4f, shooter.Velocity + shooter.Forward * 15f, d.LaunchMass, 0f, target);
            var r = new Read { Reaches = o.Reaches, Time = o.Time, Lock = StartLock(shooter, target) };
            if (!o.Reaches) return r;
            float t = o.Time;
            r.Best = TurnHealOver(d, target, true, t) + (target.Flares > 0 ? PullAt(d, target, Beam) : 0f)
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
