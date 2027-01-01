namespace AllTheCircles.Sim
{
    /// <summary>Rules under trial (branch balance-rules, sim only). Every default is today's game.</summary>
    public static class RuleProbe
    {
        public static float NoseGun = 1f;      // x gun damage when the round comes from within NoseGunAngle of the target's nose
        public static float NoseGunAngle = 45f;
        public static float TailGun = 1f;      // x gun damage from within 60 deg of dead astern
        public static float NoseTone = 0f;     // deg: no missile lock builds from nearer the target's nose than this
        public static float StartAltitude = 2438f;
        public static float StartSpacing = 300f;
        public static float Air = 1f;          // x the air's density everywhere
        public static float SamClock = 1f;     // x every time on the SAM sites' clock
        static readonly System.Reflection.FieldInfo[] F = typeof(RuleProbe).GetFields(System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Static);
        static readonly float[] D = System.Array.ConvertAll(F, f => (float)f.GetValue(null));
        public static void Reset() { for (int i = 0; i < F.Length; i++) F[i].SetValue(null, D[i]); }
        public static bool Set(string k, float v)
        {
            foreach (var f in F) if (f.Name == k) { f.SetValue(null, v); return true; }
            return false;
        }
    }
}
