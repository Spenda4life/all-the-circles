using Godot;

namespace AllTheCircles.Game
{
    /// <summary>
    /// Quiet recorded music (game/music): one track on the menus and one over the final kill's replay. None during a match,
    /// where sound carries information (owner, 2026-12-23).
    /// </summary>
    public partial class Music : Node
    {
        public GameRoot Root;

        public enum Track { None, Menu, FinalKill }

        /// <summary>The player's volume, 0 (off) to 1, set on Settings.</summary>
        public static float Volume = 0.5f;

        /// <summary>The level at full volume. The volume is squared, so its default of a half plays 18 dB under the files.</summary>
        private const float FullGain = 0.5f;
        private const float FadeTime = 1.5f;

        private static readonly string[] Files = { null, "music_fight", "music_victory" };

        private readonly AudioStreamPlayer[] _players = new AudioStreamPlayer[Files.Length];
        private readonly float[] _level = new float[Files.Length];

        public Track Current { get; private set; }

        public override void _Ready()
        {
            ProcessMode = ProcessModeEnum.Always;
            for (int i = 1; i < Files.Length; i++)
            {
                var stream = Load($"res://game/music/{Files[i]}.ogg");
                if (stream == null) { GD.PushWarning($"No music: {Files[i]}.ogg"); continue; }
                stream.Loop = i == (int)Track.Menu;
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
            var next = Pick();
            if (next != Current)
            {
                GD.Print($"[music] {next}");
                Current = next;
                int n = (int)next;
                if (_players[n] != null && (_level[n] == 0f || next == Track.FinalKill)) // the menu's, still fading out, just comes back
                {
                    _level[n] = next == Track.FinalKill ? 1f : 0f;
                    _players[n].Play();
                }
            }

            for (int i = 1; i < _players.Length; i++)
            {
                if (_players[i] == null) continue;
                _level[i] = Mathf.MoveToward(_level[i], i == (int)Current ? 1f : 0f, dt / FadeTime);
                if (_level[i] == 0f && i != (int)Current) { if (_players[i].Playing) _players[i].Stop(); }
                else _players[i].VolumeDb = Mathf.LinearToDb(Mathf.Max(_level[i] * Volume * Volume * FullGain, 1e-5f));
            }
        }

        private Track Pick()
        {
            if (Root.Phase == Phase.Debrief) return Track.None;
            if (Root.World == null) return Track.Menu;
            // It starts with the replay and plays out over the results.
            return Root.Phase == Phase.Over && (Root.KillCamPlaying || Current == Track.FinalKill) ? Track.FinalKill : Track.None;
        }
    }
}
