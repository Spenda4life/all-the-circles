using System;
using AllTheCircles.Sim;
using Godot;

namespace AllTheCircles.Game
{
    /// <summary>
    /// The missile's-eye view (owner's idea, 2026-12-24): a small second picture of the match from the most urgent missile homing
    /// on the player, looking where it flies. It renders only while there is one. The HUD draws it (<see cref="Hud"/>).
    /// </summary>
    public partial class MissileCam : SubViewport
    {
        /// <summary>On the Settings page.</summary>
        public static bool On = true;

        /// <summary>There is a picture to show, and this is the missile it is from.</summary>
        public bool Showing => _missile != null;
        public Camera3D Cam { get; private set; }

        private Missile _missile;

        public MissileCam()
        {
            Name = "MissileCam";
            Size = new Vector2I(400, 225);
            RenderTargetUpdateMode = UpdateMode.Disabled;
            HandleInputLocally = false;
            AddChild(Cam = new Camera3D { Near = 0.3f, Far = 60000f, Fov = 40f, Current = true });
        }

        /// <param name="m">The missile to look from, or null for none.</param>
        /// <param name="at">Where it is drawn this frame.</param>
        public void Follow(Missile m, Vector3 at)
        {
            _missile = On ? m : null;
            RenderTargetUpdateMode = Showing ? UpdateMode.Always : UpdateMode.Disabled;
            if (!Showing) return;
            var look = Conv.Look(m.Velocity.G());
            Cam.Transform = new Transform3D(new Basis(look), at + look * Vector3.Forward * 3f); // ahead of its nose
        }
    }
}
