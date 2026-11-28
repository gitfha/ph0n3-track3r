using PH0N3.EV3;

namespace PH0N3.Robot
{
    /// <summary>
    /// Single source of truth for ports, safety limits and calibration.
    /// Port map: see docs/hardware.md. Values marked CALIBRATE are placeholders.
    /// </summary>
    public static class RobotConfig
    {
        // ---- Ports (motor bit masks; sensor ports are 0-based: brick port 1 = 0)
        public const byte TiltMotor = EV3Commands.PortA;
        public const byte LeftTrack = EV3Commands.PortB;
        public const byte RightTrack = EV3Commands.PortC;
        public const byte Tracks = LeftTrack | RightTrack;
        public const int TouchPort = 0;   // brick port 1
        public const int ColorPort = 2;   // brick port 3
        public const int IrPort = 3;      // brick port 4

        // ---- Sound
        public const int BeepVolumePct = 10;               // brick speaker is very loud at 50 %

        // ---- Safety limits
        public const float MaxDriveCm = 100f;
        public const float MaxTurnDeg = 360f;
        public const float MaxMoveSeconds = 10f;
        public const int MinSpeedPct = 5, MaxSpeedPct = 60;
        public const float IrStopPct = 25f;        // CALIBRATE: IR proximity below this = obstacle
        public const float FloorCliffPct = 8f;     // CALIBRATE: reflected light below this = table edge

        // ---- Calibration
        public const float TrackDegPerCm = 33f;             // CALIBRATE: drive 100 cm, adjust
        public const float TurnMotorDegPerRobotDeg = 5f;    // CALIBRATE: only used without phone gyro
        public const float TurnOvershootDeg = 3f;           // stop this early when gyro-turning
        public const float TiltGearRatio = 24f;             // worm : 24-tooth gear
        public const float TiltMinDeg = -30f, TiltMaxDeg = 20f;
        public const int TiltMotorSign = 1;                 // CALIBRATE: flip if + tilts down
        public const int TurnSign = 1;                      // CALIBRATE: flip if + turns right
    }
}
