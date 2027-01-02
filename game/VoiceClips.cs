using AllTheCircles.Game.Audio;
using Godot;

namespace AllTheCircles.Game
{
    /// <summary>The recorded words of the cockpit voice (game/voice) and which voice the player has picked on Settings.</summary>
    public static class VoiceClips
    {
        /// <summary>What Settings offers, first off. One letter per voice: game/voice/A_pull_up.wav.</summary>
        public static readonly string[] Names = { "off", "A", "B", "C" };
        public const int Default = 1;
        public static int Choice = Default;

        /// <summary>One clip of the picked voice, or null (off, or no such file).</summary>
        public static Buf Load(int choice, string word)
        {
            if (choice <= 0 || choice >= Names.Length) return null;
            string path = $"res://game/voice/{Names[choice]}_{word}.wav";
            // The file itself when it is there, as with the music: a play folder just updated has not imported it.
            var wav = FileAccess.FileExists(path) ? AudioStreamWav.LoadFromFile(path) : GD.Load<AudioStreamWav>(path);
            if (wav == null || wav.Format != AudioStreamWav.FormatEnum.Format16Bits || wav.Stereo || wav.MixRate != Dsp.Sr)
            {
                GD.PushWarning($"No voice: {path}");
                return null;
            }
            byte[] d = wav.Data;
            var b = new Buf(d.Length / 2);
            for (int i = 0; i < b.Length; i++) b.L[i] = b.R[i] = (short)(d[2 * i] | d[2 * i + 1] << 8) / 32768f;
            return b;
        }
    }
}
