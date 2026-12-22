using System;
using System.IO;

namespace AllTheCircles.Sim
{
    /// <summary>
    /// Where a player is looking and what they have picked on their HUD: all of a HUD that can't be worked out from the
    /// match itself. Recorded with the match (<see cref="Replay.Views"/>) and, online, sent to the host with every input.
    /// </summary>
    public struct PilotView : IEquatable<PilotView>
    {
        /// <summary>A person was flying: the rest means something. False for a bot, which has no HUD.</summary>
        public bool Person;
        /// <summary>The TSD is enlarged, and the view is locked on the designated enemy.</summary>
        public bool TsdLarge, Padlock;
        /// <summary>The range picked by hand on the large TSD (0 to 3), or -1 for the automatic one.</summary>
        public int TsdZoom;
        /// <summary>The designated enemy's id, or -1.</summary>
        public int DesignatedId;
        /// <summary>The view off the straight-ahead one, in hundredths of a degree: right and down are positive.</summary>
        public short Yaw, Pitch;

        /// <summary>How far behind the jet the player's camera is set, in half metres; 0: not known, the game's default.</summary>
        public byte Camera;

        /// <summary>Straight ahead, nothing designated.</summary>
        public static readonly PilotView None = new PilotView { TsdZoom = -1, DesignatedId = -1 };

        /// <summary>Bytes of <see cref="Write"/>.</summary>
        public const int Size = 7;

        public float YawDegrees => Yaw / 100f;
        public float PitchDegrees => Pitch / 100f;
        public float CameraMetres => Camera / 2f;
        /// <summary>Metres to <see cref="Camera"/>'s unit.</summary>
        public static byte HalfMetres(float metres) => (byte)Math.Clamp(MathF.Round(metres * 2f), 1f, 255f);

        /// <summary>Degrees to <see cref="Yaw"/>'s and <see cref="Pitch"/>'s unit, wrapped to half a turn either way.</summary>
        public static short Angle(float degrees) => float.IsFinite(degrees) ? (short)MathF.Round(MathF.IEEERemainder(degrees, 360f) * 100f) : (short)0;

        /// <summary>The flags and the designated enemy, two bytes: what changes seldom.</summary>
        public ushort Picks => (ushort)((Person ? 1 : 0) | (TsdLarge ? 2 : 0) | (Padlock ? 4 : 0) | (Math.Clamp(TsdZoom, -1, 3) + 1) << 3 | (DesignatedId is >= 0 and < 255 ? DesignatedId + 1 : 0) << 8);

        /// <summary>From <see cref="Picks"/> and the angles. Any bytes give a view that is safe to show.</summary>
        public static PilotView Of(ushort picks, short yaw, short pitch, byte camera) => new PilotView
        {
            Person = (picks & 1) != 0, TsdLarge = (picks & 2) != 0, Padlock = (picks & 4) != 0,
            TsdZoom = Math.Min(picks >> 3 & 7, 4) - 1, DesignatedId = (picks >> 8) - 1, Yaw = yaw, Pitch = pitch, Camera = camera,
        };

        public void Write(BinaryWriter w) { w.Write(Picks); w.Write(Yaw); w.Write(Pitch); w.Write(Camera); }
        public static PilotView Read(BinaryReader r) => Of(r.ReadUInt16(), r.ReadInt16(), r.ReadInt16(), r.ReadByte());

        public bool Equals(PilotView o) => Picks == o.Picks && Yaw == o.Yaw && Pitch == o.Pitch && Camera == o.Camera;
        public override bool Equals(object o) => o is PilotView v && Equals(v);
        public override int GetHashCode() => HashCode.Combine(Picks, Yaw, Pitch, Camera);
    }
}
