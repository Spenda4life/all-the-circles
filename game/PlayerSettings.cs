using System;
using AllTheCircles.Sim;
using Godot;

namespace AllTheCircles.Game
{
    /// <summary>
    /// What the Settings page sets, kept between launches in user://settings.cfg: camera distance, mouse look sensitivity,
    /// music volume, the cockpit voice, and the pitch and look inverts; and the bots' difficulty, picked where a match is set up, whether the host's lobby covers the public address, and the graphics (<see cref="Graphics"/>). (Keybinds saves its own page.)
    /// </summary>
    public static class PlayerSettings
    {
        private const string SavePath = "user://settings.cfg", Section = "settings";
        public static float MouseSensitivity = 1f; // mouse look

        public static int BotLevel = BotLevels.Default; // index in BotLevels.All

        public static bool HideAddress; // the host lobby's public address, for streams and screenshots

        public static bool SimpleGraphics; // for a PC without a graphics card; takes effect at the next launch

        private static bool _loaded;
        private static (float, float, float, bool, bool, bool, int, bool, bool, int) _saved, _last;
        private static float _still;

        private static (float, float, float, bool, bool, bool, int, bool, bool, int) Now =>
            (CameraTuning.Distance, MouseSensitivity, Music.Volume, FlightControls.InvertPitch, ChaseCamera.InvertLookX, ChaseCamera.InvertLookY, BotLevel, HideAddress, SimpleGraphics, VoiceClips.Choice);

        /// <summary>Once per launch; coming back from the flight test keeps what is set.</summary>
        public static void Load()
        {
            if (_loaded) return;
            _loaded = true;
            var f = new ConfigFile();
            if (f.Load(SavePath) == Error.Ok)
            {
                CameraTuning.SetDistance(Number(f, "camera_distance", CameraTuning.Distance));
                MouseSensitivity = Mathf.Clamp(Number(f, "mouse_sensitivity", MouseSensitivity), 0.2f, 3f);
                Music.Volume = Mathf.Clamp(Number(f, "music_volume", Music.Volume), 0f, 1f);
                VoiceClips.Choice = Mathf.Clamp((int)Number(f, "cockpit_voice", VoiceClips.Choice), 0, VoiceClips.Names.Length - 1);
                FlightControls.InvertPitch = Flag(f, "invert_pitch", FlightControls.InvertPitch);
                ChaseCamera.InvertLookX = Flag(f, "invert_look_x", ChaseCamera.InvertLookX);
                ChaseCamera.InvertLookY = Flag(f, "invert_look_y", ChaseCamera.InvertLookY);
                BotLevel = Level(f, BotLevel);
                HideAddress = Flag(f, "hide_address", HideAddress);
                SimpleGraphics = Flag(f, "simple_graphics", Flag(f, "simple_scenery", SimpleGraphics)); // the older, smaller choice was for slow PCs too
            }
            _saved = _last = Now;
            Graphics.SaveRenderer(); // in step with the choice, also when that came from an older version's file
        }

        // A hand-edited or damaged value falls back to the default.
        private static float Number(ConfigFile f, string key, float def)
        {
            var v = f.GetValue(Section, key, def);
            return v.VariantType is Variant.Type.Float or Variant.Type.Int && float.IsFinite(v.AsSingle()) ? v.AsSingle() : def;
        }

        private static int Level(ConfigFile f, int def)
        {
            string name = f.GetValue(Section, "bots", "").ToString();
            for (int i = 0; i < BotLevels.All.Count; i++) if (string.Equals(BotLevels.All[i].Name, name, StringComparison.OrdinalIgnoreCase)) return i;
            return def;
        }

        private static bool Flag(ConfigFile f, string key, bool def)
        {
            var v = f.GetValue(Section, key, def);
            return v.VariantType == Variant.Type.Bool ? v.AsBool() : def;
        }

        /// <summary>Every frame: saves a change once it has stood for half a second, so a dragged slider or a spun wheel writes once.</summary>
        public static void Tick(float dt)
        {
            var now = Now;
            _still = now.Equals(_last) ? _still + dt : 0f;
            _last = now;
            if (_still > 0.5f) Save();
        }

        /// <summary>Writes the file if anything changed since it was last written (also when a scene closes).</summary>
        public static void Save()
        {
            if (!_loaded || Now.Equals(_saved)) return;
            _saved = Now; // also when it fails, so a read-only folder doesn't warn every frame
            var f = new ConfigFile();
            f.SetValue(Section, "camera_distance", CameraTuning.Distance);
            f.SetValue(Section, "mouse_sensitivity", MouseSensitivity);
            f.SetValue(Section, "music_volume", Music.Volume);
            f.SetValue(Section, "cockpit_voice", VoiceClips.Choice);
            f.SetValue(Section, "invert_pitch", FlightControls.InvertPitch);
            f.SetValue(Section, "invert_look_x", ChaseCamera.InvertLookX);
            f.SetValue(Section, "invert_look_y", ChaseCamera.InvertLookY);
            f.SetValue(Section, "bots", BotLevels.All[BotLevel].Name);
            f.SetValue(Section, "hide_address", HideAddress);
            f.SetValue(Section, "simple_graphics", SimpleGraphics);
            var err = f.Save(SavePath);
            if (err != Error.Ok) GD.PushWarning($"Could not save {SavePath}: {err}");
            Graphics.SaveRenderer();
        }
    }
}
