using Godot;

namespace AllTheCircles.Game
{
    /// <summary>
    /// The look (experiment branch "ambiguous-cartoon"): flying triangles in a cartoon world, no instruments, sensors or
    /// tactical displays, and point-to-fly controls, so positioning, turning and energy are all there is to look at.
    /// The sim underneath is the same. <c>--realistic</c> on the command line brings the jets and the HUD back, to compare.
    /// </summary>
    public static class GameTheme
    {
        public static bool Cartoon = true;

        public static void ReadArgs()
        {
            if (System.Array.IndexOf(OS.GetCmdlineUserArgs(), "--realistic") >= 0) Cartoon = false;
            // Countermeasures are the player's: a button, and how much it takes to beat a missile on screen. Bots drop their own.
            Sim.WeaponDefs.Flare.Auto = !Cartoon;
            // ...and beating a missile is draining its grip by turning and flares (MissileDef.Grip), shown as a bar.
            Sim.WeaponDefs.Missile.Grip = Cartoon;
        }
    }

    /// <summary>What the match needs from a drawn aircraft: the jet model or the cartoon triangle.</summary>
    public interface IJetView
    {
        /// <summary>Show the flight state. Called every drawn frame.</summary>
        void Show(Sim.Flight.FlightBody b, float dt, bool frozen);
    }
}
