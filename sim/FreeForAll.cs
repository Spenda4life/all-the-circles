using System;
using System.Collections.Generic;
using System.Numerics;

namespace AllTheCircles.Sim
{
    /// <summary>
    /// The free-for-all's own rules (owner, 2026-12-30: "getting killed should respawn you and first to 5 kills wins"). A jet that goes
    /// down is back a few seconds later, whole and with full stores, wherever it is safest. Only shooting another jet down scores. So
    /// that a match always ends, nobody comes back from <see cref="SimConfig.RespawnsEnd"/> on, and only then do the SAM sites
    /// close in on the middle (<see cref="SamSites"/>): the last one flying ends it, and the most kills win.
    /// </summary>
    public sealed partial class World
    {
        /// <summary>When a jet that went down at this time is back, s; 0: never.</summary>
        public float BackAt(float down) => FreeForAll && down < SimConfig.RespawnsEnd ? down + SimConfig.RespawnDelay : 0f;

        /// <summary>A jet that is down and will be back.</summary>
        public bool ComesBack(Aircraft a) => !a.Alive && a.RespawnAt > 0f && State == MatchState.Running;

        private void Respawns()
        {
            foreach (var a in Aircraft)
                if (ComesBack(a) && Time >= a.RespawnAt) Respawn(a);
        }

        private void Respawn(Aircraft a)
        {
            var (position, forward) = RespawnPlace(a);
            a.Renew(position, forward, SimConfig.SpawnSpeed);
            a.Clearance = position.Y - Surface(position);
            foreach (var blips in Sweep) blips.Remove(a.Id); // the old jet's
            foreach (var b in Aircraft)
            {
                b.RadarSaw.Remove(a.Id);
                b.Pilot?.Respawned(b, a);
            }
        }

        /// <summary>
        /// Of the places round the middle that no SAM site reaches, now or soon, the one that is farthest from everyone flying. Being on
        /// somebody's tail there, or having them on ours, counts as being much nearer. Always facing the middle, as at the start.
        /// </summary>
        private (Vector3 Position, Vector3 Forward) RespawnPlace(Aircraft me)
        {
            const int bearings = 24;
            (Vector3 Position, Vector3 Forward) best = default;
            float most = float.NegativeInfinity;
            for (int ring = 1; ring <= 3; ring++)
                for (int k = 0; k < bearings; k++)
                {
                    Vector3 outward = SimMath.Yaw(SimMath.Forward, StartHeading + k * 2f * MathF.PI / bearings);
                    Vector3 at = outward * (SimConfig.RespawnRadius * ring / 3f);
                    float score = Math.Min(0f, SamSites.Room(this, at, Time + SimConfig.SamWarn)) * 10f; // only if nowhere is free of them
                    float near = 2f * SimConfig.RespawnRadius;
                    at.Y = ClearAltitude(at, -outward);
                    foreach (var o in Aircraft)
                    {
                        if (!o.Alive || o == me) continue;
                        Vector3 to = o.Position - at;
                        bool behindHim = SimMath.Angle(o.Forward, to) < RespawnTail && SimMath.Angle(-outward, to) < RespawnTail;
                        bool behindUs = SimMath.Angle(-outward, -to) < RespawnTail && SimMath.Angle(o.Forward, -to) < RespawnTail;
                        near = Math.Min(near, to.Length() * (behindHim || behindUs ? 0.4f : 1f));
                    }
                    score += near;
                    if (score > most) { most = score; best = (at, -outward); }
                }
            return best;
        }
        private const float RespawnTail = 60f * SimMath.Deg2Rad;

        /// <summary>
        /// The first to <see cref="SimConfig.KillsToWin"/> kills wins. Once nobody comes back, the last one flying ends the match, and it goes
        /// to whoever has the most kills. Level on kills: to one still flying, then to who was hurt less, then to the one with more energy;
        /// but a draw if the last ones flying, level on the most kills, went down in a mid-air (owner, 2026-12-30).
        /// </summary>
        private void CheckFreeForAll()
        {
            int left = 0, most = 0;
            foreach (var a in Aircraft)
            {
                if (a.Alive || ComesBack(a)) left++;
                most = Math.Max(most, a.Kills);
            }
            if (most < SimConfig.KillsToWin && left > 1 && Time < TimeLimit) return;
            State = MatchState.Over;
            Aircraft best = null;
            foreach (var a in Aircraft)
                if (a.Kills == most && (best == null || Ahead(a, best))) best = a;
            int together = 0;
            if (_midAir && !best.Alive) foreach (var f in _fell) if (f.Jet.Kills == most) together++;
            Winner = Time >= TimeLimit && most == 0 || together > 1 ? -1 : best.Team;
            Emit(SimEventType.MatchOver, -1, -1, Vector3.Zero, WinnerText(true, Winner, id => Get(id).Name));
        }

        private bool Ahead(Aircraft a, Aircraft b)
        {
            if (a.Alive != b.Alive) return a.Alive;
            if (!a.Alive && a.DownAt != b.DownAt) return a.DownAt > b.DownAt;
            float ha = Hull(a), hb = Hull(b);
            return ha != hb ? ha > hb : Energy(a) > Energy(b);
        }

        /// <summary>A jet's health, or what it had when it went down this tick.</summary>
        private float Hull(Aircraft a)
        {
            foreach (var f in _fell) if (f.Jet == a) return f.Hull;
            return a.Health;
        }
    }
}
