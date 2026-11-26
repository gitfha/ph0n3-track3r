using UnityEngine;

namespace PH0N3.Robot
{
    /// <summary>
    /// Robot heading from the phone's gyroscope. The EV3 set has no gyro and
    /// tracks slip when turning, so this replaces wheel odometry for turns.
    /// Projects the rotation rate onto the gravity axis, so it works regardless
    /// of how the phone is mounted. Uses the legacy Input class: set
    /// Player Settings → Active Input Handling to "Both".
    /// </summary>
    public class PhoneHeading : MonoBehaviour
    {
        public bool Available => SystemInfo.supportsGyroscope;
        public float HeadingDeg { get; private set; }

        void Start()
        {
            if (Available) Input.gyro.enabled = true;
        }

        void Update()
        {
            if (!Available) return;
            Vector3 g = Input.gyro.gravity;
            if (g.sqrMagnitude < 0.01f) return;
            // rotation about "up" (= -gravity), rad/s
            float yawRate = Vector3.Dot(Input.gyro.rotationRateUnbiased, -g.normalized);
            HeadingDeg += RobotConfig.TurnSign * yawRate * Mathf.Rad2Deg * Time.deltaTime;
        }
    }
}
