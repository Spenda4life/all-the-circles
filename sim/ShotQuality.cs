using System;
using System.Numerics;

namespace AllTheCircles.Sim
{
    /// <summary>
    /// How good a missile shot is, and how hard it is to defeat one (the cartoon theme's shot and threat cues). Both ask
    /// the missile's own equations of motion (<see cref="MissileFlight"/>) and its seeker (heat against detection range,
    /// the gimbal, the short memory) one question: does it still reach a target that flies a given escape from now? The
    /// target flies at constant speed and its heat is its engine's now. Flares are judged by how bright a fresh one looks
    /// against the jet in the last seconds, when the dispenser works.
    /// </summary>
    public static class ShotQuality
    {
        private const float Dt = 1f / 20f;
        private const float CrossAt = 1.3f; // s to go: a defending jet stops beaming and swings across the missile's nose

        /// <summary>The ways a target can answer a shot.</summary>
        public enum Escape { FlyOn, BreakLeft, BreakRight, Drag }

        /// <summary>
        /// The defence: turn to the beam (the missile 90° off the nose, level), where the jet is dim and the missile must
        /// pull lead; in the last moment, swing across its nose. <paramref name="side"/> +1 puts the missile on the left.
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

        /// <summary>A fly-out's result: whether it arrives, and how much brighter than the jet a fresh flare looked at best in the flare window.</summary>
        public struct Outcome { public bool Reaches; public float FlareRatio; }

        /// <summary>
        /// The odds a flare pair decoys a seeker when a flare looks <paramref name="ratio"/> times as bright as the jet: each
        /// seeker needs between 1 and 1 + its rejection (<see cref="MissileDef.FlareRejection"/>), evenly.
        /// </summary>
        public static float FlareOdds(float ratio) => SimMath.Clamp01((ratio - 1f) / WeaponDefs.Missile.FlareRejection);

        /// <summary>
        /// Fly a missile in this state at <paramref name="t"/>, flying <paramref name="escape"/> with turns of
        /// <paramref name="turnAccel"/> m/s²: does it arrive before the seeker loses it, the motor-less missile slows or it
        /// overshoots? On the way, drop a pair every dispenser interval while it is in the flare window and fly them as the world
        /// does (<see cref="World.StepFlare"/>, one flare for the pair); note how much brighter than the jet the brightest one
        /// inside the seeker's gate looks. A jet that turns hard leaves its flares outside the gate.
        /// </summary>
        public static Outcome Fly(MissileDef d, Vector3 pos, Vector3 vel, float mass, float age, Aircraft t, Escape escape, float turnAccel)
        {
            var fl = WeaponDefs.Flare;
            float ratio = 0f, nextPair = 0f, gate = d.TrackGate * SimMath.Deg2Rad;
            var flares = new System.Collections.Generic.List<Flare>(8);
            Vector3 tp = t.Position;
            float speed = Math.Max(t.Speed, 1f);
            Vector3 dir = SimMath.SafeNormalize(t.Velocity, t.Forward);
            float turn = turnAccel / speed * Dt;
            float side = escape == Escape.BreakLeft ? 1f : escape == Escape.BreakRight ? -1f : 0f;
            Vector3 dragLine = SimMath.SafeNormalize(SimMath.Flat(tp - pos), dir);
            Vector3 lastSeen = SimMath.SafeNormalize(tp - pos, vel);
            float blind = 0f;
            for (; age < d.MaxAge; age += Dt)
            {
                // The seeker: is the jet inside the gimbal and bright enough to see at this range?
                float dist = Vector3.Distance(tp, pos);
                bool sees = dist <= Heat.DetectRange(d, Heat.Of(t, pos, tp, dir))
                         && SimMath.Angle(vel, tp - pos) <= d.GimbalHalfAngle * SimMath.Deg2Rad;
                Vector3 want;
                if (sees)
                {
                    blind = 0f;
                    lastSeen = SimMath.SafeNormalize(tp - pos, lastSeen);
                    want = MissileFlight.Guidance(d, pos, vel, tp, dir * speed);
                }
                else
                {
                    blind += Dt;
                    if (blind > d.Memory) return new Outcome { FlareRatio = ratio }; // lost it
                    want = new Vector3(0, SimMath.G, 0);
                }
                Vector3 before = pos, tBefore = tp;
                MissileFlight.Step(d, ref pos, ref vel, ref mass, age, want, Dt);

                float toGo = ToGo(pos, vel, tp, dir * speed);
                nextPair -= Dt;
                if (toGo < fl.AutoFirst && toGo > fl.AutoLast && nextPair <= 0f)
                {
                    nextPair = fl.Interval;
                    flares.Add(new Flare { Position = tp - dir * 5f, Velocity = dir * speed + new Vector3(0, -0.8f * fl.Eject, 0) });
                }
                if (sees && flares.Count > 0)
                {
                    float jet = Heat.Brightness(Heat.Of(t, pos, tp, dir), Vector3.Distance(tp, pos));
                    foreach (var f in flares)
                    {
                        World.StepFlare(f, Dt);
                        float fd = Vector3.Distance(f.Position, pos);
                        if (SimMath.Angle(tp - pos, f.Position - pos) > gate || fd > Heat.DetectRange(d, f.Heat(fl))) continue;
                        ratio = Math.Max(ratio, Heat.Brightness(f.Heat(fl), fd) / Math.Max(jet, 1e-12f));
                    }
                }
                if (turn > 0f && escape != Escape.FlyOn)
                {
                    Vector3 line = escape == Escape.Drag ? dragLine : DefendLine(tp, pos, toGo, side, dir);
                    dir = SimMath.RotateTowards(dir, line, turn);
                }
                tp += dir * speed * Dt;
                if (age >= d.ArmTime && SimMath.ClosestApproach(before, pos, tBefore, tp) <= d.FuseRadius) return new Outcome { Reaches = true, FlareRatio = ratio };
                if (age > d.BurnTime && vel.Length() < d.MinSpeed) break;
                if (Vector3.Dot(tp - pos, vel) < 0f && age > 1f) break; // gone past
            }
            return new Outcome { FlareRatio = ratio };
        }

