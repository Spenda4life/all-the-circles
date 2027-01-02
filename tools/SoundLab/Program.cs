using System;
using System.IO;
using System.Linq;
using AllTheCircles.Game.Audio;

// Renders the game's synthesised sounds to WAV for auditioning. Same code the game runs (game/Audio).
//   dotnet run -c Release --project tools/SoundLab        -> tools/SoundLab/out/*.wav

string outDir = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "../../../out"));
if (args.Length > 0) outDir = Path.GetFullPath(args[0]);
Directory.CreateDirectory(outDir);

void Save(string name, Buf b) { Wav.Write(Path.Combine(outDir, name + ".wav"), b); Console.WriteLine($"  {name}.wav  {b.Length / (float)Dsp.Sr:0.00}s"); }

Console.WriteLine($"Rendering to {outDir}");

// ---- one-shots
for (uint i = 1; i <= 3; i++) Save($"missile_launch_{i}", SoundBank.MissileLaunch(i * 101u, true));
Save("missile_launch_other_jet_800m", Lab.Distant(SoundBank.MissileLaunch(77u, false), 800f));
Save("missile_hit_1500m", Lab.Distant(SoundBank.Explosion(5u, false), 1500f));
Save("jet_explodes_600m", Lab.Distant(SoundBank.Explosion(9u, true), 600f));
for (uint i = 1; i <= 4; i++) Save($"flare_pair_{i}", SoundBank.FlarePair(i * 31u));
Save("flares_empty", SoundBank.DispenserEmpty(3u));
{
    // Flares held for 3 s: the sim drops a pair every 0.5 s, and the game lets two of ours sound at once (Sfx.MaxOwnFlares).
    var tl = new Lab.Timeline(4.5f);
    for (int k = 0; k < 6; k++) tl.At(0.2f + k * 0.5f, SoundBank.FlarePair(31u * (uint)(k % 4 + 1)), k < 4 ? 0.2f + (k + 2) * 0.5f : -1f);
    Save("flares_held_3s", tl.Render());
}

// ---- avionics
{
    var tl = new Lab.Timeline(9f);
    tl.Seeker = t =>
    {
        // Hunting, settling, solid lock, a friend gets in the way, clear again, then the target slips out.
        if (t < 0.3f) return (false, 0f, false, false);
        if (t < 3.3f) { float q = Math.Clamp((t - 0.6f) / 2.7f, 0f, 1f); return (true, q * MathF.Sqrt(q), false, false); }
        if (t < 5.5f) return (true, 1f, true, false);
        if (t < 6.7f) return (true, 1f, true, true);
        if (t < 8f) return (true, 1f, true, false);
        return (false, 0f, false, false);
    };
    Save("lock_offensive_seeker", tl.Render());
}
{
    // A missile seen on us at 1 s, beaten at 8 s.
    var tl = new Lab.Timeline(9f);
    tl.Caution = t => t >= 1f && t < 8f;
    Save("master_caution_missile_inbound", tl.Render());
}

// ---- scenarios: the pieces together, as in a fight
{
    var tl = new Lab.Timeline(10f);
    tl.Seeker = t => t < 0.2f || t >= 3.6f ? (false, 0f, false, false) :
        t < 2.6f ? (true, MathF.Pow(Math.Clamp((t - 0.3f) / 2.3f, 0f, 1f), 1.5f), false, false) : (true, 1f, true, false);
    tl.At(3.6f, SoundBank.MissileLaunch(202u, true));
    tl.At(3.6f + 6f + 1500f / 343f * 0.25f - 1.5f, Lab.Distant(SoundBank.Explosion(12u, false), 1500f));
    Save("scene_offense_lock_and_shoot", tl.Render());
}
{
    var tl = new Lab.Timeline(11f);
    tl.Caution = t => t >= 3.15f && t < 8f;
    tl.At(3.15f, Lab.Distant(SoundBank.MissileLaunch(55u, false), 1800f));
    // Flares held from 2.5 s to go: a pair every 0.5 s, two at most sounding.
    for (int k = 0; k < 4; k++) tl.At(5.8f + k * 0.5f, SoundBank.FlarePair(11u + (uint)k), k < 2 ? 5.8f + (k + 2) * 0.5f : -1f);
    tl.At(8.4f, Lab.Distant(SoundBank.Explosion(4u, false), 900f));
    Save("scene_defense_spiked_launch_flares", tl.Render());
}

// ---- the cockpit voice (game/voice): on its own, then with a growl and a missile warning going, as the game mixes them
string voices = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "../../../../../game/voice"));
foreach (string file in Directory.GetFiles(voices, "*_pull_up.wav").OrderBy(f => f, StringComparer.Ordinal))
{
    string v = Path.GetFileName(file)[..^"_pull_up.wav".Length];
    Lab.Timeline Scene(float seconds) => new Lab.Timeline(seconds)
    {
        Voice = new CockpitVoice { PullUp = Wav.Read(file), Altitude = Wav.Read(Path.Combine(voices, v + "_altitude.wav")) },
        Altitude = 0.4f, PullUp = t => t >= 3.2f && t < 5.4f,
    };
    Save($"voice_{v}", Scene(6.5f).Render());
    var busy = Scene(7.5f);
    busy.Seeker = t => (t < 3.6f, Math.Clamp(t / 2.5f, 0f, 1f), t > 2.5f, false);
    busy.Caution = t => t >= 2.6f && t < 7f;
    Save($"scene_voice_{v}_with_missile", busy.Render());
}
Console.WriteLine("Done.");

