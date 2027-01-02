using AllTheCircles.Game.Audio;
using AllTheCircles.Sim;
using Godot;

namespace AllTheCircles.Game
{
    /// <summary>
    /// How a missile leaves the jet (owner's ask, 2026-12-30): let go from its place on the wing, it falls clear, then the motor
    /// lights with a flash and a burst of smoke and it tears away ahead. Only the picture: the sim's missile starts under the
    /// nose with its motor burning, and the drawn one has caught up with it by <see cref="Settled"/>.
    /// Worked out afresh from its age every frame, so the match, the final kill's replay and the debrief all show the same.
    /// </summary>
    public static class MissileLaunch
    {
        /// <summary>Seconds after the launch the motor lights (when the launch sound's does) and the missile is where the sim has it.</summary>
        public const float Ignite = SoundBank.LaunchIgnition, Settled = 0.75f;
        /// <summary>On the missile, nose toward -Z: where its fire and smoke come out.</summary>
        public static readonly Vector3 Nozzle = new Vector3(0f, 0f, 1.6f);
        private const float Push = 5f; // m/s, off the wing

        /// <summary>
        /// Its nose leads its path in a turn, as a missile steering with its exhaust flies: by this much for each g, up to MostLean.
        /// Worked out from how its path bent since the last frame, so the sim, a snapshot and a replay all show it.
        /// </summary>
        private const float LeanPerG = 1.2f * SimMath.Deg2Rad, MostLean = 40f * SimMath.Deg2Rad, LeanTime = 0.08f;
        private const string LeanKey = "lean", PathKey = "path", AgeKey = "age";

        private static Quaternion Lean(Node3D view, Missile m, Quaternion look)
        {
            Vector3 v = m.Velocity.G(), lean = view.HasMeta(LeanKey) ? view.GetMeta(LeanKey).AsVector3() : Vector3.Zero;
            float since = view.HasMeta(AgeKey) ? m.Age - view.GetMeta(AgeKey).AsSingle() : -1f;
            if (since < 0f || since > 0.25f) lean = Vector3.Zero; // new, or the debrief jumped
            else if (since > 0f)
            {
                Vector3 dir = v.Normalized(), bend = (v - view.GetMeta(PathKey).AsVector3()) / since;
                bend -= bend.Dot(dir) * dir;
                Vector3 want = (bend * (LeanPerG / SimMath.G)).LimitLength(MostLean) * (m.MotorBurning ? 1f : 0.3f); // fins alone: less
                lean += (want - lean) * (1f - Mathf.Exp(-since / LeanTime));
            }
            if (since != 0f) { view.SetMeta(LeanKey, lean); view.SetMeta(PathKey, v); view.SetMeta(AgeKey, m.Age); }
            float by = lean.Length();
            Vector3 axis = v.Cross(lean);
            return by < 1e-3f || axis.LengthSquared() < 1e-6f ? look : new Quaternion(axis.Normalized(), by) * look;
        }

        /// <summary>Seconds since its motor lit, below 0 while it falls. A SAM lights on its launcher.</summary>
        public static float Lit(int shooterId, float age) => shooterId == SamSites.ShooterId ? age : age - Ignite;

        /// <summary>Poses the missile's model for its age, flame and all, and lays its smoke (<paramref name="smoke"/> null: another pass lays it).</summary>
        /// <param name="at">Where the sim has it.</param>
        /// <param name="jet">The model it was fired from, null when it isn't there to be seen.</param>
        public static void Show(Node3D view, Missile m, Vector3 at, float age, Aircraft shooter, JetModel jet, Vector3 eye, SmokeFx smoke, float dt)
        {
            Quaternion look = Lean(view, m, Conv.Look(m.Velocity.G()));
            if (jet != null && age < Settled) (at, look) = Leaving(at, look, age, jet.GlobalPosition, jet.GlobalBasis.GetRotationQuaternion(), shooter.Body.G, jet.Station(shooter.Missiles));
            view.Position = at;
            view.Quaternion = look;
            float lit = Lit(m.ShooterId, age);
            bool burning = m.MotorBurning && lit >= 0f;
            Visuals.ShowFlame(view, burning, eye, lit);
            smoke?.LayRocket(m.Id, burning, at + look * Nozzle, dt, lit, look * Vector3.Forward, jet != null ? shooter.Velocity.G() : Vector3.Zero);
        }

        /// <summary>Falling from <paramref name="station"/> under the jet's own g (up to 4, or in a hard turn it would light far below), then drawn on to <paramref name="at"/>.</summary>
        public static (Vector3, Quaternion) Leaving(Vector3 at, Quaternion look, float age, Vector3 jet, Quaternion rot, float g, Vector3 station)
        {
            float fall = Push * age + 0.5f * SimMath.G * Mathf.Clamp(g, 1f, 4f) * age * age;
            float t = Mathf.Clamp((age - Ignite) / (Settled - Ignite), 0f, 1f), on = t * t * (3f - 2f * t);
            return ((jet + rot * (station + Vector3.Down * fall)).Lerp(at, on), rot.Slerp(look, on).Normalized());
        }
    }
}
