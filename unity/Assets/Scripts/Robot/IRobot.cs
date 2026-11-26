using System.Threading;
using System.Threading.Tasks;

namespace PH0N3.Robot
{
    /// <summary>
    /// What the agent can do with a robot. Implemented by EV3Robot (real hardware,
    /// phone only) and SimRobot (Unity Editor). Everything above this interface
    /// (agent loop, tools, UI) must work identically with both.
    ///
    /// Conventions: distances in cm (+ forward), angles in degrees (+ = left/CCW),
    /// tilt in degrees (+ = camera up, 0 = level). All moves are bounded and
    /// end by themselves; Stop() always works.
    /// Methods are called from the Unity main thread.
    /// </summary>
    public interface IRobot
    {
        string Name { get; }
        bool Ready { get; }

        SensorReading ReadSensors();
        Task<MoveResult> DriveAsync(float distanceCm, int speedPct = 30, CancellationToken ct = default);
        Task<MoveResult> TurnAsync(float degrees, int speedPct = 25, CancellationToken ct = default);
        Task<MoveResult> TiltAsync(float targetDeg, CancellationToken ct = default);
        void Stop();
    }

    public struct SensorReading
    {
        public float IrProximityPct;   // 0 (touching) .. 100 (nothing within ~70 cm)
        public bool BumperPressed;
        public float FloorReflectPct;  // drops towards 0 over a table edge
        public float HeadingDeg;       // integrated yaw, + = CCW; NaN if unavailable
        public float TiltDeg;

        public override string ToString() =>
            $"IR {IrProximityPct:0}% | bumper {(BumperPressed ? "PRESSED" : "free")} | floor {FloorReflectPct:0}% | heading {HeadingDeg:0}° | tilt {TiltDeg:0}°";
    }

    public enum MoveStatus { Completed, Obstacle, Bumped, Cliff, Timeout, Aborted, Refused }

    public struct MoveResult
    {
        public MoveStatus Status;
        public SensorReading Sensors;
        public string Note;

        public static MoveResult Of(MoveStatus s, SensorReading r, string note = null) =>
            new MoveResult { Status = s, Sensors = r, Note = note };

        public override string ToString() => $"{Status}{(Note != null ? " (" + Note + ")" : "")} — {Sensors}";
    }
}
