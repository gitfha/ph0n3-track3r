namespace PH0N3.Robot
{
    public enum MotionKind { None, Forward, Backward, Turn }
    public enum Hazard { None, Obstacle, Bumped, Cliff }

    /// <summary>
    /// Reflexes shared by every IRobot implementation, so the simulator and the
    /// real robot stop for exactly the same reasons. Pure logic, unit-tested.
    /// All sensors face forward; there is no rear sensing.
    /// </summary>
    public static class Safety
    {
        public static Hazard Check(SensorReading s, MotionKind kind)
        {
            switch (kind)
            {
                case MotionKind.Forward:
                    if (s.BumperPressed) return Hazard.Bumped;
                    if (s.FloorReflectPct < RobotConfig.FloorCliffPct) return Hazard.Cliff;
                    if (s.IrProximityPct < RobotConfig.IrStopPct) return Hazard.Obstacle;
                    return Hazard.None;
                case MotionKind.Turn:
                    // the front swings sideways: still stop at table edges
                    return s.FloorReflectPct < RobotConfig.FloorCliffPct ? Hazard.Cliff : Hazard.None;
                default:
                    return Hazard.None;
            }
        }

        public static MoveStatus ToStatus(Hazard h)
        {
            switch (h)
            {
                case Hazard.Obstacle: return MoveStatus.Obstacle;
                case Hazard.Bumped: return MoveStatus.Bumped;
                case Hazard.Cliff: return MoveStatus.Cliff;
                default: return MoveStatus.Completed;
            }
        }

        public static float Clamp(float v, float lo, float hi) => v < lo ? lo : v > hi ? hi : v;
        public static int ClampSpeed(int pct)
        {
            pct = pct < 0 ? -pct : pct;
            return pct < RobotConfig.MinSpeedPct ? RobotConfig.MinSpeedPct
                 : pct > RobotConfig.MaxSpeedPct ? RobotConfig.MaxSpeedPct : pct;
        }
    }
}
