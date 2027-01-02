using Godot;

namespace AllTheCircles.Game
{
    /// <summary>
    /// The one graphics choice: Normal, or Simple for a PC without a graphics card (owner's ask, 2027-01-02). Simple draws with
    /// OpenGL instead of Vulkan, which old built-in graphics may not have, and draws everything the cheap way. Only the picture
    /// changes: nothing here reaches the sim. Both the renderer and the look are fixed at launch, so a change needs a restart.
    /// </summary>
    public static class Graphics
    {
        // project.godot names this file as its settings override: the engine reads it before it starts the renderer.
        private const string RendererFile = "user://graphics.cfg";
        private const int MaxLines = 720; // what Simple draws the 3D world at, at most; the HUD stays at the screen's own resolution

        /// <summary>This run draws the simple look.</summary>
        public static bool Simple { get; private set; }
        /// <summary>This PC has no Vulkan: the engine fell back to OpenGL by itself, and Normal can't be had.</summary>
        public static bool NoNormal { get; private set; }
        /// <summary>The choice was changed since this run started.</summary>
        public static bool RestartNeeded => _started && !NoNormal && PlayerSettings.SimpleGraphics != _choice;

        private static bool _started, _choice;

        /// <summary>Once per launch, after the settings are loaded and before anything is built. <c>--graphics=simple|normal</c> picks the look for this run only.</summary>
        public static void Start()
        {
            if (_started) return;
            _started = true;
            _choice = PlayerSettings.SimpleGraphics;
            string arg = null;
            foreach (string a in OS.GetCmdlineUserArgs()) if (a.StartsWith("--graphics=")) arg = a.Substring(11);
            // Someone who names a renderer on the command line (the cloud's screenshots) gets the look they chose.
            bool asked = System.Array.Exists(System.Environment.GetCommandLineArgs(), a => a.StartsWith("--rendering-"));
            NoNormal = !_choice && !asked && RenderingServer.GetCurrentRenderingMethod() == "gl_compatibility";
            Simple = arg != null ? arg == "simple" : _choice || NoNormal;
            GD.Print($"[graphics] {(Simple ? "simple" : "normal")}, {RenderingServer.GetCurrentRenderingMethod()}, {RenderingServer.GetVideoAdapterName()}");
        }

        /// <summary>Anti-aliasing and the resolution of the 3D world.</summary>
        public static void Setup(Viewport view)
        {
            if (!Simple) { view.Msaa3D = Viewport.Msaa.Msaa4X; return; }
            view.Msaa3D = Viewport.Msaa.Disabled;
            void Scale() => view.Scaling3DScale = Mathf.Min(1f, MaxLines / Mathf.Max(view.GetWindow().Size.Y, 1f));
            Scale();
            if (_sized) return; // one window for the whole run, whatever scenes come and go
            _sized = true;
            view.GetWindow().SizeChanged += Scale;
        }
        private static bool _sized;

        /// <summary>Leaves the renderer's choice for the next launch, if it isn't there already.</summary>
        public static void SaveRenderer()
        {
            if (FileAccess.FileExists(RendererFile) == PlayerSettings.SimpleGraphics) return;
            if (!PlayerSettings.SimpleGraphics) { DirAccess.RemoveAbsolute(RendererFile); return; }
            using var f = FileAccess.Open(RendererFile, FileAccess.ModeFlags.Write);
            if (f == null) { GD.PushWarning($"Could not save {RendererFile}: {FileAccess.GetOpenError()}"); return; }
            f.StoreString("config_version=5\n\n[rendering]\n\nrenderer/rendering_method=\"gl_compatibility\"\n");
        }

        /// <summary>Closes the game and opens it again with the new choice.</summary>
        public static void Restart(SceneTree tree)
        {
            PlayerSettings.Save();
            // Run from the project rather than from an installed copy, the engine has to be told where the game is.
            OS.SetRestartOnExit(true, OS.HasFeature("editor") ? new[] { "--path", ProjectSettings.GlobalizePath("res://") } : System.Array.Empty<string>());
            tree.Quit();
        }
    }
}
