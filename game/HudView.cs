using System.Collections.Generic;
using AllTheCircles.Sim;
using Godot;

namespace AllTheCircles.Game
{
    /// <summary>
    /// Whose HUD is drawn and what it is drawn from: the player's own while flying (<see cref="GameRoot.LiveView"/>), or in
    /// the debrief the followed jet's as it was then (<see cref="DebriefScreen.HudNow"/>). One drawing code for both, so the
    /// debrief's HUD can't drift from the real one.
    /// </summary>
    public sealed class HudView
    {
        public World World;
        public Aircraft Me;
        /// <summary>The player is flying now: the HUD may read input and show what only matters to someone at the stick.</summary>
        public bool Live;
        /// <summary>The designated enemy (-1: none), where it is as far as the player knows, and whether contact is lost.</summary>
        public int DesignatedId = -1;
        public Vector3? DesignatedPoint;
        public bool DesignationLost, Padlock, TsdLarge;
        /// <summary>The range picked on the large TSD, or -1 for the automatic one.</summary>
        public int TsdZoom = -1;
        public IReadOnlyList<string> Feed;
        /// <summary>The message across the middle, or null.</summary>
        public string Toast;
        public Color ToastColor;
        public bool HitMarker, ShotRefused;
        /// <summary>The debrief jumped in time or to another jet: nothing eased or fading carries over.</summary>
        public bool Jumped;

        // ---- the nose mark, flight path mark and gun pip
        public const float FarMark = 3000f; // m
        /// <summary>
        /// How far out they are drawn: at the gun target's range, so the pip and the target line up on screen however far back
        /// the camera is; well out with none.
        /// </summary>
        public float AimRange = FarMark;

        /// <summary><see cref="AimRange"/> a moment later: eased, so the marks don't jump.</summary>
        public static float EaseMark(World w, Aircraft me, int designated, float range, float dt)
        {
            float mark = me.Alive && (GunField(w, me, designated, out float target) != null || GunTarget(w, me, out target) != null) ? Mathf.Max(target, 100f) : FarMark;
            return range * Mathf.Pow(mark / range, 1f - Mathf.Exp(-6f * dt));
        }

        /// <summary>The airfield, for a gun run on it: when it is what this jet has designated, within the reach of the rounds and 40° of the nose.</summary>
        public static GroundTarget GunField(World w, Aircraft me, int designated, out float range)
        {
            range = 0f;
            var g = w.GetGround(designated);
            if (!World.Hostile(g, me.Team)) return null;
            range = System.Numerics.Vector3.Distance(me.Position, g.AimPoint);
            return range < 2000f && SimMath.Angle(me.Forward, g.AimPoint - me.Position) < Mathf.DegToRad(40f) ? g : null;
        }

        /// <summary>The enemy the gun pip is worked out for: the nearest one seen within 1,800 m and 40° of the nose.</summary>
        public static Aircraft GunTarget(World w, Aircraft me, out float range)
        {
            Aircraft t = null;
            range = 1800f;
            foreach (var id in me.KnownContacts)
            {
                var a = w.Get(id);
                if (a == null || !a.Alive) continue;
                float d = System.Numerics.Vector3.Distance(me.Position, a.Position);
                if (d > range || SimMath.Angle(me.Forward, a.Position - me.Position) > Mathf.DegToRad(40f)) continue;
                range = d;
                t = a;
            }
            return t;
        }
    }
}
