using System;
using System.Threading;
using System.Threading.Tasks;
using PH0N3.EV3;
using UnityEngine;

namespace PH0N3.Robot
{
    /// <summary>
    /// Real robot: car-like EV3 (rear-wheel drive motor + steering motor) over
    /// Bluetooth, phone gyro for heading. Every motor command is self-terminating
    /// (degrees or time); while the drive motor runs we poll one sensor snapshot
    /// per round trip and stop on any Safety hazard.
    ///
    /// Steering position is tracked in software (motor degrees from centre,
    /// + = left). It is homed once by pushing gently into the left end stop.
    /// </summary>
    public class EV3Robot : IRobot
    {
        readonly EV3Link link;
        readonly PhoneHeading heading;   // may be null / unavailable
        float steerPos;                  // motor degrees from centre, + = left
        bool steerHomed;
        float tiltDeg;
        bool tiltHomed;

        public EV3Robot(EV3Link link, PhoneHeading heading)
        {
            this.link = link;
            this.heading = heading;
        }

        public string Name => "EV3 car";
        public bool Ready => link.Connected;
        bool HasGyro => heading != null && heading.Available;
        static float LockPos => RobotConfig.SteerRangeMotorDeg / 2f * RobotConfig.SteerLockFraction;

        public SensorReading ReadSensors() => ToReading(Snap(RobotConfig.DriveMotor));

        public async Task<MoveResult> DriveAsync(float distanceCm, int speedPct = 30, CancellationToken ct = default)
        {
            distanceCm = Safety.Clamp(distanceCm, -RobotConfig.MaxDriveCm, RobotConfig.MaxDriveCm);
            int speed = Safety.ClampSpeed(speedPct);
            var kind = distanceCm >= 0 ? MotionKind.Forward : MotionKind.Backward;

            await SteerToAsync(0, ct);
            var before = ReadSensors();
            var hz = Safety.Check(before, kind);
            if (hz != Hazard.None) return MoveResult.Of(MoveStatus.Refused, before, hz.ToString());

            int deg = Mathf.RoundToInt(Mathf.Abs(distanceCm) * RobotConfig.DriveDegPerCm);
            link.RunDegrees(RobotConfig.DriveMotor, Math.Sign(distanceCm) * RobotConfig.DriveMotorSign * speed, deg);
            return await Watch(kind, RobotConfig.DriveMotor, ct, null, busyEndIsSuccess: true);
        }

        /// <summary>Forward arc at full steering lock until the heading changed by `degrees` (+ = left).</summary>
        public async Task<MoveResult> TurnAsync(float degrees, int speedPct = 25, CancellationToken ct = default)
        {
            degrees = Safety.Clamp(degrees, -RobotConfig.MaxTurnDeg, RobotConfig.MaxTurnDeg);
            int speed = Safety.ClampSpeed(speedPct);

            var before = ReadSensors();
            var hz = Safety.Check(before, MotionKind.Forward);
            if (hz != Hazard.None) return MoveResult.Of(MoveStatus.Refused, before, hz.ToString());

            await SteerToAsync(Math.Sign(degrees) * LockPos, ct);
            MoveResult r;
            try
            {
                if (HasGyro)
                {
                    float start = heading.HeadingDeg;
                    float goal = Mathf.Abs(degrees) - RobotConfig.TurnOvershootDeg;
                    link.RunTimed(RobotConfig.DriveMotor, RobotConfig.DriveMotorSign * speed,
                                  Mathf.RoundToInt(RobotConfig.MaxMoveSeconds * 1000));
                    r = await Watch(MotionKind.Forward, RobotConfig.DriveMotor, ct,
                        s => Mathf.Abs(s.HeadingDeg - start) >= goal, busyEndIsSuccess: false);
                    r.Note = $"turned {heading.HeadingDeg - start:0}° (gyro)";
                }
                else
                {
                    float arcCm = Mathf.Abs(degrees) * Mathf.Deg2Rad * RobotConfig.MinTurnRadiusCm;
                    link.RunDegrees(RobotConfig.DriveMotor, RobotConfig.DriveMotorSign * speed,
                                    Mathf.RoundToInt(arcCm * RobotConfig.DriveDegPerCm));
                    r = await Watch(MotionKind.Forward, RobotConfig.DriveMotor, ct, null, busyEndIsSuccess: true);
                    r.Note = "no gyro: estimated from turn radius";
                }
            }
            finally
            {
                await SteerToAsync(0, CancellationToken.None);   // always straighten the wheels again
            }
            return r;
        }

