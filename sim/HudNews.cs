namespace AllTheCircles.Sim
{
    /// <summary>
    /// What an event of the match puts on one player's HUD: a line in their feed, a message across the middle, the hit
    /// circle. One rule for the match as it is flown and for the debrief's replay of a player's HUD.
    /// </summary>
    public struct HudNews
    {
        /// <summary>A line for the feed, or null.</summary>
        public string Feed;
        /// <summary>A message across the middle, or null; whether it is bad news; and how long it stays, s.</summary>
        public string Toast;
        public bool Bad;
        public float Seconds;
        /// <summary>The player hit someone: the hit circle.</summary>
        public bool Hit;

        /// <summary>Seconds the hit circle shows.</summary>
        public const float HitSeconds = 0.2f;
        /// <summary>Seconds a refused shot's reason shows big.</summary>
        public const float DeniedSeconds = 0.6f;

        /// <param name="viewer">The jet of the player whose HUD it is.</param>
        /// <param name="targetAlive">Whether the event's target, a jet, still flies after it.</param>
        public static HudNews Of(in SimEvent e, int viewer, bool targetAlive)
        {
            var n = new HudNews { Seconds = 1.8f };
            bool did = e.ActorId == viewer, done = e.TargetId == viewer;
            switch (e.Type)
            {
                case SimEventType.Kill:
                    n.Feed = e.Text;
                    if (did && !done) n.Toast = "KILL";
                    break;
                case SimEventType.MissileHit:
                    n.Hit = did && targetAlive; // the hit circle, no HIT text (owner's ask, 2026-12-21)
                    break;
                case SimEventType.BombDropped:
                    if (did) n.Feed = e.Text;
                    break;
                case SimEventType.BombBurst:
                    if (did) n.Feed = $"Your {e.Text}";
                    n.Hit = did && e.TargetId >= 0;
                    break;
                case SimEventType.GroundKill:
                    n.Feed = e.Text;
                    if (did) n.Toast = "TARGET DESTROYED";
                    break;
                case SimEventType.GunHit:
                    n.Hit = did;
                    if (done) { n.Toast = "TAKING GUNFIRE"; n.Bad = true; n.Seconds = 1f; }
                    break;
                case SimEventType.MissileLaunched:
                    if (did) n.Feed = e.Text;
                    break;
                case SimEventType.MissileDefeated:
                    if (done) { n.Toast = "MISSILE DEFEATED"; n.Feed = $"Missile on you: {e.Text}"; }
                    else if (did) n.Feed = $"Your missile: {e.Text}";
                    break;
                case SimEventType.FlaresEmpty:
                    if (did) { n.Toast = "NO FLARES LEFT"; n.Bad = true; }
                    break;
                case SimEventType.MatchOver:
                    n.Feed = e.Text;
                    break;
            }
            return n;
        }

        /// <summary>The feed's line: when, and what.</summary>
        public static string Line(float time, string text) => $"{time:000}  {text}";
        /// <summary>Lines the feed holds.</summary>
        public const int FeedLines = 8;
    }
}
