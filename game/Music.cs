using Godot;

namespace AllTheCircles.Game
{
    /// <summary>
    /// Quiet background music, on trial (docs/decisions.md, 2026-12-23): one track for the menus, one until an enemy is near,
    /// one for the fight, and one for the final kill's replay. It says nothing the player's own sensors don't, and drops
    /// under the warnings, which carry the information. The files are in game/music.
    /// </summary>
    public partial class Music : Node
    {
        public GameRoot Root;
        public Sfx Sfx;

        public enum Track { None, Menu, Start, Fight, FinalKill }

        /// <summary>The player's volume, 0 (off) to 1; Settings and the F1 Music page set it.</summary>
        public static float Volume = 0.5f;
        /// <summary>NM: a known enemy nearer than this starts the fight's track.</summary>
        public static float FightNm = 5f;
        /// <summary>Share of its level the music keeps while a warning or lock tone sounds.</summary>
        public static float UnderWarnings = 0.35f;

        /// <summary>The level at full volume. The volume is squared, so its default of a half plays 18 dB under the files.</summary>
        private const float FullGain = 0.5f;
        /// <summary>The fight is over once nobody has been known within this many times <see cref="FightNm"/> for this long.</summary>
        private const float CalmRange = 1.4f, CalmTime = 20f;
        private const float FadeTime = 1.5f, DuckTime = 0.1f, UnduckTime = 1f;

        private static readonly string[] Files = { null, "music_closing", "music_menu", "music_fight", "music_victory" };

        private readonly AudioStreamPlayer[] _players = new AudioStreamPlayer[Files.Length];
        private readonly float[] _level = new float[Files.Length];
        private float _duck = 1f, _calm;
        private object _match;

        public Track Current { get; private set; }

        public override void _Ready()
        {
            ProcessMode = ProcessModeEnum.Always;
            for (int i = 1; i < Files.Length; i++)
            {
                var stream = Load($"res://game/music/{Files[i]}.ogg");
                if (stream == null) { GD.PushWarning($"No music: {Files[i]}.ogg"); continue; }
                stream.Loop = i != (int)Track.FinalKill;
                AddChild(_players[i] = new AudioStreamPlayer { Stream = stream });
            }
        }

        // The file itself when it is there: a play folder that has just been updated has not imported it. An exported game
        // only has the imported one.
        private static AudioStreamOggVorbis Load(string path) =>
            FileAccess.FileExists(path) ? AudioStreamOggVorbis.LoadFromFile(path) : GD.Load<AudioStreamOggVorbis>(path);

        /// <summary>Every frame, in real time (the final kill's replay slows the engine, not the music).</summary>
        public void Tick(float dt)
        {
            var next = Pick(dt);
            if (next != Current)
            {
                GD.Print($"[music] {next}");
                Current = next;
                int n = (int)next;
                if (_players[n] != null && (_level[n] == 0f || next == Track.FinalKill)) // one still fading out just comes back
                {
                    _level[n] = next == Track.FinalKill ? 1f : 0f;
                    _players[n].Play();
                }
            }

            bool warned = Sfx.Warning;
            _duck = Mathf.MoveToward(_duck, warned ? UnderWarnings : 1f, dt / (warned ? DuckTime : UnduckTime));
            for (int i = 1; i < _players.Length; i++)
            {
                if (_players[i] == null) continue;
                _level[i] = Mathf.MoveToward(_level[i], i == (int)Current ? 1f : 0f, dt / FadeTime);
                if (_level[i] == 0f && i != (int)Current) { if (_players[i].Playing) _players[i].Stop(); }
                else _players[i].VolumeDb = Mathf.LinearToDb(Mathf.Max(_level[i] * _duck * Volume * Volume * FullGain, 1e-5f));
            }
        }

        private Track Pick(float dt)
        {
            if (Root.Phase == Phase.Debrief) return Track.None;
            if (Root.World == null) { _match = null; return Track.Menu; }
            if (Root.World != _match) { _match = Root.World; _calm = 0f; return Track.Start; }
            if (Root.Phase == Phase.Over)
                return Root.KillCamPlaying || Current == Track.FinalKill ? Track.FinalKill : Track.None; // it plays out over the results
            if (Current is not (Track.Start or Track.Fight)) return Track.Start;
            if (Root.Phase != Phase.Playing || Root.Player is not { Alive: true }) return Current;

            // Only enemies the player's side can see: the music must not give away one it can't.
            float nm = Root.NearestKnownRange() / Conv.NauticalMile;
            if (nm <= FightNm) { _calm = 0f; return Track.Fight; }
            if (Current == Track.Start) return Track.Start;
            _calm = nm > FightNm * CalmRange ? _calm + dt : 0f;
            return _calm > CalmTime ? Track.Start : Track.Fight;
        }
    }
}