static class Lab
{
    /// <summary>What the game does to a sound far away: quieter, darker, a little later.</summary>
    public static Buf Distant(Buf src, float d, float refDist = 600f)
    {
        float x = d / refDist, g = 1f / (1f + x * x) * 0.8f + 0.2f / (1f + x);
        float c = Dsp.OnePole(14000f / (1f + d / 700f));
        var b = new Buf(src.Length);
        float l = 0f, r = 0f;
        for (int i = 0; i < src.Length; i++)
        {
            l += (src.L[i] - l) * c; r += (src.R[i] - r) * c;
            b.L[i] = l * g; b.R[i] = r * g;
        }
        return b;
    }

    public sealed class Timeline
    {
        public Func<float, (bool active, float q, bool locked, bool blocked)> Seeker;
        public Func<float, bool> Caution, PullUp;
        public CockpitVoice Voice;
        public float Altitude; // s, when it is said
        private readonly Buf _mix;
        public Timeline(float seconds) { _mix = new Buf(seconds); }

        /// <param name="cutAt">If not negative, fade the sound out over 20 ms from this time, as the game cuts old flare pairs.</param>
        public void At(float t, Buf b, float cutAt = -1f)
        {
            int s0 = (int)(t * Dsp.Sr), fade = Dsp.Sr / 50, cut = cutAt < 0f ? int.MaxValue : (int)((cutAt - t) * Dsp.Sr);
            for (int i = 0; i < b.Length && s0 + i < _mix.Length; i++)
            {
                float g = i < cut ? 1f : 1f - (i - cut) / (float)fade;
                if (g <= 0f) break;
                _mix.L[s0 + i] += b.L[i] * 0.7f * g; _mix.R[s0 + i] += b.R[i] * 0.7f * g;
            }
        }

        public Buf Render()
        {
            const int N = 256;
            var seeker = new SeekerTone(); var caution = new MasterCaution();
            var cl = new Comms(); var cr = new Comms();
            float[] l = new float[N], r = new float[N];
            for (int s0 = 0; s0 < _mix.Length; s0 += N)
            {
                float t = s0 * Dsp.Inv;
                Array.Clear(l); Array.Clear(r);
                bool missile = false;
                if (Caution != null) missile = caution.On = Caution(t);
                if (Seeker != null)
                {
                    var k = Seeker(t);
                    seeker.Active = k.active; seeker.Progress = k.q; seeker.Locked = k.locked; seeker.Blocked = k.blocked;
                }
                bool talking = false;
                if (Voice != null)
                {
                    if (t >= Altitude && t - N * Dsp.Inv < Altitude) Voice.SayAltitude();
                    Voice.PullUpOn = PullUp(t);
                    talking = Voice.Talking;
                    Voice.Render(l, r, N, missile ? 0.8f : 1f);
                }
                seeker.Render(l, r, N, (missile ? 0.55f : 1f) * (talking ? 0.6f : 1f));
                caution.Render(l, r, N, 1f);
                for (int i = 0; i < N && s0 + i < _mix.Length; i++)
                {
                    _mix.L[s0 + i] += cl.Tick(l[i]);
                    _mix.R[s0 + i] += cr.Tick(r[i]);
                }
            }
            for (int i = 0; i < _mix.Length; i++) { _mix.L[i] = MathF.Tanh(_mix.L[i]); _mix.R[i] = MathF.Tanh(_mix.R[i]); }
            return _mix;
        }
    }
}

static class Wav
{
    /// <summary>A 16-bit mono WAV at the game's rate, as in game/voice.</summary>
    public static Buf Read(string path)
    {
        byte[] d = File.ReadAllBytes(path);
        int at = d.AsSpan().IndexOf("data"u8) + 8;
        var b = new Buf((d.Length - at) / 2);
        for (int i = 0; i < b.Length; i++) b.L[i] = b.R[i] = BitConverter.ToInt16(d, at + 2 * i) / 32768f;
        return b;
    }

    public static void Write(string path, Buf b)
    {
        using var w = new BinaryWriter(File.Create(path));
        int n = b.Length, bytes = n * 4;
        w.Write("RIFF"u8); w.Write(36 + bytes); w.Write("WAVE"u8);
        w.Write("fmt "u8); w.Write(16); w.Write((short)1); w.Write((short)2); w.Write(Dsp.Sr); w.Write(Dsp.Sr * 4); w.Write((short)4); w.Write((short)16);
        w.Write("data"u8); w.Write(bytes);
        for (int i = 0; i < n; i++)
        {
            w.Write((short)(Math.Clamp(b.L[i], -1f, 1f) * 32000f));
            w.Write((short)(Math.Clamp(b.R[i], -1f, 1f) * 32000f));
        }
    }
}
