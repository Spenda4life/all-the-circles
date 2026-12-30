namespace AllTheCircles.Sim
{
    public sealed partial class BotNumbers
    {
        // The hands while the gun is nearly on (Autopilot.Steer): as elsewhere, but with numbers of their own. ShotGain 0: the same ones.
        public float ShotGain = 0f;      // 1/s: turn rate asked per radian of nose error
        public float ShotRoll = 2.5f;    // 1/s: the same for the bank
        public float ShotAhead = 0.54f;  // s: how far the aim is led by the speed at which it moves
        public float ShotBankTime = 0.5f, ShotBank = 0.52f, ShotRollFrom = 1.5f, ShotRollFull = 6f; // s, rad, deg, deg: small errors to a side
    }
}
