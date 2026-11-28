using PH0N3.EV3;

namespace PH0N3.Robot
{
    /// <summary>
    /// Single source of truth for ports, safety limits and calibration.
    /// Port map: see docs/hardware.md. Values marked CALIBRATE are placeholders.
    ///
    /// Drivetrain: car-like, front-wheel drive. The front axle is both driven
    /// (drive motor through a differential) and steered (steering motor); the
    /// rear wheels roll freely. The robot cannot turn in place: turns are forward arcs.
    /// </summary>
    public static class RobotConfig
    {
        // ---- Ports (motor bit masks; sensor ports are 0-based: brick port 1 = 0)
        public const byte DriveMotor = EV3Commands.PortB;   // CHECK: drive motor (front wheels)
        public const byte SteerMotor = EV3Commands.PortA;   // CHECK: steering motor
        public const byte TiltMotor = EV3Commands.PortD;    // phone tilt, only if HasTiltMotor
        public static readonly bool HasTiltMotor = false;   // readonly, not const: avoids "unreachable code" warnings
        public const byte AllMotors = DriveMotor | SteerMotor | TiltMotor;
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

        // ---- Drive calibration
        public const float DriveDegPerCm = 33f;    // CALIBRATE: motor degrees per cm (drive 100 cm, adjust)
        public const int DriveMotorSign = -1;      // calibrated: this build drives backwards with +1

        // ---- Steering calibration
        public const float SteerRangeMotorDeg = 180f;  // CALIBRATE: motor degrees from full left to full right lock
        public const float SteerLockFraction = 0.9f;   // turn to 90 % of lock, don't grind against the stop
        public const int SteerSign = 1;                // CALIBRATE: flip if "left" steers right
        public const int SteerSpeedPct = 25;
        public static readonly bool SteerHomeByEndStop = true;  // at startup: push gently to the left stop, then centre
        public const int SteerHomePowerPct = 20;
        public const int SteerHomeMs = 700;
        public const float MinTurnRadiusCm = 40f;      // CALIBRATE: radius at full lock (used without gyro + in sim)
        public const float TurnOvershootDeg = 3f;      // stop this early when gyro-turning
        public const int TurnSign = 1;                 // CALIBRATE: flip if gyro heading counts the wrong way

        // ---- Phone tilt (only with HasTiltMotor)
        public const float TiltGearRatio = 24f;        // worm : 24-tooth gear
        public const float TiltMinDeg = -30f, TiltMaxDeg = 20f;
        public const int TiltMotorSign = 1;            // CALIBRATE: flip if + tilts down
    }
}
