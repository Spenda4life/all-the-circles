using System.Collections.Generic;

namespace AllTheCircles.Sim
{
    /// <summary>
    /// What the followed player heard, for the debrief's follow view: whose ears, whether anything is heard now, and the
    /// match's events the playhead has just played over. Told every frame after the clock has moved, it knows playing on from
    /// a jump, so a seek never sets off everything it skipped. The game's Sfx makes the sounds, by the match's own rules.
    /// </summary>
    public sealed class DebriefEars
    {
        /// <summary>Faster than this nothing is heard: at 4x and 8x every bang and pop would land on top of the last.</summary>
        public const float FastestHeard = 2f;
        /// <summary>A friend's clock is put right to the host's in steps this small (seconds) or smaller: not a jump.</summary>
        public const float Correction = 1f;

        /// <summary>The followed jet in the debrief's world, or null.</summary>
        public Aircraft Me { get; private set; }
        public World World { get; private set; }
        /// <summary>Sound is let through. Still so at the end of the match, where the last explosion rings out.</summary>
        public bool On { get; private set; }
        /// <summary>The match is playing: the cockpit's steady sounds (engine, gun, tones) sound too.</summary>
        public bool Playing { get; private set; }
        /// <summary>This frame doesn't follow on from the last: whatever still sounds is of another moment, or another jet.</summary>
        public bool Cut { get; private set; }
        /// <summary>That player had the large TSD up.</summary>
        public bool TsdLarge { get; private set; }
        /// <summary>The events played over since the last frame, in order.</summary>
        public readonly List<SimEvent> Heard = new List<SimEvent>();

        private float _time;

        /// <param name="p">The viewer, its clock moved on by this frame.</param>
        /// <param name="w">The debrief's world, shown at that clock's time; null when the recording can't make one.</param>
        /// <param name="realSeconds">The frame's length.</param>
        /// <param name="watching">A friend mirroring the host's viewer.</param>
        public void Tick(DebriefPlayer p, DebriefWorld w, float realSeconds, bool watching)
        {
            Heard.Clear();
            var me = w != null && p.Camera == DebriefCamera.Follow && p.FollowJet >= 0 ? w.World.Aircraft[p.FollowJet] : null;
            float step = p.Time - _time, slack = watching ? Correction : 0.02f;
            bool jumped = me != Me || step < -slack || step > realSeconds * p.Speed + slack;
            bool wasOn = On;
            Playing = me != null && p.Playing && p.Speed <= FastestHeard;
            On = Playing || (wasOn && !jumped && p.AtEnd);
            Cut = On != wasOn || jumped;
            Me = me;
            World = w?.World;
            TsdLarge = me != null && w.ViewOf(me.Id, p.Time).TsdLarge;
            if (On && !jumped)
            {
                if (step < 0f) return; // put back a little: what was heard already isn't heard twice
                w.EventsBetween(_time, p.Time, Heard);
            }
            _time = p.Time;
        }
    }
}