        public async Task<MoveResult> TiltAsync(float targetDeg, CancellationToken ct = default)
        {
            if (!RobotConfig.HasTiltMotor)
                return MoveResult.Of(MoveStatus.Refused, ReadSensors(), "this build has no tilt motor");

            if (!tiltHomed)
            {
                link.RunTimed(RobotConfig.TiltMotor, -RobotConfig.TiltMotorSign * 15, 1500);
                await Task.Delay(1600, ct);
                tiltDeg = RobotConfig.TiltMinDeg;
                tiltHomed = true;
            }
            targetDeg = Safety.Clamp(targetDeg, RobotConfig.TiltMinDeg, RobotConfig.TiltMaxDeg);
            float delta = targetDeg - tiltDeg;
            int motorDeg = Mathf.RoundToInt(Mathf.Abs(delta) * RobotConfig.TiltGearRatio);
            if (motorDeg > 0)
            {
                link.RunDegrees(RobotConfig.TiltMotor, Math.Sign(delta) * RobotConfig.TiltMotorSign * 30, motorDeg);
                var r = await Watch(MotionKind.None, RobotConfig.TiltMotor, ct, null, busyEndIsSuccess: true);
                if (r.Status != MoveStatus.Completed) { tiltHomed = false; return r; }
            }
            tiltDeg = targetDeg;
            return MoveResult.Of(MoveStatus.Completed, ReadSensors());
        }

        public void Stop() => link.Stop(RobotConfig.AllMotors);

        // ------------------------------------------------------------------ steering
        async Task SteerToAsync(float target, CancellationToken ct)
        {
            if (!steerHomed) await HomeSteeringAsync(ct);
            float delta = target - steerPos;
            int deg = Mathf.RoundToInt(Mathf.Abs(delta));
            if (deg < 3) return;
            link.RunDegrees(RobotConfig.SteerMotor, Math.Sign(delta) * RobotConfig.SteerSign * RobotConfig.SteerSpeedPct, deg);
            var r = await Watch(MotionKind.None, RobotConfig.SteerMotor, ct, null, busyEndIsSuccess: true);
            if (r.Status == MoveStatus.Completed) steerPos = target;
            else steerHomed = false;   // position unknown now: re-home next time
        }

        async Task HomeSteeringAsync(CancellationToken ct)
        {
            if (!RobotConfig.SteerHomeByEndStop)
            {
                steerPos = 0;          // assume the wheels were centred by hand
                steerHomed = true;
                return;
            }
            // push gently into the left stop (timed, so it ends by itself), then we know where we are
            link.RunTimed(RobotConfig.SteerMotor, RobotConfig.SteerSign * RobotConfig.SteerHomePowerPct, RobotConfig.SteerHomeMs);
            await Task.Delay(RobotConfig.SteerHomeMs + 100, ct);
            steerPos = RobotConfig.SteerRangeMotorDeg / 2f;
            steerHomed = true;
        }

        // ------------------------------------------------------------------
        async Task<MoveResult> Watch(MotionKind kind, byte ports, CancellationToken ct,
                                     Func<SensorReading, bool> reached, bool busyEndIsSuccess)
        {
            float t0 = Time.realtimeSinceStartup;
            await Task.Delay(60);   // let the motor start, so the busy flag is set
            while (true)
            {
                if (ct.IsCancellationRequested) { Stop(); return MoveResult.Of(MoveStatus.Aborted, ReadSensors()); }

                var snap = Snap(ports);
                var r = ToReading(snap);
                var hz = Safety.Check(r, kind);
                if (hz != Hazard.None) { Stop(); return MoveResult.Of(Safety.ToStatus(hz), r); }
                if (reached != null && reached(r)) { Stop(); return MoveResult.Of(MoveStatus.Completed, r); }
                if (!snap.MotorsBusy)
                    return MoveResult.Of(busyEndIsSuccess ? MoveStatus.Completed : MoveStatus.Timeout, r);
                if (Time.realtimeSinceStartup - t0 > RobotConfig.MaxMoveSeconds + 1)
                {
                    Stop(); return MoveResult.Of(MoveStatus.Timeout, r);
                }
                await Task.Delay(20);
            }
        }

        EV3Snapshot Snap(byte busyPorts) =>
            link.Snapshot(RobotConfig.IrPort, RobotConfig.TouchPort, RobotConfig.ColorPort, busyPorts);

        SensorReading ToReading(EV3Snapshot s) => new SensorReading
        {
            IrProximityPct = s.IrProximityPct,
            BumperPressed = s.Touch > 0.5f,
            FloorReflectPct = s.ReflectedPct,
            HeadingDeg = HasGyro ? heading.HeadingDeg : float.NaN,
            TiltDeg = tiltDeg,
        };
    }
}
