using System.Numerics;

namespace AllTheCircles.Sim
{
    public sealed partial class BotBrain
    {
        /// <summary>
        /// The other way to fight (the numbers under Mix.), taken for good in 1v1 by how the enemy comes in: one still speeding up between RunFrom and RunAt m means to blow through (the quick close
        /// missile meets it), one that holds its speed means to turn (the high, wide pass gets round it). Null: never read.
        /// </summary>
        private BotNumbers _other;
        private const float RunFrom = 5400f, RunAt = 3300f;
        private float _runSpeed = -1f;

        private void ReadRun(Aircraft me, Aircraft foe)
        {
            float d = Vector3.Distance(me.Position, foe.Position), v = foe.Speed / System.Math.Max(foe.BestTurnSpeed, 1f);
            if (_runSpeed < 0f) { if (d <= RunFrom) _runSpeed = v; }
            if (d > RunAt) return;
            if (v - _runSpeed > _numbers.RunGain) { _numbers = BotNumbers.Now = _other; _against = null; }
            _other = null;
        }
    }
}
