using NUnit.Framework;
using PH0N3.Robot;

namespace PH0N3.Tests
{
    public class SafetyTests
    {
        static SensorReading Clear() => new SensorReading { IrProximityPct = 100, FloorReflectPct = 40 };

        [Test]
        public void ClearPath_NoHazard()
        {
            Assert.AreEqual(Hazard.None, Safety.Check(Clear(), MotionKind.Forward));
        }

        [Test]
        public void Forward_StopsForObstacleBumperAndCliff()
        {
            var s = Clear(); s.IrProximityPct = RobotConfig.IrStopPct - 1;
            Assert.AreEqual(Hazard.Obstacle, Safety.Check(s, MotionKind.Forward));

            s = Clear(); s.BumperPressed = true;
            Assert.AreEqual(Hazard.Bumped, Safety.Check(s, MotionKind.Forward));

            s = Clear(); s.FloorReflectPct = RobotConfig.FloorCliffPct - 1;
            Assert.AreEqual(Hazard.Cliff, Safety.Check(s, MotionKind.Forward));
        }

        [Test]
        public void Backward_IgnoresFrontSensors()
        {
            // backing away from a wall must be possible
            var s = Clear(); s.BumperPressed = true; s.IrProximityPct = 0;
            Assert.AreEqual(Hazard.None, Safety.Check(s, MotionKind.Backward));
        }

        [Test]
        public void Turn_StillStopsAtCliff()
        {
            var s = Clear(); s.FloorReflectPct = 0;
            Assert.AreEqual(Hazard.Cliff, Safety.Check(s, MotionKind.Turn));
            s = Clear(); s.IrProximityPct = 0;
            Assert.AreEqual(Hazard.None, Safety.Check(s, MotionKind.Turn));
        }

        [TestCase(0, 5)]
        [TestCase(-40, 40)]
        [TestCase(500, 60)]
        public void ClampSpeed(int input, int expected)
        {
            Assert.AreEqual(expected, Safety.ClampSpeed(input));
        }
    }
}
