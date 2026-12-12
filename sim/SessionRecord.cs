namespace AllTheCircles.Sim
{
    /// <summary>A change of who flies a seat in an online match (issue #152).</summary>
    public enum SessionEventKind : byte
    {
        /// <summary>The player dropped out: a bot took the seat, or the jet was already down (<see cref="SessionRecord.BotFlies"/>).</summary>
        Drop,
        /// <summary>A bot flies the seat until its returning player's first input arrives.</summary>
        BotTakeover,
        /// <summary>The player who dropped is back for the seat (a bot still flies it until their first input).</summary>
        Rejoin,
        /// <summary>The returned player's first input arrived: they fly the seat again (or spectate their dead jet).</summary>
        FlyingAgain,
    }

    /// <summary>
    /// One change of who flies a seat, as the host saw it (<see cref="Net.OnlineHost.SessionEvents"/>), kept in the replay
    /// (<see cref="Replay.Session"/>) so the debrief can say when a bot flew a player's jet. Never fed to the sim.
    /// </summary>
    public struct SessionRecord
    {
        /// <summary>
        /// The match world's <see cref="World.Ticks"/> when it happened: the ticks already flown, so the next tick is the first
        /// flown under the change (docs/decisions.md, 2026-12-12).
        /// </summary>
        public int Tick;
        public SessionEventKind Kind;
        /// <summary>The seat: the jet's id.</summary>
        public int Seat;
        /// <summary>The player's name.</summary>
        public string Name;
        /// <summary>A <see cref="SessionEventKind.Drop"/>: true when a bot took the seat, false when the jet was already down.</summary>
        public bool BotFlies;

        public override string ToString() => $"{Tick} {Kind} seat {Seat} {Name}{(Kind == SessionEventKind.Drop ? (BotFlies ? " bot" : " down") : "")}";
    }
}
