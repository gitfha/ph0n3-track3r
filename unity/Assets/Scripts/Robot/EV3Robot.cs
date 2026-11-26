using System;
using System.Threading;
using System.Threading.Tasks;
using PH0N3.EV3;
using UnityEngine;

namespace PH0N3.Robot
{
    /// <summary>
    /// Real robot: EV3 over Bluetooth + phone gyro for heading.
    /// Every motor command is self-terminating (degrees or time); while it runs we
    /// poll one sensor snapshot per round trip and stop on any Safety hazard.
    /// </summary>
    public class EV3Robot : IRobot
    {
        readonly EV3Link link;
        readonly PhoneHeading heading;   // may be null / unavailable
        float tiltDeg;
        bool tiltHomed;

        public EV3Robot(EV3Link link, PhoneHeading heading)
        {
            this.link = link;
            this.heading = heading;
        }

        public string Name => "EV3";
        public bool Ready => link.Connected;
        bool HasGyro => heading != null && heading.Available;

        public SensorReading ReadSensors() => ToReading(Snap(RobotConfig.Tracks));

        public async Task<MoveResult> DriveAsync(float distanceCm, int speedPct = 30, CancellationToken ct = default)
        {
            distanceCm = Safety.Clamp(distanceCm, -RobotConfig.MaxDriveCm, RobotConfig.MaxDriveCm);
            int speed = Safety.ClampSpeed(speedPct);
            var kind = distanceCm >= 0 ? MotionKind.Forward : MotionKind.Backward;

            var before = ReadSensors();
            var hz = Safety.Check(before, kind);
            if (hz != Hazard.None) return MoveResult.Of(MoveStatus.Refused, before, hz.ToString());

            int deg = Mathf.RoundToInt(Mathf.Abs(distanceCm) * RobotConfig.TrackDegPerCm);
            link.RunDegrees(RobotConfig.Tracks, distanceCm >= 0 ? speed : -speed, deg);
            return await Watch(kind, RobotConfig.Tracks, ct, null, busyEndIsSuccess: true);
        }

        public async Task<MoveResult> TurnAsync(float degrees, int speedPct = 25, CancellationToken ct = default)
        {
            degrees = Safety.Clamp(degrees, -RobotConfig.MaxTurnDeg, RobotConfig.MaxTurnDeg);
            int speed = Safety.ClampSpeed(speedPct);
            int leftSign = degrees > 0 ? -1 : 1;   // + = CCW: left track back, right track forward

            if (HasGyro)
            {
                float start = heading.HeadingDeg;
                float goal = Mathf.Abs(degrees) - RobotConfig.TurnOvershootDeg;
                int ms = Mathf.RoundToInt(RobotConfig.MaxMoveSeconds * 1000);
                link.RunTimed(RobotConfig.LeftTrack, leftSign * speed, ms);
                link.RunTimed(RobotConfig.RightTrack, -leftSign * speed, ms);
                var r = await Watch(MotionKind.Turn, RobotConfig.Tracks, ct,
                    s => Mathf.Abs(s.HeadingDeg - start) >= goal, busyEndIsSuccess: false);
                r.Note = $"turned {heading.HeadingDeg - start:0}° (gyro)";
                return r;
            }

            int motorDeg = Mathf.RoundToInt(Mathf.Abs(degrees) * RobotConfig.TurnMotorDegPerRobotDeg);
            link.RunDegrees(RobotConfig.LeftTrack, leftSign * speed, motorDeg);
            link.RunDegrees(RobotConfig.RightTrack, -leftSign * speed, motorDeg);
            var res = await Watch(MotionKind.Turn, RobotConfig.Tracks, ct, null, busyEndIsSuccess: true);
            res.Note = "no gyro: estimated from track degrees";
            return res;
        }

        public async Task<MoveResult> TiltAsync(float targetDeg, CancellationToken ct = default)
        {
            if (!tiltHomed)
            {
                // drive gently into the lower hard stop so we know the angle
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
                if (r.Status != MoveStatus.Completed) { tiltHomed = false; return r; }  // angle unknown now
            }
            tiltDeg = targetDeg;
            return MoveResult.Of(MoveStatus.Completed, ReadSensors());
        }

        public void Stop() => link.Stop();

        // ------------------------------------------------------------------
        async Task<MoveResult> Watch(MotionKind kind, byte ports, CancellationToken ct,
                                     Func<SensorReading, bool> reached, bool busyEndIsSuccess)
        {
            float t0 = Time.realtimeSinceStartup;
            await Task.Delay(60);   // let the motors start, so the busy flag is set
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