        /// <summary>The odds of living through it: certain if it never arrives, else the flares' odds (none without flares).</summary>
        public static float Survival(Outcome o, bool flares) => !o.Reaches ? 1f : flares ? FlareOdds(o.FlareRatio) : 0f;

        /// <summary>
        /// A shot fired now from <paramref name="shooter"/> at <paramref name="target"/>: the chance it hits against the
        /// target's best answer, out of flying on, breaking either way or turning away (each at its hardest turn), with its
        /// flares dropped in the window if it has any. Near 0 is a hope-and-pray shot; near 1 there is no way out.
        /// </summary>
        public static float Rate(Aircraft shooter, Aircraft target)
        {
            var d = shooter.MissileKind;
            Vector3 pos = shooter.Position + shooter.Forward * 4f, vel = shooter.Velocity + shooter.Forward * 15f;
            float hard = target.Body.LimitG() * SimMath.G;
            float hit = 1f;
            foreach (Escape e in new[] { Escape.FlyOn, Escape.BreakLeft, Escape.BreakRight, Escape.Drag })
            {
                hit = Math.Min(hit, 1f - Survival(Fly(d, pos, vel, d.LaunchMass, 0f, target, e, e == Escape.FlyOn ? 0f : hard), target.Flares > 0));
                if (hit <= 0f) break;
            }
            return hit;
        }

        /// <summary>The efforts a defence can make, cheapest first.</summary>
        public enum Effort { FlyOn, BestTurn, MaxTurn }
        public const int Efforts = 3;

        /// <summary>
        /// The odds <paramref name="me"/> lives through <paramref name="m"/> for each effort: flying on, the break
        /// (<see cref="DefendLine"/>) at the best turn, which keeps the speed, and the same at the hardest turn, which spends
        /// it; flares dropped in the window, if there are any. The turn buys both geometry and flares that work: on the beam
        /// the jet looks half as hot.
        /// </summary>
        public static void Defence(Missile m, Aircraft me, float[] survival)
        {
            var d = m.Def;
            bool flares = me.Flares > 0;
            if (!m.Homing(me.Id)) { survival[0] = survival[1] = survival[2] = 1f; return; }
            var side = BreakSide(me.Position, me.Forward, m.Position) > 0f ? Escape.BreakLeft : Escape.BreakRight;
            survival[0] = Survival(Fly(d, m.Position, m.Velocity, m.Mass, m.Age, me, Escape.FlyOn, 0f), flares);
            survival[1] = Survival(Fly(d, m.Position, m.Velocity, m.Mass, m.Age, me, side, me.Body.BuffetG() * SimMath.G), flares);
            survival[2] = Survival(Fly(d, m.Position, m.Velocity, m.Mass, m.Age, me, side, me.Body.LimitG() * SimMath.G), flares);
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
                if (t < seconds) { seconds = t; best = m; }
            }
            return best;
        }

        /// <summary>Where the defending jet turns now: the defence line, on the beam nearer its nose.</summary>
        public static Vector3 Break(Missile m, Aircraft me) =>
            DefendLine(me.Position, m.Position, ToGo(m.Position, m.Velocity, me.Position, me.Velocity),
                BreakSide(me.Position, me.Forward, m.Position), me.Forward);
    }
}
