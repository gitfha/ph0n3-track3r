using System.Threading;
using System.Threading.Tasks;
using UnityEngine;

namespace PH0N3.Robot
{
    /// <summary>
    /// Simulated car-like robot for the Unity Editor (1 unit = 1 m). Turns are
    /// forward arcs at RobotConfig.MinTurnRadiusCm, like the real steering. Sensors are raycasts
    /// that mimic the real ones; movement is kinematic. Uses the same Safety rules
    /// as EV3Robot. Built automatically by SimRoomBuilder.
    /// </summary>
    public class SimRobot : MonoBehaviour, IRobot
    {
        [Tooltip("Speed in cm/s at 100% motor power")]
        public float cmPerSecAt100 = 40f;
        public Transform tiltPivot;      // camera mount, rotated by TiltAsync

        const float HalfLength = 0.135f;  // TRACK3R is ~27 cm long
        const float IrRange = 0.70f;      // m at 100 %
        const float SensorHeight = 0.04f;

        float heading, tilt;
        bool stopRequested;

        public string Name => "Simulator";
        public bool Ready => true;

        public SensorReading ReadSensors()
        {
            Vector3 front = transform.position + transform.forward * HalfLength + Vector3.up * SensorHeight;
            float ir = 100f, dist = float.MaxValue;
            if (Physics.Raycast(front, transform.forward, out var hit, IrRange))
            {
                dist = hit.distance;
                ir = dist / IrRange * 100f;
            }
            bool floor = Physics.Raycast(front + transform.forward * 0.01f, Vector3.down, SensorHeight + 0.03f);
            return new SensorReading
            {
                IrProximityPct = ir,
                BumperPressed = dist < 0.015f,
                FloorReflectPct = floor ? 40f : 2f,
                HeadingDeg = heading,
                TiltDeg = tilt,
            };
        }

        public Task<MoveResult> DriveAsync(float distanceCm, int speedPct = 30, CancellationToken ct = default)
        {
            distanceCm = Safety.Clamp(distanceCm, -RobotConfig.MaxDriveCm, RobotConfig.MaxDriveCm);
            float sign = Mathf.Sign(distanceCm);
            float speed = Safety.ClampSpeed(speedPct) / 100f * cmPerSecAt100;   // cm/s
            var kind = distanceCm >= 0 ? MotionKind.Forward : MotionKind.Backward;
            return Run(kind, Mathf.Abs(distanceCm), speed, ct,
                step => transform.position += transform.forward * (sign * step / 100f));
        }

        /// <summary>Car-like: a forward arc at full lock (radius RobotConfig.MinTurnRadiusCm).</summary>
        public Task<MoveResult> TurnAsync(float degrees, int speedPct = 25, CancellationToken ct = default)
        {
            degrees = Safety.Clamp(degrees, -RobotConfig.MaxTurnDeg, RobotConfig.MaxTurnDeg);
            float sign = Mathf.Sign(degrees);
            float radiusCm = RobotConfig.MinTurnRadiusCm;
            float arcCm = Mathf.Abs(degrees) * Mathf.Deg2Rad * radiusCm;
            float speed = Safety.ClampSpeed(speedPct) / 100f * cmPerSecAt100;   // cm/s along the arc
            return Run(MotionKind.Forward, arcCm, speed, ct, stepCm =>
            {
                float dDeg = stepCm / radiusCm * Mathf.Rad2Deg;
                // move along the chord at the mid-angle, then rotate
                transform.Rotate(Vector3.up, -sign * dDeg / 2f, Space.World);   // Unity Y is clockwise from above
                transform.position += transform.forward * (stepCm / 100f);
                transform.Rotate(Vector3.up, -sign * dDeg / 2f, Space.World);
                heading += sign * dDeg;
            });
        }

        public async Task<MoveResult> TiltAsync(float targetDeg, CancellationToken ct = default)
        {
            if (!RobotConfig.HasTiltMotor)
                return MoveResult.Of(MoveStatus.Refused, ReadSensors(), "this build has no tilt motor");
            tilt = Safety.Clamp(targetDeg, RobotConfig.TiltMinDeg, RobotConfig.TiltMaxDeg);
            if (tiltPivot) tiltPivot.localRotation = Quaternion.Euler(-tilt, 0, 0);
            await Task.Delay(300, ct);
            return MoveResult.Of(MoveStatus.Completed, ReadSensors());
        }

        public void Stop() => stopRequested = true;

        // ------------------------------------------------------------------
        async Task<MoveResult> Run(MotionKind kind, float amount, float ratePerSec, CancellationToken ct,
                                   System.Action<float> apply)
        {
            stopRequested = false;
            var r = ReadSensors();
            var hz = Safety.Check(r, kind);
            if (hz != Hazard.None) return MoveResult.Of(MoveStatus.Refused, r, hz.ToString());

            float done = 0, last = Time.time, t0 = Time.time;
            while (done < amount)
            {
                await Task.Yield();
                if (this == null) return MoveResult.Of(MoveStatus.Aborted, r, "simulator destroyed");
                if (ct.IsCancellationRequested || stopRequested) return MoveResult.Of(MoveStatus.Aborted, ReadSensors());

                float now = Time.time, step = Mathf.Min(ratePerSec * (now - last), amount - done);
                last = now;
                apply(step);
                done += step;

                r = ReadSensors();
                hz = Safety.Check(r, kind);
                if (hz != Hazard.None) return MoveResult.Of(Safety.ToStatus(hz), r);
                if (now - t0 > RobotConfig.MaxMoveSeconds) return MoveResult.Of(MoveStatus.Timeout, r);
            }
            return MoveResult.Of(MoveStatus.Completed, r);
        }
    }
}
