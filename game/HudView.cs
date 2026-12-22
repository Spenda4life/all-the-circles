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
    }
}
